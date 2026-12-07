#!/usr/bin/env bash
# Smoke test for BT04: everything goes through Nginx on one port, then the worker log is checked.
# Usage (from the project folder, after "docker compose up -d --build"):
#   scripts/smoke.sh [base-url]          (default http://localhost:8080)
BASE="${1:-http://localhost:8080}"
cd "$(dirname "$0")/.." || exit 1
PASS=0; FAIL=0

ok() {  # ok LABEL EXIT_CODE
  if [ "$2" = 0 ]; then PASS=$((PASS+1)); printf 'PASS  %s\n' "$1"
  else FAIL=$((FAIL+1)); printf 'FAIL  %s\n' "$1"; fi
}
status() { curl -s -o /dev/null -w '%{http_code}' "$@"; }

echo "== Phần 2: Nginx"
[ "$(status "$BASE/")" = 200 ];                                  ok "static page / -> 200" $?
curl -s "$BASE/" | grep -q 'EduHub mini';                        ok "static page is public/index.html" $?
[ "$(status "$BASE/api/v1/courses/1/registrations")" = 200 ];    ok "GET /api/v1/courses/1/registrations -> 200" $?
[ "$(status "$BASE/api/v1/courses/999/registrations")" = 404 ];  ok "GET missing course -> 404 (from the API)" $?
[ "$(status "$BASE/health")" != 200 ] || ! curl -s "$BASE/health" | grep -q Healthy
ok "/health is not exposed through Nginx" $?

INSTANCES="$(for i in 1 2 3 4 5 6; do
  curl -s -D - -o /dev/null "$BASE/api/v1/courses/1/registrations" | tr -d '\r' | awk -F': ' 'tolower($1)=="x-instance"{print $2}'
done | sort -u)"
echo "      X-Instance seen: $(echo $INSTANCES)"
[ "$(printf '%s\n' "$INSTANCES" | grep -c .)" -ge 2 ];           ok "round robin: at least 2 distinct X-Instance values" $?

# Without UseForwardedHeaders the API would see Nginx's container IP as the client.
NGINX_IP="$(docker compose exec -T nginx hostname -i 2>/dev/null | awk '{print $1}')"
WHO="$(curl -s "$BASE/api/v1/whoami")"
echo "      whoami: $WHO   (nginx container ip: $NGINX_IP)"
CLIENT_IP="$(printf '%s' "$WHO" | grep -o '"remoteIp":"[^"]*"' | cut -d'"' -f4)"
[ -n "$CLIENT_IP" ] && [ -n "$NGINX_IP" ] && [ "$CLIENT_IP" != "$NGINX_IP" ]
ok "API sees the client IP (X-Forwarded-For), not Nginx's IP" $?
# A client-supplied X-Forwarded-For is not trusted: Nginx appends the real IP and ForwardLimit=1 takes the last one.
SPOOF="$(curl -s -H 'X-Forwarded-For: 203.0.113.7' "$BASE/api/v1/whoami" | grep -o '"remoteIp":"[^"]*"' | cut -d'"' -f4)"
[ "$SPOOF" = "$CLIENT_IP" ];                                     ok "forged X-Forwarded-For from the client is ignored" $?

echo "== Phần 3: Kafka"
# Member 5 starts with no registration; course 4 (capacity 2) starts empty. Pick the first free pair.
RID=""
for c in 4 3 2 1; do
  OUT="$(curl -s -w '\n%{http_code}' -X POST "$BASE/api/v1/courses/$c/registrations" \
        -H 'Content-Type: application/json' -d '{"memberId":5}')"
  CODE="$(printf '%s' "$OUT" | tail -1)"
  if [ "$CODE" = 201 ]; then RID="$(printf '%s' "$OUT" | grep -o '"id":[0-9]*' | cut -d: -f2)"; break; fi
done
[ -n "$RID" ];                                                    ok "POST registration -> 201 (id=$RID)" $?

found=1
for _ in $(seq 1 20); do
  if docker compose logs worker 2>/dev/null | grep -q "Gửi email xác nhận: registrationId=$RID "; then found=0; break; fi
  sleep 1
done
ok "worker log: Gửi email xác nhận registrationId=$RID" $found

# Idempotency: publish the same event a second time by hand; the worker must skip it.
EVENT="{\"registrationId\":$RID,\"memberId\":5,\"memberEmail\":\"sv5@dthu.edu.vn\",\"courseId\":0,\"courseTitle\":\"replay\",\"occurredAt\":\"2026-01-01T00:00:00Z\"}"
printf '5|%s\n' "$EVENT" | docker compose exec -T kafka /opt/kafka/bin/kafka-console-producer.sh \
  --bootstrap-server kafka:9092 --topic registration-created --property parse.key=true --property key.separator='|' >/dev/null 2>&1
found=1
for _ in $(seq 1 20); do
  if docker compose logs worker 2>/dev/null | grep -q "Bỏ qua sự kiện trùng: registrationId=$RID "; then found=0; break; fi
  sleep 1
done
ok "duplicate event is skipped (idempotent)" $found
SENT="$(docker compose logs worker 2>/dev/null | grep -c "Gửi email xác nhận: registrationId=$RID ")"
[ "$SENT" = 1 ];                                                  ok "exactly one email for registrationId=$RID (got $SENT)" $?

echo
echo "Result: $PASS passed, $FAIL failed"
[ "$FAIL" = 0 ]

#!/usr/bin/env bash
# Smoke test for EduHub.Api (ch03c): calls the running API with curl and checks status codes, headers and log files.
# Usage: scripts/smoke.sh [base-url]        (default http://localhost:5082)
# Start the API first on an EMPTY database with sample data:
#   ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/EduHub.Api     (or: docker compose up -d --build)
# Log-file checks need the file sink; LOG_DIR is the folder of the JSON logs (default: the dotnet run location).
# When the API runs in Docker (console logging only) start the script with SKIP_LOGFILE=1 to skip those checks.
BASE="${1:-http://localhost:5082}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOG_DIR="${LOG_DIR:-$ROOT/src/EduHub.Api/logs}"
PASS=0; FAIL=0; SKIP=0
SUFFIX="$(date +%s)"

# req METHOD PATH [JSON] [extra curl args...] -> sets STATUS, BODY, HEADERS
req() {
  local method="$1" path="$2" data="${3:-}"; shift 3 2>/dev/null || shift $#
  local out
  if [ -n "$data" ]; then
    out="$(curl -s -i -X "$method" "$BASE$path" -H 'Content-Type: application/json' -d "$data" "$@")"
  else
    out="$(curl -s -i -X "$method" "$BASE$path" "$@")"
  fi
  STATUS="$(printf '%s' "$out" | head -1 | awk '{print $2}')"
  HEADERS="$(printf '%s' "$out" | tr -d '\r' | sed '/^$/q')"
  BODY="$(printf '%s' "$out" | tr -d '\r' | sed '1,/^$/d')"
}

# check TASK LABEL EXPECTED_STATUS [TEXT_IN_HEADERS_OR_BODY]
check() {
  local task="$1" label="$2" expected="$3" needle="${4:-}"
  local ok=1
  [ "$STATUS" = "$expected" ] || ok=0
  if [ -n "$needle" ] && ! printf '%s\n%s' "$HEADERS" "$BODY" | grep -qiF -- "$needle"; then ok=0; fi
  if [ $ok = 1 ]; then PASS=$((PASS+1)); printf 'PASS  %-9s %s (%s)\n' "$task" "$label" "$STATUS"
  else FAIL=$((FAIL+1)); printf 'FAIL  %-9s %s: expected %s%s, got %s\n      %s\n' "$task" "$label" "$expected" "${needle:+ with '$needle'}" "$STATUS" "$BODY"; fi
}

# ok TASK LABEL CONDITION_RESULT(0 = true)
ok() {
  if [ "$3" = 0 ]; then PASS=$((PASS+1)); printf 'PASS  %-9s %s\n' "$1" "$2"
  else FAIL=$((FAIL+1)); printf 'FAIL  %-9s %s\n' "$1" "$2"; fi
}
skip() { SKIP=$((SKIP+1)); printf 'SKIP  %-9s %s\n' "$1" "$2"; }

id_of() { printf '%s' "$BODY" | grep -o '"id":[0-9]*' | head -1 | cut -d: -f2; }
header_of() { printf '%s' "$HEADERS" | grep -i "^$1:" | head -1 | cut -d: -f2- | tr -d ' \r'; }

# Today's log file(s), joined; empty when the folder does not exist.
logs() { cat "$LOG_DIR"/eduhub-*.json 2>/dev/null; }
HAVE_LOGS=0; [ -d "$LOG_DIR" ] && HAVE_LOGS=1

echo "== ch3c-T5 health check"
req GET /health;                   check ch3c-T5 "/health is Healthy" 200 'Healthy'

echo "== ch3c-T2 correlation id"
req GET "/api/courses?size=1"
GEN="$(header_of X-Correlation-Id)"
[ ${#GEN} -eq 32 ]; ok ch3c-T2 "no header -> response has a generated 32-char id" $?
CID_SENT="smoke-$SUFFIX"
req GET "/api/courses?size=1" "" -H "X-Correlation-Id: $CID_SENT"
check ch3c-T2 "header sent -> same id echoed back" 200 "X-Correlation-Id: $CID_SENT"
req GET "/api/courses?size=1" "" -H "X-Correlation-Id: bad value with spaces"
BADREPLY="$(header_of X-Correlation-Id)"
[ ${#BADREPLY} -eq 32 ]
ok ch3c-T2 "unsafe header is replaced by a generated id" $?

echo "== base: courses, members, registrations (from ch03a)"
req POST /api/courses '{"title":"We","capacity":0,"fee":10}'
check base "invalid course -> 400 problem+json" 400 'application/problem+json'
req GET /api/khong-co;             check base "unknown route is problem+json 404" 404 'application/problem+json'
req POST /api/courses "{\"title\":\"Smoke course $SUFFIX\",\"capacity\":1,\"fee\":100000}" -H "X-Correlation-Id: create-$SUFFIX"
check base "create course -> 201" 201 'Location:'
CID="$(id_of)"
req GET "/api/courses/$CID";       check base "get by id -> 200" 200 "Smoke course $SUFFIX"
req GET /api/courses/999999;       check base "get missing -> 404" 404 'application/problem+json'
req POST /api/courses "{\"title\":\"Smoke course $SUFFIX\",\"capacity\":5,\"fee\":0}"
check base "duplicate title -> 409" 409 'application/problem+json'
req PUT "/api/courses/$CID" "{\"title\":\"Smoke course $SUFFIX v2\",\"capacity\":1,\"fee\":150000}"
check base "update -> 200" 200 'v2'
req GET '/api/courses?search=Web'
check base "search + registeredCount (seed: 3)" 200 '"registeredCount":3'
req GET '/api/courses?page=0';     check base "page=0 -> 400" 400
EMAIL="smoke.$SUFFIX@dthu.edu.vn"
req POST /api/members "{\"fullName\":\"Smoke One\",\"email\":\"$EMAIL\"}"
check base "create member -> 201" 201 'Location:'
M1="$(id_of)"
req POST /api/members "{\"fullName\":\"Smoke Dup\",\"email\":\"$EMAIL\"}"
check base "duplicate email -> 409" 409
req POST /api/members "{\"fullName\":\"Smoke Two\",\"email\":\"smoke2.$SUFFIX@dthu.edu.vn\"}"
M2="$(id_of)"
req POST "/api/courses/$CID/registrations" "{\"memberId\":$M1}"
check base "register -> 201 pending" 201 '"status":"pending"'
RID="$(id_of)"
req POST "/api/courses/$CID/registrations" "{\"memberId\":$M1}"
check base "register twice -> 409" 409
req POST "/api/courses/$CID/registrations" "{\"memberId\":$M2}"
check base "course full -> 409" 409
req POST /api/courses/999999/registrations "{\"memberId\":$M1}"
check base "register in missing course -> 404" 404
req PATCH "/api/registrations/$RID" '{"status":"confirmed"}'
check base "confirm -> 200" 200 '"status":"confirmed"'
req PATCH "/api/registrations/$RID" '{"status":"cancelled"}'
check base "cancel -> 200" 200
req PATCH "/api/registrations/$RID" '{"status":"confirmed"}'
check base "confirm a cancelled one -> 409" 409
req DELETE "/api/courses/$CID";    check base "delete course that has registrations -> 409" 409

echo "== ch3c-T1 / T2 log files"
if [ $HAVE_LOGS = 1 ]; then
  sleep 1   # let the file sink flush
  L="$(logs)"
  [ -n "$L" ];                                                   ok ch3c-T1 "a logs/eduhub-*.json file exists and is not empty" $?
  printf '%s' "$L" | head -1 | grep -q '^{"@t":';                ok ch3c-T1 "each line is a compact JSON event" $?
  printf '%s' "$L" | grep -q '"Application":"EduHub.Api"';       ok ch3c-T1 "enricher Application is present" $?
  printf '%s' "$L" | grep -q '"MachineName":';                   ok ch3c-T1 "enricher MachineName is present" $?
  printf '%s' "$L" | grep -q '"RequestPath":"/api/courses"';     ok ch3c-T1 "request logging writes RequestPath and StatusCode" $?
  printf '%s' "$L" | grep -q "\"CorrelationId\":\"$CID_SENT\"";  ok ch3c-T2 "log lines carry the CorrelationId sent by the client" $?
  # Service log line and request line of the same request share the id (create-$SUFFIX).
  [ "$(printf '%s' "$L" | grep -c "\"CorrelationId\":\"create-$SUFFIX\"")" -ge 2 ]
  ok ch3c-T2 "service line and request line of one request share the CorrelationId" $?
  printf '%s' "$L" | grep -q '"@mt":"Created course {CourseId} {Title}'; ok ch3c-T2 "service logs with a message template (named properties)" $?
  ! printf '%s' "$L" | grep -qF "$EMAIL";                        ok ch3c-T2 "the member's email is never written to the log" $?
elif [ "${SKIP_LOGFILE:-0}" = 1 ]; then
  skip ch3c-T1 "log-file checks skipped (SKIP_LOGFILE=1: the API runs in Docker and logs to the console)"
else
  FAIL=$((FAIL+1)); printf 'FAIL  %-9s no log folder at %s (file sink not working? set LOG_DIR, or SKIP_LOGFILE=1 for Docker)\n' ch3c-T1 "$LOG_DIR"
fi

echo
echo "Result: $PASS passed, $FAIL failed, $SKIP skipped"
[ $FAIL -eq 0 ]

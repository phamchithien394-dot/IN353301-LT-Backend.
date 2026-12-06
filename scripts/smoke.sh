#!/usr/bin/env bash
# Smoke test for EduHub.Api Ch03B: calls the running API with curl and prints PASS/FAIL per task code (ch3b-T1 ... T6).
# Usage: scripts/smoke.sh [base-url]        (default http://localhost:5081)
# Run the API in Development first (ASPNETCORE_ENVIRONMENT=Development dotnet run) and keep Redis running.
# Needs: curl, openssl. It takes about 20 seconds because the resilience tests wait for timeouts and the circuit breaker.
BASE="${1:-http://localhost:5081}"
ORIGIN="http://localhost:5173"
PASS=0; FAIL=0
SUFFIX="$(date +%s)"
HERE="$(cd "$(dirname "$0")" && pwd)"

# Dev signing key: JWT_SECRET from the environment, else Jwt:SecretKey from appsettings.Development.json.
SECRET="${JWT_SECRET:-$(grep -o '"SecretKey": *"[^"]*"' "$HERE/../appsettings.Development.json" 2>/dev/null | head -1 | sed 's/.*: *"\(.*\)"/\1/')}"

AS=none          # none | admin | member : whose token req() sends
ADMIN_TOKEN=""; MEMBER_TOKEN=""
XH=()            # extra curl arguments for the next request(s), e.g. XH=(-H "Origin: $ORIGIN")

# req METHOD PATH [JSON] -> sets STATUS, HEADERS, BODY
req() {
  local method="$1" path="$2" data="${3:-}" auth=() out
  case "$AS" in
    admin)  [ -n "$ADMIN_TOKEN" ]  && auth=(-H "Authorization: Bearer $ADMIN_TOKEN") ;;
    member) [ -n "$MEMBER_TOKEN" ] && auth=(-H "Authorization: Bearer $MEMBER_TOKEN") ;;
    raw)    [ -n "${RAW_TOKEN:-}" ] && auth=(-H "Authorization: Bearer $RAW_TOKEN") ;;
  esac
  if [ -n "$data" ]; then
    out="$(curl -s -i --max-time 30 -X "$method" "$BASE$path" -H 'Content-Type: application/json' "${auth[@]}" "${XH[@]}" -d "$data")"
  else
    out="$(curl -s -i --max-time 30 -X "$method" "$BASE$path" "${auth[@]}" "${XH[@]}")"
  fi
  STATUS="$(printf '%s' "$out" | head -1 | awk '{print $2}')"
  HEADERS="$(printf '%s' "$out" | tr -d '\r' | sed '/^$/q')"
  BODY="$(printf '%s' "$out" | tr -d '\r' | sed '1,/^$/d')"
}

pass() { PASS=$((PASS+1)); printf 'PASS  %-9s %s\n' "$1" "$2"; }
fail() { FAIL=$((FAIL+1)); printf 'FAIL  %-9s %s\n' "$1" "$2"; [ -n "${3:-}" ] && printf '      %s\n' "$3"; }

# check TASK LABEL EXPECTED_STATUS [SUBSTRING in headers or body] [PRECONDITION 0/1]
# PRECONDITION is used by the invalidation checks: they only count when the entry really was cached before the write.
check() {
  local task="$1" label="$2" expected="$3" needle="${4:-}" pre="${5:-1}" ok=1
  [ "$pre" = 1 ] || ok=0
  [ "$STATUS" = "$expected" ] || ok=0
  if [ -n "$needle" ] && ! printf '%s\n%s' "$HEADERS" "$BODY" | grep -qiF -- "$needle"; then ok=0; fi
  if [ $ok = 1 ]; then pass "$task" "$label ($STATUS)"
  elif [ "$pre" != 1 ]; then fail "$task" "$label: the entry was not cached before the write, so there is nothing to invalidate" 
  else fail "$task" "$label: expected $expected${needle:+ with '$needle'}, got $STATUS" "$(printf '%s' "$BODY" | head -c 200)"; fi
}

# check_not TASK LABEL EXPECTED_STATUS FORBIDDEN_SUBSTRING (headers)
check_not() {
  local task="$1" label="$2" expected="$3" needle="$4"
  if [ "$STATUS" = "$expected" ] && ! printf '%s' "$HEADERS" | grep -qiF -- "$needle"; then pass "$task" "$label ($STATUS)"
  else fail "$task" "$label: expected $expected without '$needle', got $STATUS"; fi
}

# expect TASK LABEL CONDITION(0/1)
expect() { if [ "$3" = 1 ]; then pass "$1" "$2"; else fail "$1" "$2" "${4:-}"; fi; }

id_of() { printf '%s' "$BODY" | grep -o '"id":[0-9]*' | head -1 | cut -d: -f2; }
token_of() { printf '%s' "$BODY" | grep -o '"token":"[^"]*"' | head -1 | cut -d'"' -f4; }
# cached_after PATH: reads PATH twice anonymously; prints 1 when the second read ran no SQL (so the entry is cached).
cached_after() {
  local a b
  AS=none; XH=(); req GET "$1"; a="$(sql_count)"; req GET "$1"; b="$(sql_count)"
  [ -n "$b" ] && [ "$a" = "$b" ] && echo 1 || echo 0
}
sql_count() { AS=none; XH=(); req GET /api/diagnostics/cache; printf '%s' "$BODY" | grep -o '"sqlCommands":[0-9]*' | cut -d: -f2; }
now_ms() { python3 -c 'import time;print(int(time.time()*1000))'; }
# timed_get PATH: GET with no token; sets STATUS/BODY and ELAPSED_MS (not a subshell, so the response stays visible).
timed_get() { local t0; t0=$(now_ms); AS=none; XH=(); req GET "$1"; ELAPSED_MS=$(( $(now_ms) - t0 )); }

b64url() { openssl base64 -A | tr '+/' '-_' | tr -d '='; }
# forge_jwt EXP_OFFSET_SECONDS [SECRET]: a token signed with the dev key, valid or expired on purpose.
forge_jwt() {
  local exp=$(( $(date +%s) + $1 )) key="${2:-$SECRET}" h p
  h="$(printf '{"alg":"HS256","typ":"JWT"}' | b64url)"
  p="$(printf '{"sub":"smoke","iss":"eduhub-api","aud":"eduhub-web","exp":%s}' "$exp" | b64url)"
  printf '%s.%s.%s' "$h" "$p" "$(printf '%s.%s' "$h" "$p" | openssl dgst -sha256 -hmac "$key" -binary | b64url)"
}

echo "== setup: sign-in as the seeded administrator, create a Member account"
AS=none; XH=()
req POST /api/auth/login '{"email":"admin@eduhub.local","password":"Admin@12345"}'
ADMIN_TOKEN="$(token_of)"
[ -n "$ADMIN_TOKEN" ] && echo "      admin token acquired" || echo "      no admin token (ch3b-T5 not done yet): protected endpoints are called anonymously"
MEMBER_EMAIL="smoke.$SUFFIX@example.com"
req POST /api/auth/register "{\"email\":\"$MEMBER_EMAIL\",\"password\":\"Smoke#12345\",\"firstName\":\"Smoke\",\"lastName\":\"Tester\"}"
req POST /api/auth/login "{\"email\":\"$MEMBER_EMAIL\",\"password\":\"Smoke#12345\"}"
MEMBER_TOKEN="$(token_of)"

# Setup data (silent unless it fails): course A (capacity 5) and two enrolment members.
AS=admin; XH=()
req POST /api/courses "{\"title\":\"Smoke course $SUFFIX\",\"capacity\":5,\"fee\":100000}"
CA="$(id_of)"; [ "$STATUS" = 201 ] || fail setup "cannot create the smoke course ($STATUS)" "$BODY"
req POST /api/members "{\"fullName\":\"Smoke One\",\"email\":\"smoke1.$SUFFIX@dthu.edu.vn\"}"; M1="$(id_of)"
req POST /api/members "{\"fullName\":\"Smoke Two\",\"email\":\"smoke2.$SUFFIX@dthu.edu.vn\"}"; M2="$(id_of)"

echo "== ch3b-T1 IMemoryCache: course detail"
S0="$(sql_count)"
AS=none; XH=(); req GET "/api/courses/$CA"; check ch3b-T1 "first read returns the course" 200 "Smoke course $SUFFIX"
S1="$(sql_count)"
req GET "/api/courses/$CA";                  check ch3b-T1 "second read returns the course" 200 "Smoke course $SUFFIX"
S2="$(sql_count)"
expect ch3b-T1 "first read ran SQL (miss: $S0 -> $S1)" "$([ "${S1:-0}" -gt "${S0:-0}" ] && echo 1 || echo 0)"
expect ch3b-T1 "second read ran NO SQL (hit: $S1 -> $S2)" "$([ -n "$S2" ] && [ "$S2" = "$S1" ] && echo 1 || echo 0)"
P="$(cached_after "/api/courses/$CA")"
AS=admin; req PUT "/api/courses/$CA" "{\"title\":\"Smoke course $SUFFIX v2\",\"capacity\":5,\"fee\":150000}"
AS=none;  req GET "/api/courses/$CA";        check ch3b-T1 "read after PUT shows the new title (cache invalidated)" 200 "v2" "$P"
P="$(cached_after "/api/courses/$CA")"
AS=admin; req POST "/api/courses/$CA/registrations" "{\"memberId\":$M1}"
AS=none;  req GET "/api/courses/$CA";        check ch3b-T1 "read after a registration shows registeredCount 1" 200 '"registeredCount":1' "$P"
AS=admin; req POST /api/courses "{\"title\":\"Smoke delete $SUFFIX\",\"capacity\":1,\"fee\":0}"; CD="$(id_of)"
P="$(cached_after "/api/courses/$CD")"
AS=admin; req DELETE "/api/courses/$CD"
AS=none;  req GET "/api/courses/$CD";        check ch3b-T1 "read after DELETE is 404 (not served from cache)" 404 "" "$P"
req GET /api/courses/999999;                 check ch3b-T1 "missing course is 404 problem+json" 404 'application/problem+json'

echo "== ch3b-T2 Redis (IDistributedCache): course list"
AS=none; XH=(); req GET /api/diagnostics/cache
check ch3b-T2 "IDistributedCache is backed by Redis" 200 'Redis'
Q="/api/courses?search=$SUFFIX&size=50"
timed_get "$Q"; T_MISS=$ELAPSED_MS; check ch3b-T2 "list returns the smoke course" 200 "Smoke course $SUFFIX"
S1="$(sql_count)"
timed_get "$Q"; T_HIT=$ELAPSED_MS
S2="$(sql_count)"
expect ch3b-T2 "second list read ran NO SQL (hit: $S1 -> $S2)" "$([ -n "$S2" ] && [ "$S2" = "$S1" ] && echo 1 || echo 0)"
echo "      info: list latency miss ${T_MISS} ms, hit ${T_HIT} ms (informational, not a check)"
P="$(cached_after "$Q")"
AS=admin; req POST /api/courses "{\"title\":\"Smoke list $SUFFIX\",\"capacity\":5,\"fee\":0}"; CB="$(id_of)"
AS=none;  req GET "$Q";                       check ch3b-T2 "list after POST contains the new course (invalidated)" 200 "Smoke list $SUFFIX" "$P"
req GET "/api/courses?search=$SUFFIX&size=1"
N="$(printf '%s' "$BODY" | grep -o '"id":' | wc -l | tr -d ' ')"
expect ch3b-T2 "size is part of the cache key (size=1 returns 1 item, got $N)" "$([ "$N" = 1 ] && echo 1 || echo 0)"
P="$(cached_after "$Q")"
AS=admin; req POST "/api/courses/$CB/registrations" "{\"memberId\":$M2}"
AS=none;  req GET "$Q"
CNT="$(printf '%s' "$BODY" | grep -o "\"id\":$CB,[^}]*" | grep -o '"registeredCount":[0-9]*' | cut -d: -f2)"
expect ch3b-T2 "list after a registration shows registeredCount 1 for the new course (got ${CNT:-none})" "$([ "$P" = 1 ] && [ "$CNT" = 1 ] && echo 1 || echo 0)"
P="$(cached_after "$Q")"
AS=admin; req PUT "/api/courses/$CB" "{\"title\":\"Smoke list $SUFFIX v2\",\"capacity\":5,\"fee\":0}"
AS=none;  req GET "$Q";                       check ch3b-T2 "list after PUT shows the new title" 200 "Smoke list $SUFFIX v2" "$P"

echo "== ch3b-T3 Output Caching and Cache-Control: catalog"
AS=none; XH=()
req GET /api/courses/catalog
check ch3b-T3 "catalog returns courses with Cache-Control max-age=30" 200 'max-age=30'
check ch3b-T3 "catalog is public (Cache-Control: public)" 200 'public'
S1="$(sql_count)"; req GET /api/courses/catalog; S2="$(sql_count)"
expect ch3b-T3 "second catalog read ran NO SQL (Output Cache hit: $S1 -> $S2)" "$([ -n "$S2" ] && [ "$S2" = "$S1" ] && echo 1 || echo 0)"
P="$(cached_after /api/courses/catalog)"
AS=admin; req POST /api/courses "{\"title\":\"Smoke catalog $SUFFIX\",\"capacity\":5,\"fee\":0}"; CC="$(id_of)"
AS=none;  req GET /api/courses/catalog;       check ch3b-T3 "POST evicts the tag: catalog shows the new course" 200 "Smoke catalog $SUFFIX" "$P"
P="$(cached_after /api/courses/catalog)"
AS=admin; req PUT "/api/courses/$CC" "{\"title\":\"Smoke catalog $SUFFIX v2\",\"capacity\":5,\"fee\":0}"
AS=none;  req GET /api/courses/catalog;       check ch3b-T3 "PUT evicts the tag: catalog shows the new title" 200 "catalog $SUFFIX v2" "$P"
P="$(cached_after /api/courses/catalog)"
AS=admin; req DELETE "/api/courses/$CC"
AS=none;  req GET /api/courses/catalog
if [ "$P" != 1 ]; then fail ch3b-T3 "DELETE evicts the tag: the catalog was not cached before the delete, so there is nothing to evict"
elif printf '%s' "$BODY" | grep -qF "catalog $SUFFIX"; then fail ch3b-T3 "DELETE evicts the tag: deleted course still in the catalog"; else pass ch3b-T3 "DELETE evicts the tag: deleted course is gone from the catalog ($STATUS)"; fi

echo "== ch3b-T4 typed HttpClient + resilience (local fake weather API)"
AS=none; XH=()
ctl() { req PUT "/fake-weather/_control?mode=$1${2:+&failures=$2}"; }
ctl ok;                                      req GET /api/weather
check ch3b-T4 "GET /api/weather returns the current temperature" 200 '"temperature_2m":28.4'
req GET /fake-weather/_control
check ch3b-T4 "typed client builds the URL (latitude, longitude, current fields)" 200 'latitude=10.46&longitude=105.63&current='
ctl flaky 2;                                 req GET /api/weather
check ch3b-T4 "retry hides two transient 500s" 200 '"temperature_2m"'
req GET /fake-weather/_control;              check ch3b-T4 "fake was called 3 times (2 failures + 1 success)" 200 '"calls":3'
ctl badjson;                                 req GET /api/weather
check ch3b-T4 "unreadable JSON becomes 502 problem+json" 502 'application/problem+json'
sleep 5   # let the circuit breaker's sampling window forget the failures above
ctl error;                                   req GET /api/weather
check ch3b-T4 "permanent 500 becomes 502 after the retries" 502 'application/problem+json'
req GET /fake-weather/_control;              check ch3b-T4 "retry made 4 calls (1 + 3 retries)" 200 '"calls":4'
req GET /api/weather
check ch3b-T4 "too many failures open the circuit: 503" 503 'application/problem+json'
OPEN_STATUS="$STATUS"
req GET /fake-weather/_control;              CALLS_NOW="$(printf '%s' "$BODY" | grep -o '"calls":[0-9]*' | cut -d: -f2)"
req GET /api/weather
req GET /fake-weather/_control
CALLS_AFTER="$(printf '%s' "$BODY" | grep -o '"calls":[0-9]*' | cut -d: -f2)"
expect ch3b-T4 "an open circuit does not call the fake at all ($CALLS_NOW -> $CALLS_AFTER)" "$([ "$OPEN_STATUS" = 503 ] && [ -n "$CALLS_NOW" ] && [ "$CALLS_NOW" = "$CALLS_AFTER" ] && echo 1 || echo 0)"
ctl ok; sleep 4   # break duration is 3 s in Development
req GET /api/weather
check ch3b-T4 "circuit closes again after the break: 200" 200 '"temperature_2m"'
ctl slow
T0=$(now_ms); req GET /api/weather; T1=$(now_ms)
check ch3b-T4 "a slow API becomes 504 problem+json" 504 'application/problem+json'
SLOW_STATUS="$STATUS"
expect ch3b-T4 "the call was cut short by the timeouts ($((T1 - T0)) ms, limit 6000)" "$([ "$SLOW_STATUS" = 504 ] && [ $((T1 - T0)) -lt 6000 ] && echo 1 || echo 0)"
ctl ok

echo "== ch3b-T5 Identity + JWT"
AS=none; XH=()
req POST /api/auth/register "{\"email\":\"weak.$SUFFIX@example.com\",\"password\":\"abc\",\"firstName\":\"A\",\"lastName\":\"B\"}"
check ch3b-T5 "weak password -> 400 problem+json" 400 'application/problem+json'
check ch3b-T5 "400 names the Password field" 400 '"Password"'
req POST /api/auth/register '{"email":"not-an-email","password":"Smoke#12345","firstName":"A","lastName":"B"}'
check ch3b-T5 "invalid email -> 400" 400 '"errors"'
UNIQ="reg.$SUFFIX@example.com"
req POST /api/auth/register "{\"email\":\"$UNIQ\",\"password\":\"Smoke#12345\",\"firstName\":\"Nguyễn\",\"lastName\":\"An\"}"
check ch3b-T5 "register -> 201 with the Member role" 201 'Member'
req POST /api/auth/register "{\"email\":\"$UNIQ\",\"password\":\"Smoke#12345\",\"firstName\":\"X\",\"lastName\":\"Y\"}"
check ch3b-T5 "register the same email again -> 409" 409 'application/problem+json'
req POST /api/auth/login "{\"email\":\"$UNIQ\",\"password\":\"Wrong#12345\"}"
check ch3b-T5 "wrong password -> 401 problem+json" 401 'application/problem+json'
BODY_WRONG_PW="$BODY"
req POST /api/auth/login "{\"email\":\"nobody.$SUFFIX@example.com\",\"password\":\"Wrong#12345\"}"
expect ch3b-T5 "unknown email gets the same 401 answer as a wrong password" "$([ "$STATUS" = 401 ] && [ "$(printf '%s' "$BODY" | grep -o '"detail":"[^"]*"')" = "$(printf '%s' "$BODY_WRONG_PW" | grep -o '"detail":"[^"]*"')" ] && echo 1 || echo 0)"
req POST /api/auth/login "{\"email\":\"$UNIQ\",\"password\":\"Smoke#12345\"}"
check ch3b-T5 "login -> 200 with a three-part JWT" 200 '"token":"'
TOK="$(token_of)"
expect ch3b-T5 "token has the form xxx.yyy.zzz" "$(printf '%s' "$TOK" | grep -Eq '^[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+$' && echo 1 || echo 0)"
PAY="$(printf '%s' "$TOK" | cut -d. -f2 | tr '_-' '/+')"; while [ $(( ${#PAY} % 4 )) -ne 0 ]; do PAY="$PAY="; done
PJSON="$(printf '%s' "$PAY" | openssl base64 -d -A 2>/dev/null)"
EXP="$(printf '%s' "$PJSON" | grep -o '"exp":[0-9]*' | cut -d: -f2)"
LEFT=$(( ${EXP:-0} - $(date +%s) ))
expect ch3b-T5 "access token is short-lived: expires in ${LEFT}s (0 < t <= 3600)" "$([ "$LEFT" -gt 0 ] && [ "$LEFT" -le 3600 ] && echo 1 || echo 0)"
expect ch3b-T5 "token payload carries the role and never the password" "$(printf '%s' "$PJSON" | grep -q 'Member' && ! printf '%s' "$PJSON" | grep -qi 'password\|Smoke#' && echo 1 || echo 0)"
AS=none; req GET /api/auth/me;               check ch3b-T5 "GET /api/auth/me without a token -> 401" 401
RAW_TOKEN="$TOK"; AS=raw; req GET /api/auth/me
check ch3b-T5 "GET /api/auth/me with the token -> 200 and the e-mail" 200 "$UNIQ"
RAW_TOKEN="$(forge_jwt 3600)"; req GET /api/auth/me
check ch3b-T5 "control: a token forged with the right key and a future exp is accepted" 200
RAW_TOKEN="$(forge_jwt -3600)"; req GET /api/auth/me
check ch3b-T5 "expired token -> 401 invalid_token" 401 'invalid_token'
RAW_TOKEN="$(forge_jwt 3600 'another-secret-that-is-long-enough-1234567890')"; req GET /api/auth/me
check ch3b-T5 "token signed with another key -> 401" 401 'invalid_token'
# Privilege escalation attempt: keep a real header and signature, swap in a payload that claims to be an Admin.
H="$(printf '%s' "$TOK" | cut -d. -f1)"; SIG="$(printf '%s' "$TOK" | cut -d. -f3)"
FP="$(printf '{"sub":"x","http://schemas.microsoft.com/ws/2008/06/identity/claims/role":"Admin","iss":"eduhub-api","aud":"eduhub-web","exp":%s}' "$(( $(date +%s) + 3600 ))" | b64url)"
RAW_TOKEN="$H.$FP.$SIG"; req GET /api/auth/me
check ch3b-T5 "token with a modified payload -> 401" 401 'invalid_token'

echo "== ch3b-T6 authorization policies and CORS"
XH=(); AS=none
req GET /api/courses;                        check ch3b-T6 "public GET /api/courses needs no token" 200
req POST /api/courses "{\"title\":\"Anon $SUFFIX\",\"capacity\":5,\"fee\":0}"
check ch3b-T6 "POST /api/courses without a token -> 401" 401
AS=member; req POST /api/courses "{\"title\":\"Member $SUFFIX\",\"capacity\":5,\"fee\":0}"
check ch3b-T6 "POST /api/courses as Member -> 403" 403
AS=admin;  req POST /api/courses "{\"title\":\"Admin $SUFFIX\",\"capacity\":5,\"fee\":0}"
check ch3b-T6 "POST /api/courses as Admin -> 201" 201; CE="$(id_of)"
AS=member; req PUT "/api/courses/$CE" "{\"title\":\"Admin $SUFFIX v2\",\"capacity\":5,\"fee\":0}"
check ch3b-T6 "PUT /api/courses/{id} as Member -> 403" 403
AS=member; req DELETE "/api/courses/$CE"
check ch3b-T6 "DELETE as Member (no Permission claim) -> 403" 403
AS=none;   req DELETE "/api/courses/$CE"
check ch3b-T6 "DELETE without a token -> 401" 401
AS=admin;  req DELETE "/api/courses/$CE"
check ch3b-T6 "DELETE as Admin (claim Permission=courses.delete) -> 204" 204
AS=none;   req GET /api/members;             check ch3b-T6 "GET /api/members without a token -> 401" 401
AS=member; req GET /api/members;             check ch3b-T6 "GET /api/members as Member -> 403" 403
AS=admin;  req GET /api/members;             check ch3b-T6 "GET /api/members as Admin -> 200" 200
AS=none;   req POST "/api/courses/$CA/registrations" "{\"memberId\":$M2}"
check ch3b-T6 "register for a course without a token -> 401" 401
AS=member; req GET "/api/courses/$CA/registrations"
check ch3b-T6 "list registrations as Member -> 403" 403
AS=admin;  req GET "/api/courses/$CA/registrations"
check ch3b-T6 "list registrations as Admin -> 200" 200 'Smoke One'
AS=none
XH=(-H "Origin: $ORIGIN" -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: authorization,content-type')
req OPTIONS /api/courses
check ch3b-T6 "CORS preflight from $ORIGIN is allowed" 204 "Access-Control-Allow-Origin: $ORIGIN"
check ch3b-T6 "preflight allows the Authorization header" 204 'authorization'
XH=(-H 'Origin: http://evil.example' -H 'Access-Control-Request-Method: POST')
req OPTIONS /api/courses
check_not ch3b-T6 "CORS preflight from an unknown origin gets no Allow-Origin" 204 'Access-Control-Allow-Origin'
XH=(-H "Origin: $ORIGIN")
req GET /api/members
check ch3b-T6 "a 401 response still carries the CORS header (UseCors runs first)" 401 "Access-Control-Allow-Origin: $ORIGIN"
XH=()

echo
echo "Result: $PASS passed, $FAIL failed"
[ $FAIL -eq 0 ]

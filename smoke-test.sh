#!/usr/bin/env bash
BASE="${BASE:-http://127.0.0.1:5000}"
case "$BASE" in
  http://127.0.0.1*|http://localhost*) ;;
  *) if [ "$ALLOW_REMOTE" != "1" ]; then echo "Refusing to run against $BASE (set ALLOW_REMOTE=1 to override)"; exit 2; fi ;;
esac

PASS=0; FAIL=0; SKIP=0
TMP="$(mktemp)"
cleanup() {
  rm -f "$TMP"
  [ -n "$RACE_DIR" ] && rm -rf "$RACE_DIR"
  if [ -n "$ADMIN_TOKEN" ]; then
    for u in "students/$STUDENT_ID" "routes/$ROUTE_ID" "routes/$RACE_ROUTE_ID"; do
      case "$u" in */) continue ;; esac
      curl -s -o /dev/null -X PUT -H "Authorization: Bearer $ADMIN_TOKEN" --max-time 10 "$BASE/api/$u/deactivate"
    done
  fi
}
trap cleanup EXIT
CODE=""; BODY=""
TODAY="$(date +%F)"; STAMP="$(date +%s)"

ask() {
  if [ -z "${!1}" ]; then
    if [ "$3" = "secret" ]; then read -rsp "$2: " "$1"; echo; else read -rp "$2: " "$1"; fi
  fi
}

req() {
  local m="$1" p="$2" t="$3" d="$4"
  local args=(-s -o "$TMP" -w "%{http_code}" -X "$m" --max-time 20)
  [ -n "$t" ] && args+=(-H "Authorization: Bearer $t")
  [ -n "$d" ] && args+=(-H "Content-Type: application/json" -d "$d")
  CODE="$(curl "${args[@]}" "$BASE$p")"
  BODY="$(cat "$TMP")"
}

check() {
  if [[ "$CODE" =~ ^($2)$ ]]; then
    PASS=$((PASS+1)); printf "PASS  %s (%s)\n" "$1" "$CODE"
  else
    FAIL=$((FAIL+1)); printf "FAIL  %s (got %s, expected %s)\n" "$1" "$CODE" "$2"
    printf "      %s\n" "$(echo "$BODY" | head -c 200)"
  fi
}

assert() {
  local n="$1"; shift
  if "$@" >/dev/null 2>&1; then PASS=$((PASS+1)); printf "PASS  %s\n" "$n"
  else FAIL=$((FAIL+1)); printf "FAIL  %s\n" "$n"; fi
}

skip() { SKIP=$((SKIP+1)); printf "SKIP  %s (%s)\n" "$1" "$2"; }
same() { [ -n "$1" ] && [ "$1" = "$2" ]; }
differs() { [ -n "$1" ] && [ -n "$2" ] && [ "$1" != "$2" ]; }

jget() {
  python3 -c 'import sys,json
try:
    d=json.load(sys.stdin)
    for k in sys.argv[1].split("."):
        d=d[k]
    print(d)
except Exception:
    pass' "$1"
}

jbody() { U="$1" P="$2" python3 -c 'import os,json;print(json.dumps({"username":os.environ["U"],"password":os.environ["P"]}))'; }
has_route() { echo "$BODY" | RID="$ROUTE_ID" python3 -c 'import sys,json,os;d=json.load(sys.stdin);sys.exit(0 if any(str(r.get("id"))==os.environ["RID"] and r.get("active") for r in d) else 1)'; }
has_trip() { echo "$BODY" | TID="$TRIP_ID" python3 -c 'import sys,json,os;d=json.load(sys.stdin);sys.exit(0 if any(str(t.get("id"))==os.environ["TID"] for t in d) else 1)'; }
qr_from_students() {
  echo "$BODY" | python3 -c 'import sys,json,re
d=json.load(sys.stdin)
if isinstance(d,dict):
    for v in d.values():
        if isinstance(v,list):
            d=v
            break
for s in (d if isinstance(d,list) else []):
    if s.get("active") is False:
        continue
    for k,v in s.items():
        if re.search("qr",k,re.I) and isinstance(v,str) and 0<len(v)<200:
            print(v)
            sys.exit(0)'
}
count_race() { echo "$BODY" | RID="$RACE_ROUTE_ID" python3 -c 'import sys,json,os;d=json.load(sys.stdin);print(sum(1 for t in d if str(t.get("routeId"))==os.environ["RID"]))'; }
finish() {
  echo
  echo "== RESULT: $PASS passed, $FAIL failed, $SKIP skipped =="
  [ "$FAIL" -eq 0 ]
}

echo "== Static pages =="
for p in / /admin/login.html /admin/dashboard.html /admin/routes.html; do
  req GET "$p" ""; check "GET $p" 200
  if [ "$CODE" = "000" ]; then echo "Server not reachable at $BASE"; exit 2; fi
done

echo; echo "== Credentials =="
ask ADMIN_USER "Admin username"
ask ADMIN_PASS "Admin password" secret
ask SUP_USER "Supervisor username (test account)"
ask SUP_PASS "Supervisor password" secret

echo; echo "== Auth =="
req POST /api/supervisors/login "" "$(jbody "$ADMIN_USER" "$ADMIN_PASS")"; check "admin login" 200
ADMIN_TOKEN="$(echo "$BODY" | jget token)"
req POST /api/supervisors/login "" "$(jbody "$SUP_USER" "$SUP_PASS")"; check "supervisor login" 200
SUP_TOKEN="$(echo "$BODY" | jget token)"
if [ -z "$ADMIN_TOKEN" ] || [ -z "$SUP_TOKEN" ]; then echo "Missing token, cannot continue"; finish; exit 1; fi
req POST /api/supervisors/login "" "$(jbody "nobody-smoke-$STAMP" "wrong-password")"; check "wrong login rejected" "400|401"
req GET /api/routes ""; check "no token -> 401" 401

echo; echo "== Permissions =="
req GET /api/dashboard "$SUP_TOKEN"; check "supervisor blocked: dashboard" 403
req GET /api/exceptions "$SUP_TOKEN"; check "supervisor blocked: exceptions" 403
req POST /api/routes "$SUP_TOKEN" "{\"name\":\"SMOKE-denied-$STAMP\",\"description\":\"x\"}"; check "supervisor blocked: create route" 403

echo; echo "== Admin reads =="
for p in /api/dashboard /api/dashboard/live /api/dashboard/recent-activity /api/exceptions /api/routes /api/buses /api/drivers /api/students /api/supervisors "/api/trips?date=$TODAY"; do
  req GET "$p" "$ADMIN_TOKEN"; check "admin GET $p" 200
done

echo; echo "== Trip flow (test route) =="
req POST /api/routes "$ADMIN_TOKEN" "{\"name\":\"SMOKE-$STAMP\",\"description\":\"smoke test, safe to ignore\"}"; check "admin creates test route" 200
ROUTE_ID="$(echo "$BODY" | jget id)"
if [ -z "$ROUTE_ID" ]; then echo "No route id, cannot continue"; finish; exit 1; fi

req GET /api/routes "$SUP_TOKEN"; check "supervisor GET /api/routes" 200
assert "active test route visible to supervisor" has_route

T1="{\"routeId\":$ROUTE_ID,\"tripType\":1,\"date\":\"$TODAY\",\"busId\":null,\"driverId\":null}"
T2="{\"routeId\":$ROUTE_ID,\"tripType\":2,\"date\":\"$TODAY\",\"busId\":null,\"driverId\":null}"
T0="{\"routeId\":$ROUTE_ID,\"tripType\":0,\"date\":\"$TODAY\",\"busId\":null,\"driverId\":null}"
TX="{\"routeId\":999999,\"tripType\":1,\"date\":\"$TODAY\",\"busId\":null,\"driverId\":null}"

req POST /api/trips "$SUP_TOKEN" "$T1"; check "create Morning trip" 200
TRIP_ID="$(echo "$BODY" | jget id)"
if [ -z "$TRIP_ID" ]; then echo "No trip id, cannot continue"; finish; exit 1; fi
req POST /api/trips "$SUP_TOKEN" "$T1"; check "repeat create returns existing" 200
assert "same trip id on repeat" same "$TRIP_ID" "$(echo "$BODY" | jget id)"
req POST /api/trips "$SUP_TOKEN" "$T2"; check "create Afternoon trip" 200
AFT_ID="$(echo "$BODY" | jget id)"
assert "Afternoon is a different trip" differs "$TRIP_ID" "$AFT_ID"
req POST /api/trips "$SUP_TOKEN" "$T0"; check "invalid TripType rejected" 400
req POST /api/trips "$SUP_TOKEN" "$TX"; check "unknown route rejected" 400
req GET "/api/trips?date=$TODAY" "$SUP_TOKEN"; check "supervisor lists today trips" 200
assert "new trip appears in today's list" has_trip

req POST "/api/trips/$TRIP_ID/start" "$SUP_TOKEN"; check "start trip" 200
req POST "/api/trips/$TRIP_ID/start" "$SUP_TOKEN"; check "start again -> 400" 400
assert "AlreadyStarted code returned" grep -q AlreadyStarted <<< "$BODY"
req POST "/api/trips/$AFT_ID/end" "$SUP_TOKEN"; check "end a not-started trip -> 400" 400

echo; echo "== Scanning =="
req POST /api/boarding/scan "$SUP_TOKEN" "{\"qrToken\":\"not-a-real-token\",\"tripId\":$TRIP_ID}"; check "invalid QR rejected (no 500)" "400|404"

req POST /api/students "$ADMIN_TOKEN" "{\"fullName\":\"SMOKE Student $STAMP\",\"grade\":\"1\",\"class\":\"A\",\"section\":null}"; check "admin creates test student" "200|201"
STUDENT_ID="$(echo "$BODY" | jget studentId)"
QR="$(echo "$BODY" | jget qrToken)"
if [ -z "$STUDENT_ID" ] || [ -z "$QR" ]; then
  skip "real scan + duplicate scan" "student create did not return studentId/qrToken"
else
  req POST /api/boarding/scan "$SUP_TOKEN" "{\"qrToken\":\"$QR\",\"tripId\":$TRIP_ID}"; check "real scan" 200
  SCAN_RESULT="$(echo "$BODY" | jget result)"
  echo "      info: result=$SCAN_RESULT (1=Allowed 2=Denied 3=Override) message=$(echo "$BODY" | jget message)"
  req POST /api/boarding/scan "$SUP_TOKEN" "{\"qrToken\":\"$QR\",\"tripId\":$TRIP_ID}"; check "duplicate scan -> 409" 409
  req GET "/api/trips/$TRIP_ID/summary" "$SUP_TOKEN"; check "trip summary after scan" 200
  if [ "$SCAN_RESULT" = "1" ]; then
    assert "summary: exactly 1 processed, 1 allowed" same "1-1" "$(echo "$BODY" | jget processed)-$(echo "$BODY" | jget allowed)"
  else
    skip "summary counts" "scan was not Allowed (student may not be assigned to the route); check result above"
  fi
fi
req GET "/api/trips/$TRIP_ID" "$SUP_TOKEN"; check "trip detail" 200
req GET /api/dashboard/live "$ADMIN_TOKEN"; check "dashboard live after activity" 200

echo; echo "== Race: 8 simultaneous creates of the same trip =="
req POST /api/routes "$ADMIN_TOKEN" "{\"name\":\"SMOKE-race-$STAMP\",\"description\":\"smoke test, safe to ignore\"}"; check "create race test route" 200
RACE_ROUTE_ID="$(echo "$BODY" | jget id)"
if [ -z "$RACE_ROUTE_ID" ]; then
  skip "race test" "no race route id"
else
  TR="{\"routeId\":$RACE_ROUTE_ID,\"tripType\":1,\"date\":\"$TODAY\",\"busId\":null,\"driverId\":null}"
  RACE_DIR="$(mktemp -d)"
  for i in 1 2 3 4 5 6 7 8; do
    curl -s -o "$RACE_DIR/$i.body" -w "%{http_code}\n" -X POST --max-time 20 \
      -H "Authorization: Bearer $SUP_TOKEN" -H "Content-Type: application/json" \
      -d "$TR" "$BASE/api/trips" > "$RACE_DIR/$i.code" &
  done
  wait
  OKS="$(cat "$RACE_DIR"/*.code | grep -c '^200$')"
  echo "      info: $OKS of 8 requests returned 200"
  req GET "/api/trips?date=$TODAY" "$SUP_TOKEN"
  RACE_COUNT="$(count_race)"
  assert "exactly 1 trip exists after 8 simultaneous creates (found $RACE_COUNT)" same "1" "$RACE_COUNT"
  [ "$RACE_COUNT" != "1" ] && echo "      race confirmed: needs a unique index on (RouteId, TripType, Date)"
fi

echo; echo "== End and lifecycle =="
req POST "/api/trips/$TRIP_ID/end" "$SUP_TOKEN"; check "end trip" 200
req POST "/api/trips/$TRIP_ID/end" "$SUP_TOKEN"; check "end again -> 400" 400
req POST /api/trips "$SUP_TOKEN" "$T1"; check "recreate completed trip -> 409" 409
req PUT "/api/routes/$ROUTE_ID/deactivate" "$ADMIN_TOKEN"; check "admin deactivates test route" "200|204"
req POST /api/trips "$SUP_TOKEN" "$T2"; check "trip on inactive route rejected" 400

echo; echo "== Test data cleanup =="
if [ -n "$STUDENT_ID" ]; then req PUT "/api/students/$STUDENT_ID/deactivate" "$ADMIN_TOKEN"; check "deactivate test student" "200|204"; fi
if [ -n "$RACE_ROUTE_ID" ]; then req PUT "/api/routes/$RACE_ROUTE_ID/deactivate" "$ADMIN_TOKEN"; check "deactivate race route" "200|204"; fi

echo; echo "== Logout =="
req POST /api/supervisors/logout "$SUP_TOKEN"; check "supervisor logout" "200|204"
req GET /api/routes "$SUP_TOKEN"; check "token dead after logout" 401
req POST /api/supervisors/logout "$ADMIN_TOKEN"; check "admin logout" "200|204"

finish
exit $?

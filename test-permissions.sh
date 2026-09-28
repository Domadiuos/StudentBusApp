#!/usr/bin/env bash
BASE="http://localhost:5000"

read -rp  "Admin username: " AU
read -rsp "Admin password: " AP; echo
read -rp  "Supervisor username: " SU
read -rsp "Supervisor password: " SP; echo

login() { # user pass label
  local out code body
  out=$(curl -s -w "\n%{http_code}" -X POST "$BASE/api/supervisors/login" \
    -H "Content-Type: application/json" \
    -d "{\"username\":\"$1\",\"password\":\"$2\"}")
  code=${out##*$'\n'}; body=${out%$'\n'*}
  if [ "$code" != "200" ]; then
    echo "$3 login failed: HTTP $code $body" >&2; return 1
  fi
  echo "$body" | python3 -c 'import sys,json; d=json.load(sys.stdin); print(d.get("token",""))' 2>/dev/null
}

ADMIN_T=$(login "$AU" "$AP" admin)           || exit 1
SUP_T=$(login "$SU" "$SP" supervisor)        || exit 1
[ -z "$ADMIN_T" ] && echo "admin: 200 but no 'token' field. Raw login response needed." && exit 1
[ -z "$SUP_T" ]   && echo "supervisor: 200 but no 'token' field. Raw login response needed." && exit 1

check() { # method path token label
  printf "%-6s %-22s %-11s" "$1" "$2" "$4"
  curl -s -o /dev/null -w "%{http_code}\n" -X "$1" "$BASE$2" \
    -H "Authorization: Bearer $3" -H "Content-Type: application/json" -d '{}'
}

echo "== Writes: supervisor must be 403 | admin must NOT be 401/403 =="
for ep in "POST /api/students" "POST /api/routes" "POST /api/buses" "POST /api/drivers"; do
  set -- $ep
  check "$1" "$2" "$SUP_T"   supervisor
  check "$1" "$2" "$ADMIN_T" admin
done

echo "== Reads: expect 200 for both =="
for p in students routes buses drivers supervisors; do
  check GET "/api/$p" "$SUP_T"   supervisor
  check GET "/api/$p" "$ADMIN_T" admin
done

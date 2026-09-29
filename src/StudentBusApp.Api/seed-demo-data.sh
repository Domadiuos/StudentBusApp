#!/usr/bin/env bash
set -e

DB_URL="postgresql://studentbus:StudentBus2024!@localhost:5433/studentbus"
BASE="http://localhost:5000"

if [ -z "$ADMIN_TOKEN" ]; then
  read -rp  "Admin username: " AU
  read -rsp "Admin password: " AP; echo
  ADMIN_TOKEN=$(curl -s -X POST "$BASE/api/supervisors/login" \
    -H "Content-Type: application/json" \
    -d "{\"username\":\"$AU\",\"password\":\"$AP\"}" \
    | python3 -c 'import sys,json; print(json.load(sys.stdin)["token"])')
fi
echo "Admin token length: ${#ADMIN_TOKEN}"

jpost() {
  curl -s -X POST "$BASE$1" -H "Authorization: Bearer $2" -H "Content-Type: application/json" -d "$3"
}

echo "== 1. Route =="
ROUTE=$(jpost /api/routes "$ADMIN_TOKEN" '{"name":"Route A - Maadi","description":"Seed route for testing"}')
echo "$ROUTE"
ROUTE_ID=$(echo "$ROUTE" | python3 -c 'import sys,json; print(json.load(sys.stdin)["id"])')

echo "== 2. Bus =="
BUS=$(jpost /api/buses "$ADMIN_TOKEN" '{"vehicleNumber":"CAI-1234","seatCapacity":30}')
echo "$BUS"
BUS_ID=$(echo "$BUS" | python3 -c 'import sys,json; print(json.load(sys.stdin)["id"])')

echo "== 3. Driver =="
DRIVER=$(jpost /api/drivers "$ADMIN_TOKEN" '{"name":"Ahmed Mostafa","phone":"01011122233"}')
echo "$DRIVER"
DRIVER_ID=$(echo "$DRIVER" | python3 -c 'import sys,json; print(json.load(sys.stdin)["id"])')

echo "== 4. Supervisor (new, non-admin) =="
SUP=$(jpost /api/supervisors "$ADMIN_TOKEN" '{"name":"Sara Adel","phone":"01099988877","username":"sara.supervisor","password":"Supervisor@123"}')
echo "$SUP"
SUP_ID=$(echo "$SUP" | python3 -c 'import sys,json; print(json.load(sys.stdin)["id"])')

echo "== 5. Supervisor login =="
SUP_TOKEN=$(curl -s -X POST "$BASE/api/supervisors/login" \
  -H "Content-Type: application/json" \
  -d '{"username":"sara.supervisor","password":"Supervisor@123"}' \
  | python3 -c 'import sys,json; print(json.load(sys.stdin)["token"])')
echo "Supervisor token length: ${#SUP_TOKEN}"

echo "== 6. Trip (Morning, created BY the supervisor) =="
TODAY=$(date +%F)
TRIP=$(jpost /api/trips "$SUP_TOKEN" "{\"routeId\":$ROUTE_ID,\"tripType\":0,\"date\":\"$TODAY\",\"busId\":$BUS_ID,\"driverId\":$DRIVER_ID}")
echo "$TRIP"
TRIP_ID=$(echo "$TRIP" | python3 -c 'import sys,json; print(json.load(sys.stdin)["id"])')

echo "== 7. Real student QR token from DB =="
STUDENT_ROW=$(psql "$DB_URL" -t -A -F'|' -c "SELECT \"Id\", \"QrToken\", \"FullName\" FROM \"Students\" WHERE \"Active\" = true LIMIT 1;")
if [ -z "$STUDENT_ROW" ]; then
  echo "No active student found in DB. Add a student first."; exit 1
fi
STUDENT_ID=$(echo "$STUDENT_ROW" | cut -d'|' -f1)
QR_TOKEN=$(echo "$STUDENT_ROW" | cut -d'|' -f2)
STUDENT_NAME=$(echo "$STUDENT_ROW" | cut -d'|' -f3)
echo "Using student: $STUDENT_NAME (id=$STUDENT_ID)"

echo "== 8a. Real scan (should be Allowed) =="
jpost /api/boarding/scan "$SUP_TOKEN" "{\"qrToken\":\"$QR_TOKEN\",\"tripId\":$TRIP_ID}" | python3 -m json.tool

echo "== 8b. Bad scan (fake QR, should show up in Exceptions) =="
jpost /api/boarding/scan "$SUP_TOKEN" "{\"qrToken\":\"this-token-does-not-exist\",\"tripId\":$TRIP_ID}"
echo

echo "== 9. Re-check dashboard / live / exceptions with ADMIN token =="
curl -s -H "Authorization: Bearer $ADMIN_TOKEN" "$BASE/api/dashboard" | python3 -m json.tool
curl -s -H "Authorization: Bearer $ADMIN_TOKEN" "$BASE/api/dashboard/live" | python3 -m json.tool
curl -s -H "Authorization: Bearer $ADMIN_TOKEN" "$BASE/api/exceptions" | python3 -m json.tool

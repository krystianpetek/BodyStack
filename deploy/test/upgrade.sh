#!/usr/bin/env bash
# Updates a real earlier release that has data in it, and goes back. Runs inside the stand-in for the server. See run.sh.
set -euo pipefail
source ~/test/common.sh

# Without the demo, which the app brings up to date by itself, and without the stamps that change on every sign-in.
own_data() {
  database "SELECT \"Id\", \"Email\", \"PasswordHash\" FROM \"Accounts\" WHERE \"Email\" = '$email'"
  local id
  id=$(database "SELECT \"Id\" FROM \"Accounts\" WHERE \"Email\" = '$email'")
  # The columns that both releases know.
  database "SELECT (\"Service\", \"ExternalUserId\", \"ProtectedToken\", \"ProtectedRefreshToken\", \"ConnectedAt\", \"ExpiredAt\")::text
    FROM \"Connections\" WHERE \"AccountId\" = '$id' ORDER BY 1"
  database "SELECT e::text FROM \"EatenDays\" e WHERE \"AccountId\" = '$id' ORDER BY 1"
}

# What the person has entered by hand: a weight, and a race with a saved plan.
weight_and_race() {
  site "https://$HOST/api/weights?from=2025-05-09&to=2025-05-09"
  site "https://$HOST/api/races" | grep -o "{\"id\":\"$race\"[^}]*}"
  site "https://$HOST/api/races/plan?race=$race" | grep -o '"plan":{[^}]*},"isSaved":[a-z]*'
}

demo_days() {
  database "SELECT count(DISTINCT \"Date\") FROM \"EatenDays\" e JOIN \"Accounts\" a ON a.\"Id\" = e.\"AccountId\" WHERE a.\"IsDemo\""
}
change() { site -o /dev/null -w '%{http_code}' -X "$1" -H "X-XSRF-TOKEN: $(csrf)" "${@:3}" "https://$HOST/api/$2"; }

# The changes in the database that only the new version knows. Going back restores the backup when there are any.
new_migrations=$(comm -13 <(LC_ALL=C sort ~/test/earlier/migrations) <(LC_ALL=C sort ~/test/package/migrations))

headline "The earlier release, with an account, a connection and meals"
make_release ~/test/earlier earlier ''
make_release ~/test/package new ''
deploy earlier < /dev/null
expect "exit code" "$status" 0
deploy earlier create-account <<< "$email"$'\n'"$password"$'\n'"$password"
start_tunnel
start_fitatu
expect "signed in" "$(sign_in)" "204 after 0 redirects"
expect "connecting Fitatu" "$(connect_fitatu)" 204
expect_connection
expect_connection
before=$(own_data)
expect "there are meals to lose" "$before" Porridge
expect "saving a weight" "$(change PUT weights/2025-05-09 --json '{"kg":72.3}')" 204
race=$(site -X POST -H "X-XSRF-TOKEN: $(csrf)" "https://$HOST/api/races" \
  --json '{"name":"Maraton","date":"2099-04-12","distanceMeters":42195,"ascentMeters":80}' | sed 's/.*"id":"\([^"]*\)".*/\1/')
expect "saving its plan" \
  "$(change PUT "races/$race/plan" --json '{"seconds":14400,"carbohydrateDayBefore":410,"gels":4,"gelGrams":30}')" 204
entered=$(weight_and_race)
expect "there is a weight to lose" "$entered" '"kg":72.3'
expect "and a race" "$entered" Maraton
expect "and its plan" "$entered" '"gels":4,"gelGrams":30},"isSaved":true'
before_update=$before password_before_update=$password

headline "Update"
deploy new < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:new healthy"
expect "the data is the same" "$(own_data)" "$before"
expect "the weight and the race with its plan are the same" "$(weight_and_race)" "$entered"
expect "still signed in" "$(account)" "$email"
expect_connection
deploy new set-password <<< "$email"$'\n'"changed after update"$'\n'"changed after update"
expect "a new password" "$status" 0
password='changed after update'
expect "signing in with it" "$(sign_in)" "204 after 0 redirects"
before=$(own_data)

headline "What is new works on the old data"
expect "a day" "$(site "https://$HOST/api/days/2025-05-10")" '"eaten":{"kcal":500'
expect "the demo covers a year" "$([[ $(demo_days) -gt 365 ]] && echo yes)" yes
expect "saving a weight" "$(change PUT weights/2025-05-10 --json '{"kg":71.4}')" 204
expect "reading it" "$(site "https://$HOST/api/weights?from=2025-05-01&to=2025-05-31")" '"kg":71.4'
expect "previewing a file with weights" "$(change POST weights/import/preview -H 'Content-Type: text/csv' --data-binary '2025-05-11;71.2')" 200
expect "the watch against the weight, without a watch" "$(change GET checks/watch)" 409
expect "a year" "$(site "https://$HOST/api/year?year=2025")" '"eaten":500'
expect "adding a race" "$(change POST races --json '{"name":"Bieg","date":"2099-05-10","distanceMeters":10000,"ascentMeters":120}')" 200
expect "planning it from the new weight or without one" "$(change GET races/plan)" 200
expect "races from the calendar, without a connection to it" "$(site "https://$HOST/api/races/planned")" '"races":[]'
expect "fetching the whole history" "$(change POST history-import)" 202
expect "it runs" "$(site "https://$HOST/api/history-import")" '"status":"running"'
expect "stopping it" "$(change POST history-import/stop)" 204
expect "it stopped" "$(site "https://$HOST/api/history-import")" '"status":"stopped"'
before=$(own_data)

headline "Going back"
if [[ -n $new_migrations ]]; then
  echo "The new version changed the database: $new_migrations"
  deploy new rollback <<< "nie"
  expect "the warning names the weights" "$output" "wpisane wagi"
  expect "and the races" "$output" "biegi z planami"
  expect "without TAK nothing changes" "$(running_version)" "bodystack-app:new healthy"
  deploy new rollback <<< "TAK"
  before=$before_update
  password=$password_before_update
else
  deploy new rollback < /dev/null
fi
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:earlier healthy"
expect "the data is as it should be" "$(own_data)" "$before"
expect "signing in" "$(sign_in)" "204 after 0 redirects"
expect "the weight and the race with its plan are the same" "$(weight_and_race)" "$entered"
expect "the account" "$(account)" "$email"
expect_connection
before=$(own_data)

headline "And forward again"
deploy new < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:new healthy"
expect "the data is the same" "$(own_data)" "$before"
expect "the weight and the race with its plan are the same" "$(weight_and_race)" "$entered"
expect "still signed in" "$(account)" "$email"
expect_connection

headline "ALL PASSED"

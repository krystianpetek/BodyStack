#!/usr/bin/env bash
# Updates a real earlier release that has data in it, and goes back. Runs inside the stand-in for the server. See run.sh.
set -euo pipefail
source ~/test/common.sh

# Without the demo, which the app brings up to date by itself, and without the stamps that change on every sign-in.
own_data() {
  database "SELECT \"Id\", \"Email\", \"PasswordHash\" FROM \"Accounts\" WHERE \"Email\" = '$email'"
  local id
  id=$(database "SELECT \"Id\" FROM \"Accounts\" WHERE \"Email\" = '$email'")
  database "SELECT c::text FROM \"Connections\" c WHERE \"AccountId\" = '$id' ORDER BY 1"
  database "SELECT e::text FROM \"EatenDays\" e WHERE \"AccountId\" = '$id' ORDER BY 1"
}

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

headline "Update"
deploy new < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:new healthy"
expect "the data is the same" "$(own_data)" "$before"
expect "still signed in" "$(account)" "$email"
expect_connection
deploy new set-password <<< "$email"$'\n'"changed after update"$'\n'"changed after update"
expect "a new password" "$status" 0
password='changed after update'
expect "signing in with it" "$(sign_in)" "204 after 0 redirects"
before=$(own_data)

headline "Going back"
deploy new rollback < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:earlier healthy"
expect "the data is the same, with what the update added" "$(own_data)" "$before"
expect "still signed in" "$(account)" "$email"
expect_connection

headline "And forward again"
deploy new < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:new healthy"
expect "still signed in" "$(account)" "$email"
expect_connection

headline "ALL PASSED"

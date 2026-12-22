#!/usr/bin/env bash
# Shared by scenario.sh and after-restart.sh.

releases=~/bodystack-releases
source ~/test/package/release.conf
first=$VERSION
device=$1 # the address of another machine on the server's network
email=owner@example.com
password='a long test password'

headline() { printf '\n######## %s\n' "$*"; }
fail() { printf '\nTEST FAILED: %s\n' "$*"; exit 1; }
expect() { [[ $2 == *"$3"* ]] || fail "$1: expected '$3', got '$2'"; echo "ok: $1"; }
refuse() { [[ $2 != *"$3"* ]] || fail "$1: did not expect '$3'"; echo "ok: $1"; }

# deploy <version> [arguments], with its answers on standard input. Sets $output and $status.
deploy() {
  local version=$1
  shift
  status=0
  output=$("$releases/$version/deploy.sh" "$@" 2>&1) || status=$?
  sed 's/^/    /' <<< "$output"
}

site() { curl -s -b ~/test/cookies -c ~/test/cookies "$@"; }
csrf() { awk '$6 == "XSRF-TOKEN" { print $7 }' ~/test/cookies; }
sign_in() {
  rm -f ~/test/cookies
  site -o /dev/null "https://$HOST/api/account"
  site -o /dev/null -w '%{http_code} after %{num_redirects} redirects' -H "X-XSRF-TOKEN: $(csrf)" \
    --json "{\"email\":\"$email\",\"password\":\"$password\"}" -L "https://$HOST/api/account/sign-in"
}
connect_fitatu() {
  site -o /dev/null -w '%{http_code}' -X PUT -H "X-XSRF-TOKEN: $(csrf)" --json '{"username":"owner","password":"made-up"}' \
    "https://$HOST/api/connections/fitatu"
}
# Reads a day that was not read before, so the app has to decrypt the connection's token and use it.
next_day=10
read_day() { site "https://$HOST/api/days/2025-05-$next_day"; }
expect_connection() { expect "the Fitatu connection still works" "$(read_day)" Porridge; next_day=$((next_day + 1)); }
account() { site "https://$HOST/api/account"; }
database() { sudo docker exec bodystack-prod-db-1 psql -U postgres -d bodystack -tAc "$1"; }
running_version() { sudo docker inspect -f '{{.Config.Image}} {{.State.Health.Status}}' bodystack-prod-app-1; }

# Whether the app's container can open a connection to an address.
reach() {
  if sudo docker exec bodystack-prod-app-1 wget -q -T 10 -O /dev/null "$1" 2> /dev/null; then echo open; else echo blocked; fi
}

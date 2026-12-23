#!/usr/bin/env bash
# Shared by scenario.sh, after-restart.sh and upgrade.sh.

releases=~/bodystack-releases
source ~/test/package/release.conf
first=$VERSION
device=$1 # the address of another machine on the server's network
email=owner@example.com
password='a long test password'

# Every secret and the account's email, one on each line. Only grep reads it, because sudo would log an argument.
remember_secrets() { printf '%s\n' "$@" >> ~/test/secrets; }
system_logs() { sudo journalctl --sync; sudo journalctl --no-pager -o cat; sudo find /var/log -type f -not -name '*.journal' -exec cat {} +; }
expect_no_secrets_logged() {
  system_logs > ~/test/logs
  expect "sudo's log is readable here" "$(sudo grep -q 'COMMAND=/snap/bin/docker' /var/log/auth.log && echo yes)" yes
  expect "no secrets in the system log after $1" "$(grep -q -a -F -f ~/test/secrets ~/test/logs && echo found || echo none)" none
}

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
# The first answer comes before the meals, so it asks until they are there.
read_day() {
  local day
  for _ in {1..30}; do
    day=$(site "https://$HOST/api/days/2025-05-$next_day")
    if [[ $day != *'"checking":["'* ]]; then break; fi
    sleep 0.5
  done
  echo "$day"
}
expect_connection() { expect "the Fitatu connection still works" "$(read_day)" Porridge; next_day=$((next_day + 1)); }
account() { site "https://$HOST/api/account"; }
database() { sudo docker exec bodystack-prod-db-1 psql -U postgres -d bodystack -tAc "$1"; }
running_version() { sudo docker inspect -f '{{.Config.Image}} {{.State.Health.Status}}' bodystack-prod-app-1; }

# Whether the app's container can open a connection to an address.
reach() {
  if sudo docker exec bodystack-prod-app-1 wget -q -T 10 -O /dev/null "$1" 2> /dev/null; then echo open; else echo blocked; fi
}

# make_release <package> <version> <instructions for its Dockerfile> [migration it adds]: a copy with another image.
make_release() {
  local package=$1 version=$2 target=$releases/$2 base
  base=$(sed -n 's/^VERSION=//p' "$package/release.conf")
  sudo docker load -q -i "$package/image.tar.gz" > /dev/null
  # The app reaches the made-up Fitatu, which runs next to Docker, through the gateway of its network.
  printf 'FROM bodystack-app:%s\nENV Fitatu__BaseUrl=http://172.30.13.1:9000\n%s\n' "$base" "$3" |
    sudo docker build -q -t "bodystack-app:$version" - > /dev/null 2>&1
  cp -R "$package" "$target"
  sudo docker save "bodystack-app:$version" | gzip -1 > "$target/image.tar.gz"
  sudo docker image rm "bodystack-app:$version" > /dev/null
  sed -i "s/bodystack-app:.*/bodystack-app:$version/" "$target/compose.yml"
  sed -i "s/^VERSION=.*/VERSION=$version/" "$target/release.conf"
  if [[ -n ${4-} ]]; then echo "$4" >> "$target/migrations"; fi
  (cd "$target" && sha256sum image.tar.gz compose.yml deploy.sh firewall.sh INSTRUKCJA.md release.conf migrations > SHA256SUMS)
}

start_tunnel() {
  openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj "/CN=$HOST" -addext "subjectAltName=DNS:$HOST" \
    -keyout ~/test/key.pem -out ~/test/cert.pem 2> /dev/null
  sudo cp ~/test/cert.pem /usr/local/share/ca-certificates/test.crt
  sudo update-ca-certificates > /dev/null 2>&1
  sudo nginx -c ~/test/tunnel.conf
}

start_fitatu() {
  python3 ~/test/fitatu.py &
  until curl -s -o /dev/null http://127.0.0.1:9000; do sleep 0.5; done
}

#!/usr/bin/env bash
# Runs inside the stand-in for the server. See run.sh.
set -euo pipefail

source ~/test/common.sh

# make_release <version> <instructions for its Dockerfile> [migration it adds]: a copy of the package with another image.
make_release() {
  local version=$1 target=$releases/$1
  sudo docker load -q -i ~/test/package/image.tar.gz > /dev/null
  # The app reaches the made-up Fitatu, which runs next to Docker, through the gateway of its network.
  printf 'FROM bodystack-app:%s\nENV Fitatu__BaseUrl=http://172.30.13.1:9000\n%s\n' "$first" "$2" | sudo docker build -q -t "bodystack-app:$version" - > /dev/null 2>&1
  cp -R ~/test/package "$target"
  sudo docker save "bodystack-app:$version" | gzip -1 > "$target/image.tar.gz"
  sudo docker image rm "bodystack-app:$version" > /dev/null
  sed -i "s/bodystack-app:.*/bodystack-app:$version/" "$target/compose.yml"
  sed -i "s/^VERSION=.*/VERSION=$version/" "$target/release.conf"
  if [[ -n ${3-} ]]; then echo "$3" >> "$target/migrations"; fi
  (cd "$target" && sha256sum image.tar.gz compose.yml deploy.sh firewall.sh INSTRUKCJA.md release.conf migrations > SHA256SUMS)
}

# An app that changes the database before it starts, like a real migration.
migrating() {
  cat << DOCKERFILE
USER root
RUN apk add --no-cache postgresql16-client
RUN printf '%s\n' '#!/bin/sh' \
  'export PGHOST=db PGUSER=bodystack PGDATABASE=bodystack PGPASSWORD="\${ConnectionStrings__Default##*Password=}"' \
  'psql -v ON_ERROR_STOP=1 -c "CREATE TABLE added_by_test (); INSERT INTO \"__EFMigrationsHistory\" VALUES ('"'"'$1'"'"', '"'"'10'"'"')"' \
  '$2' > /start.sh && chmod +x /start.sh
USER 1654
ENTRYPOINT ["/start.sh"]
DOCKERFILE
}

headline "Preparing: another service, and releases that behave in different ways"
sudo docker network create neighbour > /dev/null
sudo docker volume create neighbour > /dev/null
cp -R ~/test/package "$releases/$first"
make_release same-schema ''
sudo docker run -d --name neighbour --network neighbour -v neighbour:/data --entrypoint sleep "bodystack-app:$first" infinity > /dev/null
make_release broken 'ENTRYPOINT ["false"]'
make_release migrated "$(migrating 29990101000000_Test 'exec dotnet BodyStack.Server.dll')" 29990101000000_Test
make_release migrated-broken "$(migrating 29990101000000_Test 'exit 1')" 29990101000000_Test
neighbour() { sudo docker inspect -f '{{.Id}} {{.State.Status}} {{.State.StartedAt}}' neighbour; }
neighbour_before=$(neighbour)

headline "A damaged package is refused"
cp -R "$releases/$first" "$releases/damaged"
echo x >> "$releases/damaged/compose.yml"
deploy damaged < /dev/null
expect "exit code" "$status" 1
expect "reason" "$output" "Paczka jest niekompletna"

headline "First install, before the tunnel exists"
deploy "$first" <<< 'made-up $ecret with '"'"'quotes" and \'
expect "exit code" "$status" 0
expect "public address" "$output" "jeszcze nie działa"
expect "running" "$(running_version)" "bodystack-app:$first healthy"
expect "secrets are private" "$(stat -c '%a %U' ~/bodystack/secrets)" "600 owner"
expect "Fitatu secret arrives unchanged" "$(sudo docker exec bodystack-prod-app-1 printenv Fitatu__ApiSecret)" 'made-up $ecret with '"'"'quotes" and \'
refuse "secrets are not shown" "$output" 'made-up'
expect "only the loopback address is published" "$(sudo docker ps --format '{{.Ports}}' | grep 8013)" "127.0.0.1:8013->8080/tcp"
expect "the database is not published" "$(sudo docker port bodystack-prod-db-1 | wc -l)" 0
expect "the app's database user has no special rights" \
  "$(database "SELECT rolsuper OR rolcreatedb OR rolcreaterole FROM pg_roles WHERE rolname = 'bodystack'")" f
expect "the app's database user owns only its own database" \
  "$(database "SELECT string_agg(datname, ',') FROM pg_database WHERE has_database_privilege('bodystack', datname, 'CONNECT')")" bodystack
expect "the tables belong to the app's database user" \
  "$(database "SELECT string_agg(DISTINCT tableowner, ',') FROM pg_tables WHERE schemaname = 'public'")" bodystack
expect "the database has no way out" \
  "$(sudo docker exec bodystack-prod-db-1 sh -c 'nc -w 3 1.1.1.1 443 < /dev/null 2>&1 && echo open || echo blocked')" blocked
expect "not root" "$(sudo docker exec bodystack-prod-app-1 id -u)" 1654

headline "Second run"
deploy "$first" < /dev/null
expect "exit code" "$status" 0
expect "nothing to do" "$output" "jest już zainstalowana"
expect "no backup needed" "$(find ~/bodystack/backups -type f | wc -l)" 0

headline "Creating an account"
deploy "$first" create-account <<< "$email"$'\n'"$password"$'\n'"$password"
expect "exit code" "$status" 0
refuse "no confusing errors" "$output" "rror"
deploy "$first" create-account <<< "$email"$'\n'"$password"$'\n'"$password"
expect "the same email again" "$status" 1
deploy "$first" create-account <<< "x@example.com"$'\n'"short"$'\n'"short"
expect "a short password" "$output" "za krótkie"

headline "The tunnel starts working"
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj "/CN=$HOST" -addext "subjectAltName=DNS:$HOST" \
  -keyout ~/test/key.pem -out ~/test/cert.pem 2> /dev/null
sudo cp ~/test/cert.pem /usr/local/share/ca-certificates/test.crt
sudo update-ca-certificates > /dev/null 2>&1
sudo nginx -c ~/test/tunnel.conf
deploy "$first" status
expect "public address" "$output" "https://$HOST działa"
expect "sign-in through the tunnel" "$(sign_in)" "204 after 0 redirects"
expect "signed in" "$(account)" "$email"
expect "every cookie is Secure" "$(cut -f 4 ~/test/cookies | sort | uniq -c | grep -v '^ *[0-9]* $')" "$(grep -c "$HOST" ~/test/cookies) TRUE"
attempt() { curl -s -o /dev/null -w '%{http_code}' --json '{}' "$@" "https://$HOST/api/account/sign-in"; }
for i in $(seq 12); do answer=$(attempt -H "X-Forwarded-For: 198.51.100.$i"); done
expect "made-up addresses do not dodge the sign-in limit" "$answer" 429
other_address=$(hostname -i)
answer=$(attempt --resolve "$HOST:443:$other_address" --interface "$other_address")
refuse "a visitor from another address is not limited" "$answer" 429

headline "The demo"
demo() { curl -s -b ~/test/demo -c ~/test/demo "$@"; }
demo_csrf() { awk '$6 == "XSRF-TOKEN" { print $7 }' ~/test/demo; }
demo_post() { demo -H "X-XSRF-TOKEN: $(demo_csrf)" -X POST "$@"; }
demo -o /dev/null "https://$HOST/api/account"
expect "opens" "$(demo_post -o /dev/null -w '%{http_code}' "https://$HOST/api/demo")" 204
expect "is the demo" "$(demo "https://$HOST/api/account")" '"isDemo":true'
month=$(date -d "$(date +%Y-%m-15) -1 month" +%Y-%m)
expect "has complete days" "$(demo "https://$HOST/api/months/$month")" '"state":"complete"'
hub="https://$HOST/hubs/months"
hub="$hub?id=$(demo_post "$hub/negotiate?negotiateVersion=1" | jq -r .connectionToken)"
timeout 40 curl -sN -b ~/test/demo -H 'Accept: text/event-stream' "$hub" > ~/test/progress &
sleep 1
demo_post -o /dev/null --data-binary $'{"protocol":"json","version":1}\x1e' "$hub"
expect "recalculates" "$(demo_post -o /dev/null -w '%{http_code}' "https://$HOST/api/months/$month/recalculate")" 202
days=$(date -d "$month-01 +1 month -1 day" +%-d)
for _ in $(seq 30); do grep -q "\"done\":$days,\"total\":$days" ~/test/progress && break; sleep 1; done
expect "live progress arrives through the tunnel" "$(cat ~/test/progress)" "\"done\":$days,\"total\":$days"
expect "nothing else can be changed" \
  "$(demo -o /dev/null -w '%{http_code}' -X DELETE -H "X-XSRF-TOKEN: $(demo_csrf)" "https://$HOST/api/connections/fitatu")" 403

headline "Update without a change in the database"
deploy same-schema < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:same-schema healthy"
expect "still signed in" "$(account)" "$email"
expect "backup made" "$(ls ~/bodystack/backups)" "przed-same-schema.dump"

headline "Restart"
python3 ~/test/fitatu.py &
until curl -s -o /dev/null http://127.0.0.1:9000; do sleep 0.5; done
expect "connecting Fitatu" "$(connect_fitatu)" 204
expect_connection
sudo docker restart bodystack-prod-db-1 bodystack-prod-app-1 > /dev/null
until [[ $(running_version) == *" healthy" ]]; do sleep 1; done
expect "still signed in" "$(account)" "$email"
expect_connection

headline "Failing update"
deploy broken < /dev/null
expect "exit code" "$status" 1
expect "says so" "$output" "Działa z powrotem wersja same-schema"
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"
expect "still signed in" "$(account)" "$email"

headline "Failing update that has already changed the database"
deploy migrated-broken < /dev/null
expect "exit code" "$status" 1
expect "database restored" "$output" "Przywracam bazę danych"
expect "says so" "$output" "Działa z powrotem wersja same-schema"
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"
expect "the change in the database is gone" "$(database "SELECT to_regclass('added_by_test') IS NULL")" t
expect "still signed in" "$(account)" "$email"
expect_connection

headline "Update that breaks only the public address"
( until [[ $(running_version 2> /dev/null) == *migrated* ]]; do sleep 0.1; done; sudo nginx -c ~/test/tunnel.conf -s stop ) &
deploy migrated < /dev/null
expect "exit code" "$status" 1
expect "reason" "$output" "działał przed zmianą wersji"
expect "says so" "$output" "Działa z powrotem wersja same-schema"
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"
sudo nginx -c ~/test/tunnel.conf

headline "An update that is killed halfway is repaired by the next run"
"$releases/migrated/deploy.sh" < /dev/null > /dev/null 2>&1 &
pid=$!
until [[ $(running_version 2> /dev/null) == *migrated* ]]; do sleep 0.2; done
kill -9 "$pid"; wait "$pid" 2> /dev/null || true
# Docker finishes the command it was given, and holds the lock until then.
flock ~/bodystack/lock true
deploy same-schema status
expect "noticed" "$output" "została przerwana"
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"

headline "Update that changes the database, then going back"
deploy migrated < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:migrated healthy"
expect "the database is changed" "$(database "SELECT to_regclass('added_by_test') IS NOT NULL")" t
deploy same-schema < /dev/null
expect "an older package is refused" "$output" "Baza danych jest nowsza"
expect "nothing changed" "$(running_version)" "bodystack-app:migrated healthy"
deploy migrated rollback <<< "nie"
expect "without TAK nothing changes" "$(running_version)" "bodystack-app:migrated healthy"
deploy migrated rollback <<< "TAK"
expect "exit code" "$status" 0
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"
expect "the change in the database is gone" "$(database "SELECT to_regclass('added_by_test') IS NULL")" t
expect "still signed in" "$(account)" "$email"
expect_connection
deploy migrated rollback < /dev/null
expect "a second rollback changes nothing" "$output" "Nic nie zmieniam"

headline "Rollback without a change in the database keeps newer data"
deploy "$first" < /dev/null
expect "running" "$(running_version)" "bodystack-app:$first healthy"
deploy "$first" create-account <<< "later@example.com"$'\n'"$password"$'\n'"$password"
deploy "$first" rollback < /dev/null
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"
expect "the later account is still there" "$(database 'SELECT "Email" FROM "Accounts"')" later@example.com

headline "Other services were left alone"
expect "container" "$(neighbour)" "$neighbour_before"
expect "volume" "$(sudo docker volume ls -q)" neighbour
expect "network" "$(sudo docker network ls --format '{{.Name}}')" neighbour


headline "Firewall"
firewall() { output=$("$releases/$first/firewall.sh" "$@" 2>&1) || return 1; }
other_rules() { sudo nft list ruleset 2> /dev/null | sed '/^table inet bodystack /,/^}/d' | sed 's/packets [0-9]* bytes [0-9]*//'; }
expect "without it the app reaches the server" \
  "$(sudo docker exec bodystack-prod-app-1 sh -c 'nc -w 3 172.30.13.1 9000 < /dev/null && echo open || echo blocked')" open
expect "without it the app reaches the home network" "$(reach "http://$device")" open
rules_before=$(other_rules)
firewall < /dev/null
expect "shows what it would change" "$output" "table inet bodystack"
firewall on <<< nie
expect "without TAK nothing changes" "$(sudo nft list tables | grep -c 'inet bodystack' || true)" 0
firewall on <<< TAK
expect "on" "$output" "Zapora działa"
firewall on <<< TAK
expect "on again" "$output" "Zapora działa"
expect "one set of rules" "$(sudo nft list table inet bodystack | grep -c daddr)" 1
expect "the home network is blocked" "$(reach "http://$device")" blocked
expect "the server is blocked" "$(sudo docker exec bodystack-prod-app-1 sh -c 'nc -w 3 172.30.13.1 9000 < /dev/null && echo open || echo blocked')" blocked
expect "the server is blocked from the database's network too" \
  "$(sudo docker exec bodystack-prod-db-1 sh -c 'nc -w 3 172.30.13.17 9000 < /dev/null && echo open || echo blocked')" blocked
expect "the internet works" "$(reach https://www.cloudflare.com/cdn-cgi/trace)" open
expect "the tunnel works" "$(account)" "$email"
expect "other services reach the home network" \
  "$(sudo docker exec neighbour wget -q -T 5 -O /dev/null "http://$device" && echo open)" open
expect "rules of other services are the same" "$(other_rules)" "$rules_before"
kill %?fitatu

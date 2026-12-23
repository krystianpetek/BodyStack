#!/usr/bin/env bash
# Runs inside the stand-in for the server. See run.sh.
set -euo pipefail

source ~/test/common.sh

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
make_release ~/test/package same-schema ''
sudo docker run -d --name neighbour --network neighbour -v neighbour:/data --entrypoint sleep "bodystack-app:$first" infinity > /dev/null
make_release ~/test/package broken 'ENTRYPOINT ["false"]'
make_release ~/test/package migrated "$(migrating 29990101000000_Test 'exec dotnet BodyStack.Server.dll')" 29990101000000_Test
make_release ~/test/package migrated-broken "$(migrating 29990101000000_Test 'exit 1')" 29990101000000_Test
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
commit=$(sudo docker inspect -f '{{index .Config.Labels "org.opencontainers.image.revision"}}' bodystack-prod-app-1)
expect "the image names the commit it was built from" "$(grep -cE '^[0-9a-f]{40}$' <<< "$commit")" 1
expect "but the pages name neither the commit nor the repository" "$(sudo docker exec bodystack-prod-app-1 \
  grep -rlF -e "$commit" -e github.com/krystianpetek /app/wwwroot || echo none)" none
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

( source ~/bodystack/secrets; remember_secrets "$POSTGRES_PASSWORD" "$APP_DB_PASSWORD" 'made-up $ecret' "$email" "$password" )
expect "three secrets, two for the account" "$(wc -l < ~/test/secrets)" 5
expect_no_secrets_logged "the first install"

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

expect_no_secrets_logged "create-account"

headline "The tunnel starts working"
start_tunnel
deploy "$first" status
expect "public address" "$output" "https://$HOST działa"
expect "sign-in through the tunnel" "$(sign_in)" "204 after 0 redirects"
expect "signed in" "$(account)" "$email"
expect "every cookie is Secure" "$(cut -f 4 ~/test/cookies | sort | uniq -c | grep -v '^ *[0-9]* $')" "$(grep -c "$HOST" ~/test/cookies) TRUE"

headline "Limits count by the visitor's real address"
# Every 127.0.0.x is a visitor with an address of their own. The first one also makes up addresses.
answers() { sort | uniq -c | xargs; }
attempt() { curl -s -o /dev/null -w '%{http_code}\n' --json '{}' "$@" "https://$HOST/api/account/sign-in"; }
for i in $(seq 12); do answer=$(attempt --interface 127.0.0.11 -H "X-Forwarded-For: 198.51.100.$i"); done
expect "made-up addresses do not dodge the sign-in limit" "$answer" 429
answer=$(attempt --interface 127.0.0.11 -H 'X-Forwarded-For: 198.51.100.99, 172.30.13.1' -H 'X-Real-IP: 198.51.100.99' -H 'Forwarded: for=198.51.100.99')
expect "nor do other ways to make them up" "$answer" 429
refuse "another visitor can sign in" "$(attempt --interface 127.0.0.12)" 429
many() { curl -s -Z --parallel-max 50 -o /dev/null -w '%{http_code}\n' "$@"; }
many --interface 127.0.0.13 -H 'X-Forwarded-For: 198.51.100.1' "https://$HOST/api/health?[1-1500]" > ~/test/many
expect "too many requests are refused" "$(answers < ~/test/many)" " 429"
expect "a made-up address does not help" \
  "$(curl -s -Z --parallel-max 50 --interface 127.0.0.13 -H 'X-Forwarded-For: 203.0.113.7' -o /dev/null -w '%{http_code}\n' "https://$HOST/api/health?[1-300]" | answers)" " 429"
expect "another visitor is not affected" "$(many --interface 127.0.0.14 "https://$HOST/api/health?[1-300]" | answers)" "300 200"
refuse "not even a little" "$(many --interface 127.0.0.15 "https://$HOST/api/health?[1-300]" | answers)" 429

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
timeout 40 curl -sN -b ~/test/demo -H "Origin: https://$HOST" -H 'Accept: text/event-stream' "$hub" > ~/test/progress &
sleep 1
demo_post -o /dev/null -H "Origin: https://$HOST" --data-binary $'{"protocol":"json","version":1}\x1e' "$hub"
expect "recalculates" "$(demo_post -o /dev/null -w '%{http_code}' "https://$HOST/api/months/$month/recalculate")" 202
days=$(date -d "$month-01 +1 month -1 day" +%-d)
for _ in $(seq 30); do grep -q "\"done\":$days,\"total\":$days" ~/test/progress && break; sleep 1; done
expect "live progress arrives through the tunnel" "$(cat ~/test/progress)" "\"done\":$days,\"total\":$days"
# A WebSocket stays open, so curl gives up after a moment, and that is fine.
websocket() {
  demo --http1.1 -m 3 -o /dev/null -w '%{http_code}' -H 'Connection: Upgrade' -H 'Upgrade: websocket' -H 'Sec-WebSocket-Version: 13' \
    -H 'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==' -H "Origin: $1" "https://$HOST/hubs/months" || true
}
expect "a WebSocket opens for the app's own page" "$(websocket "https://$HOST")" 101
expect "but not for another site" "$(websocket https://example.com)" 403
expect "nor for the same address without HTTPS" "$(websocket "http://$HOST")" 403
expect "nothing else can be changed" \
  "$(demo -o /dev/null -w '%{http_code}' -X DELETE -H "X-XSRF-TOKEN: $(demo_csrf)" "https://$HOST/api/connections/fitatu")" 403

headline "The demo's limits count by address too"
# recalculate_as <address> <visitor>: every visitor has cookies of their own.
recalculate_as() {
  local jar=~/test/demo-$1-$2 token
  curl -s -o /dev/null --interface "$1" -c "$jar" "https://$HOST/api/account"
  token=$(awk '$6 == "XSRF-TOKEN" { print $7 }' "$jar")
  curl -s -o /dev/null --interface "$1" -b "$jar" -c "$jar" -H "X-XSRF-TOKEN: $token" -X POST "https://$HOST/api/demo"
  token=$(awk '$6 == "XSRF-TOKEN" { print $7 }' "$jar")
  printf '%s %s\n' "$jar" "$token"
}
start_as() { # <address> <jar> <token>
  curl -s -o /dev/null -w '%{http_code}\n' --interface "$1" -H "X-Forwarded-For: 198.51.100.$RANDOM" -b "$2" -H "X-XSRF-TOKEN: $3" \
    -X POST "https://$HOST/api/months/$month/recalculate"
}
visitors=()
for i in 1 2 3 4; do visitors+=("$(recalculate_as 127.0.0.21 "$i")"); done
other=$(recalculate_as 127.0.0.22 1)
started=$(for visitor in "${visitors[@]}"; do start_as 127.0.0.21 $visitor; done | answers)
expect "one address runs three at once, whatever address it makes up" "$started" "3 202 1 429"
expect "another address can still start one" "$(start_as 127.0.0.22 $other)" 202

headline "Security headers"
headers() { demo -o /dev/null -D - "https://$HOST$1" | tr -d '\r'; }
for path in / /api/account "/api/months/$month/export.csv" /api/no-such-thing; do
  answer=$(headers "$path")
  expect "$path: CSP" "$answer" "Content-Security-Policy: default-src 'self'"
  expect "$path: nosniff" "$answer" "X-Content-Type-Options: nosniff"
  expect "$path: referrer" "$answer" "Referrer-Policy: same-origin"
  expect "$path: HSTS for this host only" "$(grep -i strict-transport <<< "$answer")." "max-age=31536000."
done
range="from=$month-01&to=$month-07"
for path in "/api/days/$month-03/export.csv" "/api/months/$month/export.csv" "/api/tracking/export?$range" \
  "/api/tracking/export?$range&format=csv" "/api/tracking/export-weekly?$range" "/api/tracking/export-weekly?$range&format=csv"; do
  answer=$(headers "$path")
  expect "$path works" "$answer" " 200"
  expect "$path is never stored" "$answer" "Cache-Control: no-store"
  answer=$(curl -s -o /dev/null -D - "https://$HOST$path" | tr -d '\r')
  expect "$path needs a sign-in" "$answer" " 401"
  expect "and that answer is never stored" "$answer" "Cache-Control: no-store"
done

headline "Update without a change in the database"
deploy same-schema < /dev/null
expect "exit code" "$status" 0
expect "running" "$(running_version)" "bodystack-app:same-schema healthy"
expect "still signed in" "$(account)" "$email"
expect "backup made" "$(ls ~/bodystack/backups)" "przed-same-schema.dump"

expect_no_secrets_logged "an update"

headline "A new password"
cp ~/test/cookies ~/test/old-session
old_password=$password
password='another long test password'
remember_secrets "$password"
deploy "$first" set-password <<< "nobody@example.com"$'\n'"$password"$'\n'"$password"
expect "an unknown account" "$status" 1
deploy "$first" set-password <<< "$email"$'\n'"$password"$'\n'"different password"
expect "a typing mistake" "$output" "Hasła są różne"
deploy "$first" set-password <<< "$email"$'\n'"$password"$'\n'"$password"
expect "exit code" "$status" 0
expect "says so" "$output" "ma nowe hasło"
refuse "the password is not shown" "$output" "$password"
expect "the new password works" "$(sign_in)" "204 after 0 redirects"
cp ~/test/cookies ~/test/new-session
expect "the old one does not" "$(password=$old_password sign_in)" "401 after"
cp ~/test/new-session ~/test/cookies
expect_no_secrets_logged "set-password"

headline "Restart"
start_fitatu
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

expect_no_secrets_logged "failed updates"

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

expect_no_secrets_logged "a rollback with a restored database"

headline "Rollback without a change in the database keeps newer data"
deploy "$first" < /dev/null
expect "running" "$(running_version)" "bodystack-app:$first healthy"
deploy "$first" create-account <<< "later@example.com"$'\n'"$password"$'\n'"$password"
deploy "$first" rollback < /dev/null
expect "went back" "$(running_version)" "bodystack-app:same-schema healthy"
expect "the later account is still there" "$(database 'SELECT "Email" FROM "Accounts"')" later@example.com

expect_no_secrets_logged "a rollback"

headline "The session from before the new password has ended"
old_session() { curl -s -o /dev/null -w '%{http_code}' -b ~/test/old-session "https://$HOST/api/connections"; }
for _ in $(seq 30); do [[ $(old_session) == 401 ]] && break; sleep 5; done
expect "signed out" "$(old_session)" 401
expect "the new session is still signed in" "$(account)" "$email"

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
# Usually nobody has started nftables on Ubuntu, so the first start is a case of its own.
rules_loaded() { sudo nft list table inet bodystack 2>&1 | grep -c daddr || true; }
expect "nftables has not run yet" "$(systemctl is-active nftables || true)" inactive
for actions in start restart reload "stop start"; do
  for action in $actions; do sudo systemctl "$action" nftables; done
  for _ in $(seq 20); do [[ $(rules_loaded) == 1 ]] && break; sleep 0.5; done
  expect "the rules come back after nftables: $actions" "$(rules_loaded)" 1
  expect "and the service says so" "$(systemctl is-active bodystack-firewall.service)" active
done
# nftables also cleared Docker's rules, and Docker puts them back when it restarts.
sudo systemctl restart docker
until [[ $(running_version 2> /dev/null) == *" healthy" ]]; do sleep 1; done
expect "the tunnel works again" "$(account)" "$email"
expect "the internet works again" "$(reach https://www.cloudflare.com/cdn-cgi/trace)" open
expect "the home network is still blocked" "$(reach "http://$device")" blocked
kill %?fitatu

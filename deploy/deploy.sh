#!/usr/bin/env bash
# Installs and updates BodyStack on the server. The owner's guide is in INSTRUKCJA.md.
#
# Docker comes from a snap there, which cannot read every file, not even with sudo. So Docker never gets a path:
# images, backups and the Compose file go through a pipe.
#
# sudo writes its arguments, and every variable it is told to pass on, to the system log. So secrets and the account's
# email go through a pipe as well.
set -euo pipefail
umask 077

# Always "return 0", never a bare "return": inside the EXIT trap, bash would return the status from before the trap.

DOCKER=(sudo /snap/bin/docker)
PROJECT=bodystack-prod
LOCAL_URL=http://127.0.0.1:8013
START_SECONDS=180
KEPT_BACKUPS=10

PACKAGE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
HOME_DIR=$HOME/bodystack
SECRETS=$HOME_DIR/secrets
STATE=$HOME_DIR/state
VERSIONS=$HOME_DIR/versions
BACKUPS=$HOME_DIR/backups

say() { printf '%s\n' "$*" >&2; }
step() { printf '\n==> %s\n' "$*" >&2; }
die() { printf '\nBŁĄD: %s\n' "$*" >&2; exit 1; }

# --- State -----------------------------------------------------------------------------------------------------------

CURRENT=            # the version that runs
PREVIOUS=           # the version "rollback" returns to
PREVIOUS_BACKUP=    # the database as it was just before PREVIOUS was replaced
SWITCHING_TO=       # set while versions are being switched; if it is still set at the start, the last run was cut off
SWITCH_BACKUP=      # the database as it was before the switch
SWITCH_RESTORED=    # "yes" once the switch has replaced the database with an older backup

# Written in one move, so a power cut leaves either the old state or the new one.
save_state() {
  local name
  for name in CURRENT PREVIOUS PREVIOUS_BACKUP SWITCHING_TO SWITCH_BACKUP SWITCH_RESTORED; do
    printf '%s=%q\n' "$name" "${!name}"
  done > "$STATE.new"
  mv "$STATE.new" "$STATE"
}

# --- Docker ----------------------------------------------------------------------------------------------------------

# The first three lines of the input are the secrets, and Docker reads the rest.
# shellcheck disable=SC2016
WITH_SECRETS='
  IFS= read -r POSTGRES_PASSWORD
  IFS= read -r APP_DB_PASSWORD
  IFS= read -r FITATU_API_SECRET
  export POSTGRES_PASSWORD APP_DB_PASSWORD FITATU_API_SECRET
  exec /snap/bin/docker "$@"'

compose() {
  local version=$1
  shift
  sudo bash -c "$WITH_SECRETS" bash compose --project-name "$PROJECT" --project-directory / -f - "$@" < <(
    printf '%s\n' "$POSTGRES_PASSWORD" "$APP_DB_PASSWORD" "$FITATU_API_SECRET"
    cat "$VERSIONS/$version/compose.yml"
  )
}

container() {
  local id
  id=$("${DOCKER[@]}" ps -aq --filter "label=com.docker.compose.project=$PROJECT" --filter "label=com.docker.compose.service=$1" \
    --filter "label=com.docker.compose.oneoff=False")
  [[ -n $id ]] && printf '%s' "$id"
}

in_database() {
  local id
  id=$(container db) || return 1
  "${DOCKER[@]}" exec -i "$id" "$@"
}

sql() { in_database psql -U postgres -X -q -t -A -v ON_ERROR_STOP=1 "$@" < /dev/null; }

start_database() {
  compose "$1" up -d --wait --wait-timeout "$START_SECONDS" db || return 1
  create_app_user
}

start_version() {
  start_database "$1" && compose "$1" up -d --wait --wait-timeout "$START_SECONDS" && return 0
  say "Wersja $1 nie uruchomiła się poprawnie. Ostatnie wpisy z jej dziennika:"
  local id
  if id=$(container app); then
    "${DOCKER[@]}" logs --tail 40 "$id" >&2 || true
  fi
  return 1
}

# --- Checks ----------------------------------------------------------------------------------------------------------

status_of() {
  curl -s -m 10 -o /dev/null -w '%{http_code}' -H "Host: $HOST" -H 'X-Forwarded-Proto: https' "$LOCAL_URL$1" || true
}

# Asks the way the tunnel does. /api/account answers 401 only when the app trusts the tunnel's headers.
check_local() {
  for _ in 1 2 3 4 5; do
    if [[ $(status_of /api/health) == 200 && $(status_of /) == 200 && $(status_of /api/account) == 401 ]]; then
      say "Aplikacja odpowiada poprawnie na serwerze."
      return 0
    fi
    sleep 3
  done
  say "Aplikacja nie odpowiada poprawnie pod adresem $LOCAL_URL:"
  say "  /api/health: $(status_of /api/health) (powinno być 200), /: $(status_of /) (200), /api/account: $(status_of /api/account) (401)"
  return 1
}

works_publicly() { [[ $(curl -s -m 10 "https://$HOST/api/health" || true) == '{"status":"ok"}' ]]; }

check_public() {
  for _ in 1 2 3 4 5 6; do
    if works_publicly; then
      say "Adres https://$HOST działa."
      return 0
    fi
    sleep 5
  done
  return 1
}

# --- Database --------------------------------------------------------------------------------------------------------

# The app signs in as a user that owns its own database and nothing else. Changes nothing when that is already so.
create_app_user() {
  in_database psql -U postgres -X -q -v ON_ERROR_STOP=1 > /dev/null <<SQL
-- A statement that fails must not end up in the log, because one of them has the password.
SET log_min_error_statement = panic;
SELECT 'CREATE ROLE bodystack' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'bodystack') \gexec
ALTER ROLE bodystack LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD '$APP_DB_PASSWORD';
SELECT 'CREATE DATABASE bodystack OWNER bodystack' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'bodystack') \gexec
REVOKE CONNECT ON DATABASE postgres, template1 FROM PUBLIC;
SQL
}

make_backup() {
  local file
  file=$BACKUPS/$(date +%Y-%m-%d_%H%M%S)-$1.dump
  in_database pg_dump -U postgres -Fc bodystack < /dev/null | cat > "$file.part" || return 1
  # A backup that cannot be read is worse than none.
  in_database pg_restore --list < <(cat "$file.part") > /dev/null || return 1
  mv "$file.part" "$file"
  printf '%s' "$file"
}

# Prints the changes in the database that the given version does not know.
unknown_migrations() {
  local table applied
  table=$(sql -d bodystack -c "SELECT to_regclass('\"__EFMigrationsHistory\"') IS NOT NULL") || return 1
  [[ $table == t ]] || return 0
  applied=$(sql -d bodystack -c 'SELECT "MigrationId" FROM "__EFMigrationsHistory"') || return 1
  comm -23 <(LC_ALL=C sort <<< "$applied") <(LC_ALL=C sort "$VERSIONS/$1/migrations") | sed '/^$/d'
}

# Restores next to the working database and swaps them at the end, so a failed restore changes nothing.
restore_database() {
  say "Przywracam bazę danych z kopii $1"
  sql -d postgres -c 'SET client_min_messages = warning' -c 'DROP DATABASE IF EXISTS bodystack_restored' -c 'CREATE DATABASE bodystack_restored OWNER bodystack' || return 1
  in_database pg_restore -U postgres --exit-on-error -d bodystack_restored < <(cat "$1") || return 1
  sql -d postgres -c 'SET client_min_messages = warning' -c 'DROP DATABASE IF EXISTS bodystack_replaced' || return 1
  sql -d postgres --single-transaction \
    -c 'ALTER DATABASE bodystack RENAME TO bodystack_replaced' \
    -c 'ALTER DATABASE bodystack_restored RENAME TO bodystack' || return 1
  sql -d postgres -c 'DROP DATABASE bodystack_replaced' || true
}

# --- Switching versions ----------------------------------------------------------------------------------------------

# switch_to <version> [backup to restore first]. Leaving the script before finish_switch goes back to CURRENT.
switch_to() {
  local target=$1 restore=${2-} was_public=no
  if works_publicly; then was_public=yes; fi

  step "Zatrzymuję aplikację i robię kopię bazy danych"
  SWITCHING_TO=$target SWITCH_BACKUP='' SWITCH_RESTORED=''
  save_state
  compose "$CURRENT" stop app
  SWITCH_BACKUP=$(make_backup "przed-$target") || die "Nie udało się zrobić kopii bazy danych."
  save_state
  say "Kopia: $SWITCH_BACKUP"

  if [[ -n $restore ]]; then
    SWITCH_RESTORED=yes
    save_state
    restore_database "$restore" || die "Nie udało się przywrócić bazy danych."
  fi

  step "Uruchamiam wersję $target"
  start_version "$target" || die "Wersja $target nie działa."
  check_local || die "Wersja $target nie działa."
  if [[ $was_public == yes ]]; then
    check_public || die "Adres https://$HOST działał przed zmianą wersji, a teraz nie działa."
  fi
}

# finish_switch <new PREVIOUS> <its backup>
finish_switch() {
  CURRENT=$SWITCHING_TO PREVIOUS=$1 PREVIOUS_BACKUP=$2
  SWITCHING_TO='' SWITCH_BACKUP='' SWITCH_RESTORED=''
  save_state
}

go_back() {
  step "Wracam do wersji $CURRENT"
  compose "$CURRENT" stop app || return 1
  start_database "$CURRENT" || return 1

  if [[ -n $SWITCH_BACKUP ]]; then
    local unknown
    unknown=$(unknown_migrations "$CURRENT") || return 1
    if [[ -n $unknown || $SWITCH_RESTORED == yes ]]; then
      restore_database "$SWITCH_BACKUP" || return 1
    fi
  fi

  start_version "$CURRENT" || return 1
  check_local || return 1
  SWITCHING_TO='' SWITCH_BACKUP='' SWITCH_RESTORED=''
  save_state
  say "Działa z powrotem wersja $CURRENT, z danymi sprzed zmiany."
}

on_exit() {
  local status=$?
  trap - EXIT
  trap '' INT TERM HUP
  if [[ -n $SWITCHING_TO ]] && ! go_back; then
    say ""
    say "BŁĄD: powrót do wersji $CURRENT się nie udał. Uruchom ./deploy.sh jeszcze raz, a skrypt spróbuje ponownie."
    say "Kopia bazy danych: ${SWITCH_BACKUP:-nie powstała, baza nie była zmieniana}"
    status=1
  fi
  exit "$status"
}

# Removes only BodyStack versions and backups that nothing refers to any more.
clean_up() {
  local directory version file
  for directory in "$VERSIONS"/*/; do
    version=$(basename "$directory")
    if [[ $version != "$CURRENT" && $version != "$PREVIOUS" ]]; then
      "${DOCKER[@]}" image rm "bodystack-app:$version" > /dev/null 2>&1 || true
      rm -r "${VERSIONS:?}/$version"
    fi
  done

  rm -f "$BACKUPS"/*.dump.part
  find "$BACKUPS" -name '*.dump' | sort -r | tail -n "+$((KEPT_BACKUPS + 1))" | while read -r file; do
    [[ $file == "$PREVIOUS_BACKUP" ]] || rm "$file"
  done
}

# --- Preparation -----------------------------------------------------------------------------------------------------

check_package() {
  step "Sprawdzam paczkę"
  (cd "$PACKAGE" && sha256sum --check --quiet SHA256SUMS >&2) ||
    die "Paczka jest niekompletna albo uszkodzona. Skopiuj ją na serwer jeszcze raz."
  say "Paczka z wersją $VERSION jest kompletna."
}

prepare() {
  [[ $EUID -ne 0 ]] || die "Uruchom skrypt na swoim koncie, bez sudo. O hasło do sudo zapyta sam."
  local tool
  for tool in curl flock gunzip sha256sum; do
    command -v "$tool" > /dev/null || die "Na serwerze brakuje programu $tool."
  done

  mkdir -p "$VERSIONS" "$BACKUPS"
  chmod 700 "$HOME_DIR"
  exec 9> "$HOME_DIR/lock"
  flock -n 9 || die "Skrypt już działa w innym oknie."

  # shellcheck source=/dev/null
  if [[ -f $STATE ]]; then source "$STATE"; fi

  say "Docker wymaga uprawnień administratora, więc sudo może zapytać o Twoje hasło."
  sudo -v || die "Bez sudo nie da się uruchomić Dockera."
  cd /
  "${DOCKER[@]}" compose version > /dev/null || die "Nie znalazłem Dockera w /snap/bin/docker."

  read_secrets
  trap on_exit EXIT
  trap 'exit 130' INT TERM HUP

  if [[ -n $SWITCHING_TO ]]; then
    say "Poprzednia zmiana wersji została przerwana."
    go_back || exit 1
  fi
}

require_installed() { [[ -n $CURRENT ]] || die "BodyStack nie jest jeszcze zainstalowany. Uruchom najpierw ./deploy.sh"; }

read_secrets() {
  POSTGRES_PASSWORD='' APP_DB_PASSWORD='' FITATU_API_SECRET=''
  # shellcheck source=/dev/null
  if [[ -f $SECRETS ]]; then source "$SECRETS"; fi
}

save_secrets() {
  local name
  for name in POSTGRES_PASSWORD APP_DB_PASSWORD FITATU_API_SECRET; do
    printf '%s=%q\n' "$name" "${!name}"
  done > "$SECRETS.new"
  mv "$SECRETS.new" "$SECRETS"
}

ask_for_fitatu_secret() {
  say "Podaj sekret API Fitatu. Nie będzie widoczny podczas wpisywania."
  say "Możesz na razie nacisnąć Enter i zostawić go pustym. Działać będzie wtedy tylko demo, a połączenie z Fitatu nie."
  say "Sekret dodasz później poleceniem: ./deploy.sh fitatu-secret"
  read -rsp "Sekret Fitatu: " FITATU_API_SECRET || true
  say ""
}

random_password() { od -An -N32 -tx1 /dev/urandom | tr -d ' \n'; }

create_secrets() {
  [[ -z $POSTGRES_PASSWORD ]] || return 0
  if "${DOCKER[@]}" volume inspect "$PROJECT-db" > /dev/null 2>&1; then
    die "Baza danych BodyStack już istnieje, ale brakuje pliku $SECRETS z hasłami do niej. Przywróć ten plik."
  fi

  step "Tworzę sekrety"
  POSTGRES_PASSWORD=$(random_password)
  APP_DB_PASSWORD=$(random_password)
  ask_for_fitatu_secret
  save_secrets
  say "Zapisane w $SECRETS. Tylko Ty możesz czytać ten plik."
}

add_version() {
  step "Wczytuję obraz aplikacji"
  gunzip -c "$PACKAGE/image.tar.gz" | "${DOCKER[@]}" load >&2
  mkdir -p "$VERSIONS/$VERSION"
  cp "$PACKAGE/compose.yml" "$PACKAGE/migrations" "$PACKAGE/SHA256SUMS" "$VERSIONS/$VERSION/"
  compose "$VERSION" pull --policy missing db
}

# --- Commands --------------------------------------------------------------------------------------------------------

install_first() {
  step "Uruchamiam BodyStack $VERSION po raz pierwszy"
  if ! start_version "$VERSION" || ! check_local; then
    compose "$VERSION" stop || true
    die "Instalacja się nie udała. Aplikacja jest zatrzymana. Po usunięciu przyczyny uruchom ./deploy.sh jeszcze raz."
  fi
  CURRENT=$VERSION
  save_state
}

update() {
  start_database "$CURRENT"
  local unknown
  unknown=$(unknown_migrations "$VERSION") || die "Nie udało się odczytać bazy danych. Nic nie zostało zmienione."
  [[ -z $unknown ]] ||
    die "Baza danych jest nowsza niż wersja $VERSION. Do poprzedniej wersji wrócisz poleceniem ./deploy.sh rollback"

  local replaced=$CURRENT
  switch_to "$VERSION"
  finish_switch "$replaced" "$SWITCH_BACKUP"
}

deploy() {
  check_package
  prepare
  create_secrets

  if [[ $CURRENT == "$VERSION" ]]; then
    cmp -s "$PACKAGE/SHA256SUMS" "$VERSIONS/$VERSION/SHA256SUMS" ||
      die "Wersja $VERSION już działa, ale pochodzi z innej paczki. Nowa paczka musi mieć nowy numer wersji."
    step "Wersja $VERSION jest już zainstalowana, sprawdzam tylko, czy działa"
    start_version "$VERSION" || die "Wersja $VERSION nie działa."
    check_local || die "Wersja $VERSION nie działa."
  else
    add_version
    if [[ -z $CURRENT ]]; then install_first; else update; fi
    clean_up
  fi

  if works_publicly; then
    say "Adres https://$HOST działa."
  else
    say "Adres https://$HOST jeszcze nie działa. Zrób kroki o tunelu i DNS z pliku INSTRUKCJA.md."
  fi
  step "Gotowe. Działa BodyStack $CURRENT."
}

rollback() {
  prepare
  require_installed
  if [[ -z $PREVIOUS ]]; then
    say "Nie ma wcześniejszej wersji, do której można wrócić. Nic nie zmieniam, działa wersja $CURRENT."
    return 0
  fi
  "${DOCKER[@]}" image inspect "bodystack-app:$PREVIOUS" > /dev/null 2>&1 || die "Brakuje obrazu wersji $PREVIOUS."

  start_database "$CURRENT"
  local unknown restore='' answer
  unknown=$(unknown_migrations "$PREVIOUS") || die "Nie udało się odczytać bazy danych. Nic nie zostało zmienione."
  if [[ -n $unknown ]]; then
    restore=$PREVIOUS_BACKUP
    [[ -f $restore ]] || die "Wersja $PREVIOUS wymaga starszej bazy danych, ale brakuje jej kopii: $restore"
    say ""
    say "UWAGA: wersja $CURRENT zmieniła budowę bazy danych i wersja $PREVIOUS jej nie odczyta."
    say "Powrót przywróci bazę z kopii $(basename "$restore")."
    say "Zniknie wszystko, co zapisano od tamtej chwili: nowe konta, połączenia, pobrane posiłki, wpisane wagi i biegi z planami."
    say "Wag i biegów nie da się pobrać ponownie, trzeba je będzie wpisać od nowa."
    say "Najpierw zrobię kopię obecnej bazy, więc te dane da się później odzyskać."
    read -rp "Wpisz TAK, żeby wrócić do wersji $PREVIOUS: " answer || true
    [[ $answer == TAK ]] || { say "Nic nie zmieniam, działa wersja $CURRENT."; return 0; }
  fi

  switch_to "$PREVIOUS" "$restore"
  # Without a previous version, a second rollback by mistake changes nothing.
  finish_switch '' ''
  step "Gotowe. Działa BodyStack $CURRENT."
}

# give_password <command of the app> <email> <what to say when it fails>. Asks for the password and passes it on.
give_password() {
  local command=$1 email=$2 failed=$3 password repeated id
  read -rsp "Hasło (co najmniej 12 znaków, nie będzie widoczne): " password
  say ""
  read -rsp "Powtórz hasło: " repeated
  say ""
  [[ $password == "$repeated" ]] || die "Hasła są różne. $failed"
  [[ ${#password} -ge 12 ]] || die "Hasło jest za krótkie. $failed"

  id=$(container app) || die "Aplikacja nie działa. Uruchom najpierw ./deploy.sh"
  # shellcheck disable=SC2016
  printf '%s\n' "$email" "$password" |
    "${DOCKER[@]}" exec -i "$id" sh -c 'IFS= read -r email; exec dotnet BodyStack.Server.dll "$1" --email "$email"' sh "$command" > /dev/null ||
    die "$failed Powód jest podany wyżej, po angielsku."
}

create_account() {
  prepare
  require_installed
  local email
  say "Użyj adresu e-mail, którego nie ma nigdzie publicznie, na przykład na GitHubie."
  read -rp "Adres e-mail: " email
  give_password create-account "$email" "Konto nie powstało."
  say "Konto $email jest gotowe. Zaloguj się na https://$HOST"
}

set_password() {
  prepare
  require_installed
  local email
  read -rp "Adres e-mail konta: " email
  give_password set-password "$email" "Hasło się nie zmieniło."
  say "Konto $email ma nowe hasło. Zalogowane przeglądarki zostaną wylogowane w ciągu kilku minut."
}

change_fitatu_secret() {
  prepare
  require_installed
  ask_for_fitatu_secret
  save_secrets
  start_version "$CURRENT" || die "Aplikacja nie uruchomiła się po zmianie sekretu."
  check_local || die "Aplikacja nie działa po zmianie sekretu."
  say "Sekret Fitatu jest zapisany."
}

show_status() {
  prepare
  require_installed
  say "Zainstalowana wersja: $CURRENT, poprzednia: ${PREVIOUS:-brak}"
  "${DOCKER[@]}" ps -a --filter "label=com.docker.compose.project=$PROJECT" --format 'table {{.Label "com.docker.compose.service"}}\t{{.Status}}'
  check_local
  if works_publicly; then say "Adres https://$HOST działa."; else say "Adres https://$HOST nie działa."; fi
}

usage() {
  say "Użycie: ./deploy.sh                  instaluje tę wersję albo aktualizuje do niej"
  say "        ./deploy.sh rollback         wraca do poprzedniej wersji"
  say "        ./deploy.sh create-account   zakłada konto"
  say "        ./deploy.sh set-password     ustawia nowe hasło do konta"
  say "        ./deploy.sh fitatu-secret    zmienia sekret API Fitatu"
  say "        ./deploy.sh status           pokazuje, co działa"
}

# shellcheck source=/dev/null
source "$PACKAGE/release.conf"

case "$#:${1-}" in
  0:) deploy ;;
  1:rollback) rollback ;;
  1:create-account) create_account ;;
  1:set-password) set_password ;;
  1:fitatu-secret) change_fitatu_secret ;;
  1:status) show_status ;;
  *) usage; exit 1 ;;
esac

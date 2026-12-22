#!/usr/bin/env bash
# Optional: keeps BodyStack's containers away from the server and the home network. The owner runs it, never deploy.sh.
#
# The rules live in an nftables table of their own, so no rule of Docker or any other service is touched. A packet has
# to pass every table, so what this one refuses, no other rule can let through.
set -euo pipefail

RULES=/etc/bodystack-firewall.nft
UNIT=/etc/systemd/system/bodystack-firewall.service
SERVICE=bodystack-firewall.service
RESTORE_UNIT=/etc/systemd/system/bodystack-firewall-restore.service
RESTORE_SERVICE=bodystack-firewall-restore.service
APP_URL=http://127.0.0.1:8013/api/health

say() { printf '%s\n' "$*"; }
die() { printf '\nBŁĄD: %s\n' "$*" >&2; exit 1; }

# The first two lines make loading the file again replace the table instead of adding to it.
rules() {
  cat <<'NFT'
table inet bodystack
delete table inet bodystack

table inet bodystack {
  # From the app to other machines and containers.
  chain forward {
    type filter hook forward priority -10; policy accept;
    iifname != "bodystack-prod" accept
    ct state established,related accept
    meta l4proto { tcp, udp } th dport 53 accept
    ip daddr { 10.0.0.0/8, 100.64.0.0/10, 169.254.0.0/16, 172.16.0.0/12, 192.168.0.0/16, 224.0.0.0/4 } reject
    meta nfproto ipv6 reject
  }

  # From the app and the database to the server itself. Answers to the tunnel belong to connections it opened.
  chain input {
    type filter hook input priority -10; policy accept;
    iifname != { "bodystack-prod", "bodystack-db" } accept
    ct state established,related accept
    iifname "bodystack-prod" meta l4proto { tcp, udp } th dport 53 accept
    reject
  }
}
NFT
}

# Starting, restarting or reloading nftables clears every rule, so the service follows it and puts these back.
unit() {
  cat <<UNIT
[Unit]
Description=Keeps BodyStack away from the server and the home network
After=nftables.service
PartOf=nftables.service
ReloadPropagatedFrom=nftables.service

[Service]
Type=oneshot
RemainAfterExit=yes
ExecStart=/usr/sbin/nft -f $RULES
ExecReload=/usr/sbin/nft -f $RULES
ExecStop=-/usr/sbin/nft delete table inet bodystack

[Install]
WantedBy=multi-user.target nftables.service
UNIT
}

# When nftables starts for the first time, the service above is already active and systemd would not run it again.
restore_unit() {
  cat <<UNIT
[Unit]
Description=Puts BodyStack's firewall back after nftables has started
After=nftables.service $SERVICE

[Service]
Type=oneshot
ExecStart=/usr/sbin/nft -f $RULES

[Install]
WantedBy=nftables.service
UNIT
}

require_tools() {
  [[ $EUID -ne 0 ]] || die "Uruchom skrypt na swoim koncie, bez sudo. O hasło do sudo zapyta sam."
  [[ -x /usr/sbin/nft ]] || die "Brakuje programu nft. Zainstaluj go: sudo apt install nftables"
  sudo -v || die "Bez sudo nie da się zmienić zapory."
}

show() {
  say "Zapora BodyStack blokuje połączenia, które zaczynają kontenery BodyStack:"
  say "  - do samego serwera,"
  say "  - do sieci domowej i innych adresów prywatnych."
  say "Nadal działają: tunel, zapytania DNS (port 53) oraz internet, czyli Fitatu i Suunto."
  say ""
  say "Polecenie ./firewall.sh on doda tylko te trzy pliki i uruchomi usługę $SERVICE:"
  say ""
  say "--- $RULES"
  rules
  say ""
  say "--- $UNIT"
  unit
  say ""
  say "--- $RESTORE_UNIT (przywraca reguły, gdy usługa nftables wystartuje i je skasuje)"
  restore_unit
  say ""
  say "Reguły są w osobnej tabeli nftables o nazwie bodystack. Reguły innych usług się nie zmieniają."
  say "Wszystko cofa jedno polecenie: ./firewall.sh off"
}

app_works() {
  local container
  curl -fsS -m 10 -o /dev/null "$APP_URL" || { say "Aplikacja nie odpowiada pod $APP_URL"; return 1; }
  container=$(sudo /snap/bin/docker ps -q --filter label=com.docker.compose.project=bodystack-prod \
    --filter label=com.docker.compose.service=app)
  sudo /snap/bin/docker exec "$container" wget -q -T 15 -O /dev/null https://www.cloudflare.com/cdn-cgi/trace ||
    { say "Aplikacja nie ma dostępu do internetu."; return 1; }
}

remove() {
  if [[ -e $RESTORE_UNIT ]]; then
    sudo systemctl disable "$RESTORE_SERVICE"
    sudo rm "$RESTORE_UNIT"
  fi
  if [[ -e $UNIT ]]; then
    sudo systemctl disable --now "$SERVICE"
    sudo rm "$UNIT"
    sudo systemctl daemon-reload
  fi
  sudo rm -f "$RULES"
  if sudo nft list table inet bodystack > /dev/null 2>&1; then sudo nft delete table inet bodystack; fi
}

turn_on() {
  local answer
  require_tools
  app_works || die "Najpierw doprowadź BodyStack do działania. Zapora się nie zmieniła."
  show
  say ""
  read -rp "Wpisz TAK, żeby włączyć zaporę: " answer || true
  [[ $answer == TAK ]] || { say "Nic nie zmieniam."; return 0; }

  # Until the check below has passed, any way out removes everything again.
  trap 'remove; printf "\nBŁĄD: %s\n" "Zapora nie zadziałała poprawnie, więc ją usunąłem." >&2' EXIT
  rules | sudo tee "$RULES" > /dev/null
  sudo nft --check -f "$RULES"
  unit | sudo tee "$UNIT" > /dev/null
  restore_unit | sudo tee "$RESTORE_UNIT" > /dev/null
  sudo systemctl daemon-reload
  sudo systemctl enable "$SERVICE" "$RESTORE_SERVICE"
  sudo systemctl restart "$SERVICE"
  app_works
  trap - EXIT
  say ""
  say "Zapora działa i włączy się sama po restarcie serwera. Aplikacja odpowiada i ma dostęp do internetu."
}

turn_off() {
  require_tools
  remove
  say "Zapora BodyStack jest usunięta."
}

status() {
  require_tools
  if sudo nft list table inet bodystack 2> /dev/null; then
    say "Zapora BodyStack działa."
  else
    say "Zapora BodyStack nie działa."
  fi
}

case "$#:${1-}" in
  0:) show ;;
  1:on) turn_on ;;
  1:off) turn_off ;;
  1:status) status ;;
  *)
    say "Użycie: ./firewall.sh          pokazuje, co zmieni zapora, i nic nie robi"
    say "        ./firewall.sh on       włącza zaporę"
    say "        ./firewall.sh off      usuwa ją w całości"
    say "        ./firewall.sh status   pokazuje, czy działa"
    exit 1
    ;;
esac

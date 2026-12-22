#!/usr/bin/env bash
# Runs after scenario.sh, once the whole server has restarted. See run.sh.
set -euo pipefail
source ~/test/common.sh

headline "The server has restarted"
for _ in $(seq 60); do [[ $(running_version 2> /dev/null) == *" healthy" ]] && break; sleep 1; done
expect "the app starts by itself" "$(running_version)" "bodystack-app:same-schema healthy"
sudo nginx -c ~/test/tunnel.conf
expect "still signed in" "$(account)" "$email"
expect "the firewall still blocks the home network" "$(reach "http://$device")" blocked
expect "the firewall still lets the internet through" "$(reach https://www.cloudflare.com/cdn-cgi/trace)" open

headline "Removing the firewall"
output=$("$releases/$first/firewall.sh" off 2>&1)
expect "removed" "$output" "jest usunięta"
expect "no rules left" "$(sudo nft list tables | grep -c 'inet bodystack' || true)" 0
expect "no files left" "$(sudo find /etc -name 'bodystack-firewall*' | wc -l)" 0
expect "the home network is open again" "$(reach "http://$device")" open

headline "ALL PASSED"

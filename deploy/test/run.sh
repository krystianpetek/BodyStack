#!/usr/bin/env bash
# Tries a release package on a stand-in for the server: deploy/test/run.sh <package> [earlier package]
# With an earlier package it only tries the update from that release and going back to it.
# Needs a Docker that may run privileged containers.
set -euo pipefail
export MSYS_NO_PATHCONV=1

package=$(cd "$1" && pwd)
earlier=${2:+$(cd "$2" && pwd)}
cd "$(dirname "$0")"
source "$package/release.conf"
server=bodystack-deploy-test-$$
device=bodystack-deploy-test-device-$$

wait_for_docker() { until docker exec "$server" docker info > /dev/null 2>&1; do sleep 1; done; }
scenario() { docker exec -u owner -w /home/owner "$server" bash "test/$1" "$device_address"; }

docker build -q -t bodystack-deploy-test . > /dev/null
trap 'docker rm -fv "$server" "$device" > /dev/null 2>&1' EXIT
docker run -d --privileged --cgroupns private --tmpfs /run --add-host "$HOST:127.0.0.1" \
  --name "$server" bodystack-deploy-test > /dev/null
# Another machine on the same network as the server.
docker run -d --name "$device" --entrypoint python3 bodystack-deploy-test -m http.server 80 > /dev/null
device_address=$(docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' "$device")
wait_for_docker

docker exec "$server" install -d -o owner /home/owner/test /home/owner/test/package /home/owner/bodystack-releases
tar -C "$package" -cf - . | docker exec -i -u owner "$server" tar -C /home/owner/test/package -xf -
tar -cf - ./*.sh tunnel.conf fitatu.py | docker exec -i -u owner "$server" tar -C /home/owner/test -xf -

if [[ -n $earlier ]]; then
  docker exec "$server" install -d -o owner /home/owner/test/earlier
  tar -C "$earlier" -cf - . | docker exec -i -u owner "$server" tar -C /home/owner/test/earlier -xf -
  scenario upgrade.sh
  exit
fi

scenario scenario.sh
docker restart "$server" > /dev/null
wait_for_docker
scenario after-restart.sh

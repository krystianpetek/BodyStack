#!/usr/bin/env bash
# Tries a release package on a stand-in for the server: deploy/test/run.sh <package directory>
# Needs a Docker that may run privileged containers.
set -euo pipefail
export MSYS_NO_PATHCONV=1

here=$(cd "$(dirname "$0")" && pwd)
package=$(cd "$1" && pwd)
name=bodystack-deploy-test-$$

cd "$here"
docker build -q -t bodystack-deploy-test . > /dev/null
trap 'docker rm -fv "$name" > /dev/null' EXIT
docker run -d --privileged --name "$name" bodystack-deploy-test > /dev/null
until docker exec "$name" docker info > /dev/null 2>&1; do sleep 1; done

docker exec "$name" install -d -o owner /home/owner/test /home/owner/bodystack-releases
tar -C "$package" -cf - . | docker exec -i -u owner "$name" sh -c 'mkdir /home/owner/test/package && tar -C /home/owner/test/package -xf -'
tar -C "$here" -cf - scenario.sh tunnel.conf fitatu.py | docker exec -i -u owner "$name" tar -C /home/owner/test -xf -
docker exec -u owner -w /home/owner "$name" bash test/scenario.sh

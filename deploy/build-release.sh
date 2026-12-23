#!/usr/bin/env bash
# Builds the package that goes to the server: deploy/build-release.sh <version> <public host name>
set -euo pipefail

if [[ $# -ne 2 || ! $1 =~ ^[0-9A-Za-z][0-9A-Za-z._-]*$ || ! $2 =~ ^[0-9a-z.-]+$ ]]; then
  echo "Usage: $0 <version, e.g. 1.0.0> <public host name, e.g. bodystack.example.com>" >&2
  exit 1
fi

version=$1
host=$2
cd "$(dirname "$0")/.."
package=artifacts/bodystack-$version

if [[ -n $(git status --porcelain) ]]; then
  echo "Commit your changes first, so the package matches a commit." >&2
  exit 1
fi
if [[ -e $package ]]; then
  echo "$package already exists. Choose a new version, or delete it." >&2
  exit 1
fi

# BuildKit adds a second, "unknown" platform with provenance, which older versions of Docker cannot load.
commit=$(git rev-parse HEAD)
docker build --platform linux/amd64 --provenance=false --build-arg "COMMIT=$commit" \
  --label "org.opencontainers.image.revision=$commit" -t "bodystack-app:$version" .

mkdir -p "$package"
docker save "bodystack-app:$version" | gzip > "$package/image.tar.gz"

for file in compose.yml INSTRUKCJA.md; do
  sed -e "s/__VERSION__/$version/g" -e "s/__HOST__/$host/g" "deploy/$file" > "$package/$file"
done
cp deploy/deploy.sh deploy/firewall.sh "$package/"
chmod +x "$package"/*.sh
printf 'VERSION=%s\nHOST=%s\n' "$version" "$host" > "$package/release.conf"

# deploy.sh compares this list with the database, to know whether this version can work with it.
for file in BodyStack.Server/Infrastructure/Persistence/Migrations/*.Designer.cs; do
  basename "$file" .Designer.cs
done | sort > "$package/migrations"

(cd "$package" && sha256sum image.tar.gz compose.yml deploy.sh firewall.sh INSTRUKCJA.md release.conf migrations > SHA256SUMS)
echo "The package is in $package"

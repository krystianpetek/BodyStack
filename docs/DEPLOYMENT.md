# Deployment

BodyStack runs on one server as two containers: the app, with the frontend inside, and PostgreSQL. A Cloudflare Tunnel on the same server ends HTTPS and passes plain HTTP to the app. Nothing is built on the server.

```
browser ──HTTPS──> Cloudflare ──tunnel──> cloudflared (host) ──HTTP──> 127.0.0.1:8013 ──> app ──> db
```

## Making a release

You need Docker, and every change has to be committed.

```bash
deploy/build-release.sh 1.0.0 bodystack.example.com
deploy/test/run.sh artifacts/bodystack-1.0.0
```

The first command builds the image and puts the package in `artifacts/bodystack-1.0.0`. The version and the public host name are filled in there, so neither is in the repository. The second tries the package on a stand-in for the server, and takes about five minutes. It includes a restart of the whole server. With an earlier package as its second argument, it tries the update from that release instead, and going back to it. GitHub Actions does that with the release that runs in production; change it in `ci.yml` after every deployment.

| File | Purpose |
| --- | --- |
| `image.tar.gz` | The app's image |
| `compose.yml` | From [deploy/compose.yml](../deploy/compose.yml) |
| `deploy.sh` | Installs, updates and goes back ([source](../deploy/deploy.sh)) |
| `firewall.sh` | Recommended firewall for the server ([source](../deploy/firewall.sh)) |
| `INSTRUKCJA.md` | The owner's guide, in Polish ([source](../deploy/INSTRUKCJA.md)) |
| `migrations` | The database migrations this version knows |
| `release.conf`, `SHA256SUMS` | Version and host name, and checksums of everything |

Copy the package to `~/bodystack-releases/<version>/` on the server and run `./deploy.sh` there. The guide has every step, including the tunnel and DNS.

## What deploy.sh does

| Command | Effect |
| --- | --- |
| `./deploy.sh` | Installs this version, or updates to it. Running it again only checks that it works |
| `./deploy.sh rollback` | Returns to the previous version, one step back |
| `./deploy.sh create-account` | Makes an account, with a hidden password prompt |
| `./deploy.sh set-password` | Gives an account a new password and ends its sessions |
| `./deploy.sh fitatu-secret` | Changes the Fitatu API secret |
| `./deploy.sh status` | Shows what runs and whether it answers |

An update stops the app, backs up the database, starts the new version and checks it. The check asks the app the way the tunnel does, and also the public address if that worked before. When something fails, the script goes back to the previous version by itself. If the script is cut off, the next run goes back first.

Everything it keeps is in `~/bodystack` on the server: the secrets (readable only by the owner), the state, the backups and the installed Compose files. In Docker it touches only the project `bodystack-prod` and images named `bodystack-app`.

## Layers of protection

- **Only the tunnel gets in.** The app listens on `127.0.0.1:8013` and the database publishes no port.
- **The database is on its own internal network**, which only the app shares and which has no way out. The app signs in as a user that owns its own database and has no other rights. `deploy.sh` creates that user, and only `deploy.sh` uses the superuser, from inside the database's container.
- **The app runs as an ordinary user** with no capabilities and a read-only file system.
- **Cloudflare must not cache the API.** The guide has a cache rule that bypasses `/api/*` for the public host. It is a second layer, because the app already forbids caching in every answer of the API.
- **The owner's email should not be public.** Make the account with an address that appears nowhere, including the commits of this repository.
- **The firewall is optional, but recommended** before the site goes public. `./firewall.sh` shows the rules, `on` turns them on and `off` removes them. The containers can then no longer open connections to the server or to private addresses, except for DNS. The tunnel and the internet keep working. The rules are in an nftables table of their own, loaded by a systemd service that also puts them back when the `nftables` service starts, restarts or reloads. No other rule is changed, and none can let through what this table refuses. `deploy.sh` never runs it.

## The database and older versions

The app migrates the database when it starts, and an older version may not understand the result. `deploy.sh` compares the migrations in the database with the list in each package:

- **The older version knows them all.** Only the app changes, and the data stays.
- **It does not.** The backup from just before the update is restored too. After a failed update this happens by itself. `rollback` first explains that everything saved since the update will disappear, including weights and races, which cannot be fetched again, and waits for confirmation. It also backs up the current database.
- **An older package is run as an update.** The script refuses.

A restore goes into a new database that replaces the old one only when it is complete.

## Good to know

- **Encryption keys.** They are in the volume `bodystack-prod-keys` and not in the backups, for the reason in [ADR 0003](adr/0003-data-protection-keys-live-outside-the-database.md). If they are lost, people have to sign in and connect their services again.
- **Backups.** They are made only when versions change, and stay on the same server. They do not protect against losing it.
- **Forwarded headers.** The app's Docker network has a fixed subnet, because requests from the tunnel reach the app from its gateway. Only that one address is trusted, so the app sees each visitor's real address and its limits count by it. Any program on the server itself can also use the gateway.
- **Snap.** Docker installed as a snap cannot read every file, so the script hands it everything through pipes. That also keeps secrets out of the system log, where `sudo` writes its arguments and the variables it passes on. It also cannot start containers with `no-new-privileges`, which is why the Compose file leaves it out.
- **PostgreSQL.** The image is pinned by digest and downloaded on the first install. To update it, change the digest in `deploy/compose.yml`. A new major version needs a dump and restore, which the script does not do.

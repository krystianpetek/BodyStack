# BodyStack

BodyStack puts food and movement on one scale. It takes a person's meals from **Fitatu** and their activity, workouts and sleep from the **Suunto** watch, and shows how much energy came in and how much went out, day by day.

**Try it: [bodystack.smart-code.online](https://bodystack.smart-code.online)**. The demo opens without an account and shows only made-up data.

A day can be read as two stacks of blocks, where equal heights always mean equal energy:

![A demo day as two stacks: meals on one side, burned energy on the other](docs/images/day.png)

The same day can be read as a sentence, in English or Polish:

![The same demo day written as a sentence, with the eaten, burned and slept amounts highlighted](docs/images/sentence.png)

A race plan shows how the carbohydrate store shrinks along the route, and where it runs low:

![A demo race plan: the carbohydrate store with its likely range above the height profile of the route, running low about 16 km in](docs/images/race.png)

A question about nights gets an answer in plain words, with every night behind it:

![A demo answer: after days with a deficit over 500 kcal, HRV at night was 5.4 ms lower on average, with a dot for each night](docs/images/check.png)

*All pictures come from the demo.*

## What it does

- **Counts every calorie once.** The watch reports a workout both on its own and as part of the whole day's movement. BodyStack removes the overlap.
- **Explains its numbers.** Every main number of a day opens the steps that lead to it, in everyday words.
- **Answers questions about nights.** "Does a deficit over 500 kcal change HRV at night?" gets a yes with its size and likely range, no visible difference, or too few nights. It never claims that one thing causes the other.
- **Judges the watch.** What the watch says was burned is compared with what food and weight imply, and the uncertainty is always shown.
- **Copes without one of the services.** When Fitatu or Suunto cannot answer, [intervals.icu](https://intervals.icu) stands in with its total of eaten calories, sleep and workouts. The page says so, and nothing is ever counted from two places.
- **Keeps gaps visible.** A day without meals or watch data gets no balance and stays out of the averages.
- **Recalculates a month live.** The work runs in the background, and its progress appears as each day is done.
- **Fetches the whole history.** One button goes back to the first day the services have, slowly and in the background. It can be stopped, and it survives a restart.
- **Plans the fuel for a race.** From a GPX file, or just a distance and ascent, it estimates where the carbohydrate runs low. The [model](docs/RACE-MODEL.md) comes from published research, is fitted to the person's own runs, and answers with a range. A plan can start from a race in the intervals.icu calendar. Only the distance and heights of the route are kept.
- **Hangs a year on the wall.** Every day of a year is two small stacks on one screen, and the same picture can be printed on A4 or A3 or saved as a PNG.
- **Keeps accounts apart.** Everything is scoped to one account, including live updates, and tests check every endpoint for it.

## How it is built

| Part | Technology |
| --- | --- |
| Backend | .NET 10 minimal API, EF Core, PostgreSQL, ASP.NET Core Identity, SignalR |
| Frontend | React 19, TypeScript, Vite, TanStack Query, i18next, CSS modules |
| Tests | xUnit with a real PostgreSQL in Docker, Vitest, Playwright |

```text
BodyStack.Server/
  Api/             endpoints
  Application/     use cases
  Domain/          calculations, without any framework
  Integrations/    Fitatu, Suunto and intervals.icu clients, and the made-up ones for the demo
  Infrastructure/  database, encryption, background work
bodystack.client/src/
  api/             requests, live updates and the shapes they carry
  app/             routes and data loading
  ui/              components that only get props, texts and sentence templates
deploy/            the release package for the server, and its test
```

Totals and balances are worked out on the server. The client only shows them.

The demo runs the same code as real accounts, down to the parsers and the database. Only the answers of Fitatu, Suunto and intervals.icu are made up (`BodyStack.Server/Integrations/Demo`). It covers the current month and the twelve before it, and visitors can recalculate a month but change nothing.

More to read:

- [Glossary](GLOSSARY.md): the words used in the code
- [Decisions](docs/adr): [why the demo has a backend](docs/adr/0001-demo-runs-through-the-backend.md), [why it is an ordinary account](docs/adr/0002-the-demo-is-an-ordinary-account.md), [where the encryption keys live](docs/adr/0003-data-protection-keys-live-outside-the-database.md), [what workout calories include](docs/adr/0004-workout-calories-include-resting-energy.md), [what is kept from the watch](docs/adr/0005-nights-and-workouts-are-kept-without-routes.md), [where the weight comes from](docs/adr/0006-weight-comes-from-intervals-icu.md), [why pages do not wait for the services](docs/adr/0007-stored-data-first-newer-data-later.md), [when intervals.icu is used instead](docs/adr/0008-intervals-icu-stands-in-for-fitatu-and-suunto.md), [how the watch data is stored](docs/adr/0009-the-watch-samples-are-stored-packed-by-month.md)
- [Checks](docs/CHECKS.md): how questions about nights are answered and the watch is judged, with the assumptions and sources
- [The race model](docs/RACE-MODEL.md): formulas, sources and assumptions
- [Errors](BodyStack.Server/docs/EXCEPTIONS.md) and [live updates](docs/SIGNALR-ISOLATION.md)

## Run it

You need the .NET 10 SDK, Node.js 24, Docker, and a trusted development certificate (`dotnet dev-certs https --trust`), because sign-in works only over HTTPS.

```bash
docker compose up -d                    # PostgreSQL on localhost:12334
npm install --prefix bodystack.client
dotnet run --project BodyStack.Server
```

Open https://localhost:53559 and choose the demo. The server starts the frontend and creates the tables by itself.

There is no registration. To make an account of your own, run this command, which asks for a password of at least 12 characters:

```bash
dotnet run --project BodyStack.Server -- create-account --email you@example.com
```

`--time-zone` sets the account's time zone (`Europe/Warsaw` by default). To change the password later, which also signs the account out everywhere within minutes:

```bash
dotnet run --project BodyStack.Server -- set-password --email you@example.com
```

Connecting a real Fitatu account also needs an API secret that is not in this repository:

```bash
dotnet user-secrets set "Fitatu:ApiSecret" "<secret>" --project BodyStack.Server
```

Weight can come from [intervals.icu](https://intervals.icu), with the personal API key from its settings, or be entered by hand or read from a CSV file. The same key brings what stands in for Fitatu and Suunto, and planned races.

While `npm run dev` is running in `bodystack.client`, `/preview.html` shows every state of the interface with made-up data.

## Test it

```bash
dotnet test BodyStack.Server.Tests      # starts and removes its own PostgreSQL

cd bodystack.client
npm run lint
npm run test:run
npm run build
npx playwright install chromium         # once
npm run test:e2e                        # needs docker compose up -d
```

GitHub Actions runs all of this for every pull request.

## Deploy it

`deploy/build-release.sh` makes a package with the finished image, and `deploy.sh` inside it installs, updates and goes back on the server. [Deployment](docs/DEPLOYMENT.md) explains how.

## Configuration

Settings can come from environment variables, with `__` instead of `:`.

| Setting | Meaning |
| --- | --- |
| `ConnectionStrings:Default` | The PostgreSQL connection |
| `Fitatu:ApiSecret` | The Fitatu API secret |
| `DataProtection:KeysPath` | Folder for the keys that encrypt tokens and cookies. Required outside development, and it must survive a container rebuild ([ADR 0003](docs/adr/0003-data-protection-keys-live-outside-the-database.md)) |
| `HistoryImport:PauseBetweenDays` | How long the import of the whole history waits between days, `00:00:01.5` by default |
| `Fetch:MealsLimit`, `Fetch:WatchLimit` | How long Fitatu may take for one day and Suunto for its whole export, `00:00:45` and `00:02:00` by default |
| `Fetch:PauseAfterFailure` | How long a service that did not answer is left alone, unless the person asks to try again, `00:01:00` by default |
| `Fetch:WatchMemoryMegabytes` | How much memory the watch data of all accounts may take together, `200` by default. Five years of one account take about 12. The rest is read from the database when it is needed |
| `ReverseProxy:TrustedNetworks:0` | The network the reverse proxy connects from, such as `172.30.0.0/16` |

When HTTPS ends at a proxy, the app learns the visitor's address and scheme from `X-Forwarded-For` and `X-Forwarded-Proto`. It trusts them only from the same machine or from a network listed above, and sign-in does not work behind a proxy that is not listed. List only the proxy's network and do not expose the app's own port, or anyone could make up an address and get around the limits below.

## API

Everything except `/api/health`, signing in and opening the demo needs a signed-in account.

| Endpoint | Description |
| --- | --- |
| `GET /api/account`, `POST /api/account/sign-in`, `POST /api/account/sign-out` | The account and signing in |
| `POST /api/demo` | Opens the demo |
| `GET /api/connections`, `PUT` and `DELETE /api/connections/{fitatu\|suunto\|intervals}` | The account's connections, and what has arrived from intervals.icu |
| `POST /api/connections/retry` | Lets services that did not answer a moment ago be asked again right away |
| `POST /api/connections/intervals/refresh` | Fetches the latest data from intervals.icu |
| `GET /api/history-import`, `POST /api/history-import`, `POST /api/history-import/stop` | The import of the whole history: its progress, starting or resuming it, and stopping it |
| `GET /api/days/{date}` | One day: eaten, burned, sleep and balance, with the steps that lead to each. Answers with what is stored, and `updates` says what is being fetched, could not be fetched, or has an expired connection. With `?following=true` it starts no new fetch for what is stored already ([ADR 0007](docs/adr/0007-stored-data-first-newer-data-later.md)) |
| `GET /api/months/{month}` | A month day by day, with averages |
| `GET /api/year`, or with `?year=` | The last twelve months or a calendar year, day by day, with counts and the years that have data |
| `GET /api/races`, `POST /api/races`, `DELETE /api/races/{race}` | Races, with the distance, ascent and heights of the route |
| `GET /api/races/planned` | Races in the intervals.icu calendar, with the person's own race that each is, or may be |
| `PUT /api/races/planned/{planned}/race` | Says which of the person's races a planned one is, or with `null` that it is none of them |
| `POST /api/races/planned/{planned}/use-date` | Moves the person's race to the day it has in intervals.icu |
| `POST /api/races/route` | Reads the distance and heights from a GPX file in the body, and stores nothing |
| `GET /api/races/plan?race=&seconds=&carbohydrate=&gels=&gelGrams=` | How long the fuel lasts. Whatever is left out comes from the saved plan or is suggested. Saves nothing |
| `PUT /api/races/{race}/plan` | Saves the plan of a race |
| `POST /api/months/{month}/recalculate` | Fetches the month's meals again, with progress on `/hubs/months` |
| `GET /api/weights?from=&to=`, `PUT` and `DELETE /api/weights/{date}` | Weights by day, in kg, with where each comes from |
| `POST /api/weights/import/preview` | What a CSV file with weights holds. Stores nothing |
| `POST /api/weights/import` | Weights from a CSV file with a date and a weight in every line. Answers how many were read, and which lines were not. A file in another unit than kilograms is refused |
| `GET /api/checks/nights?cause=&effect=` | Whether nights after such a day differ from the others, with the nights compared |
| `GET /api/checks/watch?weeks=` | The watch against food and weight over 3, 8, 12 or 16 weeks. Only 12 weeks or more get a result |
| `GET /api/days/{date}/export.csv`, `GET /api/months/{month}/export.csv` | Meals as CSV |
| `GET /api/tracking/export`, `GET /api/tracking/export-weekly` | Daily and weekly summary, as JSON or with `?format=csv` |

Requests that change something need the header `X-XSRF-TOKEN` with the value of the `XSRF-TOKEN` cookie, which `GET /api/account` sets. A request can carry at most 64 KB, a CSV file with weights 256 KB, and a GPX file 10 MB. Signing out ends the account's sessions in other browsers within minutes, except in the demo, which visitors share.

### Limits

A request over a limit gets the status 429 and a `Retry-After` header. An IPv6 address counts together with its whole /64 network.

| What | Limit |
| --- | --- |
| Requests from one address | 20 a second, and 600 at once after a quiet moment |
| Sign-in attempts from one address | 10 a minute, and 10 in 15 minutes for the same email |
| Sign-in attempts for one email | Every address has 3 in 15 minutes of its own. After those, all addresses share 30. Wrong passwords from elsewhere never lock the account |
| Exports running at once | 4 for an account, 2 of them from one address. Up to 8 more wait |
| Checks and race plans being worked out at once | 4 for an account, 2 of them from one address. Up to 100 more wait for an address, and 2,000 for an account. In the demo, answers to checks stay in memory until its data changes |
| Months being read at once | 4 for an account, 2 of them from one address. Up to 100 more wait for an address, and 2,000 for an account |
| Days in a tracking export | 366. In the demo, only the months it covers |
| Races | 30 for an account |
| Live connections from one address | 50 |
| Recalculations in the demo | One at a time and 6 in 5 minutes for a visitor, 3 at a time and 30 in 5 minutes for an address |

BodyStack is not affiliated with Fitatu, Suunto or intervals.icu.

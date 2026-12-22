# BodyStack

Monorepo dla aplikacji **BodyStack** (backend .NET + frontend React). Aplikacja łączy w jednym miejscu posiłki z **Fitatu** oraz aktywność, treningi i sen z **Suunto**, i liczy z nich dzienny bilans kalorii. Każda osoba ma własne konto, a dane kont są od siebie oddzielone.

Pojęcia używane w kodzie opisuje [GLOSSARY.md](GLOSSARY.md), a ważniejsze decyzje [docs/adr](docs/adr).

## Stack

- **Backend**: .NET 10 (minimal API), EF Core + PostgreSQL
- **Konta**: ASP.NET Core Identity, logowanie ciasteczkiem
- **Frontend**: React 19 + TypeScript, Vite, Tailwind CSS v4, React Router
- **Realtime**: SignalR (postęp przeliczania miesiąca)
- **i18n**: i18next (EN/PL)
- **Theme**: light/dark (globalny `ThemeProvider`, zapis w `localStorage`)

## Struktura repo

- `BodyStack.Server/` – API i SignalR hub
  - `Api/` – endpointy, `Application/` – przypadki użycia, `Domain/` – obliczenia, `Integrations/` – klienci Fitatu i Suunto, `Infrastructure/` – baza, szyfrowanie, zadania w tle
- `BodyStack.Server.Tests/` – testy backendu
- `bodystack.client/` – aplikacja SPA (dashboard + landing)

## Uruchomienie (dev)

### Wymagania

- .NET SDK 10
- Node.js 22 lub nowszy
- Docker (baza danych i testy backendu)
- zaufany certyfikat deweloperski: `dotnet dev-certs https --trust`

### 1. Baza danych

```bash
docker compose up -d
```

PostgreSQL działa wtedy na `localhost:12334`, a `appsettings.Development.json` już na niego wskazuje. Aplikacja sama tworzy i aktualizuje tabele przy starcie (migracje EF Core). Tabele utworzone przez wersje sprzed wprowadzenia kont nie są już używane.

### 2. Sekret Fitatu

Połączenie z Fitatu wymaga sekretu API, którego nie ma w repozytorium. Lokalnie ustaw go przez user-secrets:

```bash
dotnet user-secrets set "Fitatu:ApiSecret" "<sekret>" --project BodyStack.Server
```

### 3. Konto

Rejestracji nie ma. Konto zakłada polecenie, które pyta o hasło (co najmniej 12 znaków):

```bash
dotnet run --project BodyStack.Server -- create-account --email ty@example.com
```

Opcja `--time-zone` ustawia strefę czasową konta (domyślnie `Europe/Warsaw`). Hasło można też podać przez standardowe wejście, ale nigdy jako argument.

### 4. Aplikacja

```bash
npm install --prefix bodystack.client
dotnet run --project BodyStack.Server
```

API działa na `https://localhost:7225`, a frontend na `https://localhost:53559`. Frontend można też uruchomić osobno: `npm run dev` w `bodystack.client`. Logowanie działa tylko przez HTTPS.

## Testy

```bash
dotnet test BodyStack.Server.Tests

cd bodystack.client
npm run test:run
npm run lint
npm run build
```

Testy API potrzebują PostgreSQL. Same uruchamiają tymczasową bazę w Dockerze i usuwają ją po sobie, więc wystarczy, że Docker działa. Te same kroki wykonuje GitHub Actions dla każdego pull requesta i na `main`.

## Konfiguracja

Ustawienia można podać w zmiennych środowiskowych, z `__` zamiast `:`.

| Ustawienie | Znaczenie |
| --- | --- |
| `ConnectionStrings:Default` | Połączenie z PostgreSQL |
| `Fitatu:ApiSecret` | Sekret API Fitatu |
| `DataProtection:KeysPath` | Katalog na klucze szyfrujące tokeny i ciasteczka. Wymagany poza środowiskiem deweloperskim. Musi przetrwać przebudowę kontenera ([ADR 0003](docs/adr/0003-data-protection-keys-live-outside-the-database.md)) |
| `ReverseProxy:TrustedNetworks:0` | Sieć, z której łączy się reverse proxy, np. `172.30.0.0/16` |

### Za reverse proxy

Gdy HTTPS kończy się na proxy (np. Cloudflare Tunnel), aplikacja dostaje zwykłe HTTP, a adres i protokół odwiedzającego poznaje z nagłówków `X-Forwarded-For` i `X-Forwarded-Proto`. Ufa im tylko wtedy, gdy przychodzą z tego samego komputera albo z sieci wpisanej w `ReverseProxy:TrustedNetworks`. Bez tego ustawienia logowanie za proxy nie zadziała. Wpisz tylko sieć proxy i nie wystawiaj portu aplikacji na zewnątrz, bo inaczej każdy mógłby podać zmyślony adres i ominąć limit prób logowania.

## Demo

`POST /api/demo` loguje odwiedzającego na wspólne konto demo, bez hasła. Konto powstaje samo przy starcie aplikacji. Demo przechodzi przez ten sam kod co prawdziwe konta: wymyślone są tylko odpowiedzi Fitatu i Suunto (`BodyStack.Server/Integrations/Demo`), a parsowanie, obliczenia, baza, zadania w tle i SignalR są prawdziwe ([ADR 0001](docs/adr/0001-demo-runs-through-the-backend.md), [ADR 0002](docs/adr/0002-the-demo-is-an-ordinary-account.md)).

- Dane obejmują bieżący miesiąc i trzy poprzednie. Zależą tylko od daty, więc są takie same po restarcie i dla każdego odwiedzającego.
- W każdym miesiącu jeden dzień nie ma posiłków, a jeden danych z zegarka. Taki brak pojawia się dopiero, gdy dzień ma co najmniej trzy dni.
- Odwiedzający może przeliczyć miesiąc, ale niczego nie zmieni: reszta żądań zmieniających dane kończy się kodem `demo_read_only`.
- Nazwy jedzenia są po polsku albo angielsku, zależnie od nagłówka `Accept-Language`.

## Widoki

- `/` – landing page (publiczny)
- `/dashboard/fitatu` – Fitatu
- `/dashboard/suunto` – Suunto

## API

Wszystko poza `/api/health`, logowaniem i otwarciem demo wymaga zalogowania. Kody błędów opisuje [EXCEPTIONS.md](BodyStack.Server/docs/EXCEPTIONS.md).

| Endpoint | Opis |
| --- | --- |
| `GET /api/account`, `POST /api/account/sign-in`, `POST /api/account/sign-out` | Konto i logowanie |
| `POST /api/demo` | Otwiera demo |
| `GET /api/connections`, `PUT` i `DELETE /api/connections/{fitatu\|suunto}` | Połączenia konta |
| `GET /api/days/{data}` | Jeden dzień: zjedzone, spalone, sen, bilans |
| `GET /api/months/{miesiąc}` | Miesiąc dzień po dniu, ze średnimi |
| `GET /api/months/{miesiąc}/meals` | Stan pobrania posiłków dla każdego dnia |
| `POST /api/months/{miesiąc}/recalculate` | Pobiera posiłki miesiąca od nowa; postęp na hubie `/hubs/months` |
| `GET /api/days/{data}/export.csv`, `GET /api/months/{miesiąc}/export.csv` | Eksport posiłków |
| `GET /api/suunto/{activity\|sleep\|workouts}` | Dane z zegarka |
| `GET /api/tracking/export`, `GET /api/tracking/export-weekly` | Zestawienie dzienne i tygodniowe (JSON lub `?format=csv`) |

Żądania zmieniające dane muszą mieć nagłówek `X-XSRF-TOKEN` z wartością ciasteczka `XSRF-TOKEN`, które ustawia `GET /api/account`.

## i18n i motyw

- język: `bodystack.client/src/i18n.ts`, zapisywany w `localStorage` pod `bodystack.language`
- motyw: `bodystack.client/src/providers/ThemeProvider.tsx`, zapisywany pod `bodystack.theme`

## Licencja

Brak (do uzupełnienia).

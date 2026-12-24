# BodyStack __VERSION__ na serwerze

Wszystkie polecenia wpisujesz na swoim koncie na serwerze, bez `sudo` na początku, chyba że jest w poleceniu. O hasło do `sudo` skrypt zapyta sam.

Aplikacja działa w Dockerze i jest dostępna tylko na samym serwerze, pod `127.0.0.1:8013`. Na zewnątrz wystawia ją tunel Cloudflare pod adresem https://__HOST__. Skrypt nie dotyka innych usług.

## Pierwsza instalacja

### 1. Skopiuj paczkę

Na swoim komputerze, w katalogu z paczką (w miejsce `SERWER` wpisz to, czego używasz do logowania przez SSH):

```bash
ssh SERWER 'mkdir -p ~/bodystack-releases'
scp -r bodystack-__VERSION__ SERWER:bodystack-releases/__VERSION__
```

### 2. Uruchom instalację

Zaloguj się na serwer i sprawdź, czy sieć i port są wolne. Oba polecenia nie powinny nic wypisać:

```bash
ip route | grep '172\.30\.13\.'
ss -ltn | grep ':8013 '
```

Potem:

```bash
cd ~/bodystack-releases/__VERSION__
chmod +x deploy.sh firewall.sh
./deploy.sh
```

Skrypt zapyta o sekret API Fitatu. Możesz nacisnąć Enter i dodać go później poleceniem `./deploy.sh fitatu-secret`. Bez niego działa demo, ale nie da się połączyć konta z Fitatu.

Na końcu zobaczysz `Gotowe. Działa BodyStack __VERSION__.` oraz informację, że publiczny adres jeszcze nie działa. To normalne, zajmują się tym następne kroki.

### 3. Załóż swoje konto

Użyj adresu e-mail, którego nie ma nigdzie publicznie: ani na GitHubie, ani w historii commitów, ani na żadnej stronie. Nikt nie powinien móc zgadnąć, na jaki adres się logujesz. Aplikacja nic na ten adres nie wysyła.

```bash
./deploy.sh create-account
```

### 4. Dodaj adres do tunelu

Zrób kopię konfiguracji i otwórz ją:

```bash
sudo cp /etc/cloudflared/config.yml /etc/cloudflared/config.yml.przed-bodystack
sudo nano /etc/cloudflared/config.yml
```

W części `ingress`, **przed** ostatnią regułą `- service: http_status:404`, dodaj dwie linie z takim samym wcięciem jak sąsiednie reguły:

```yaml
  - hostname: __HOST__
    service: http://127.0.0.1:8013
```

Sprawdź plik, zanim zrestartujesz tunel:

```bash
sudo cloudflared tunnel --config /etc/cloudflared/config.yml ingress validate
sudo cloudflared tunnel --config /etc/cloudflared/config.yml ingress rule https://__HOST__
```

Pierwsze polecenie powinno wypisać `OK`, a drugie regułę z `http://127.0.0.1:8013`. Jeśli jest inaczej, popraw plik i nie restartuj tunelu.

Gdy oba się zgadzają:

```bash
sudo systemctl restart cloudflared
sudo systemctl status cloudflared --no-pager
```

Restart przerywa na kilka sekund także inne strony, które idą przez ten tunel. Gdyby coś przestało działać, przywróć kopię:

```bash
sudo cp /etc/cloudflared/config.yml.przed-bodystack /etc/cloudflared/config.yml
sudo systemctl restart cloudflared
```

### 5. Wyłącz pamięć podręczną Cloudflare dla API

Zrób to przed dodaniem rekordu DNS. Odpowiedzi API są przeznaczone tylko dla zalogowanej osoby, więc Cloudflare nie powinien ich przechowywać.

W panelu Cloudflare wybierz swoją domenę, potem **Caching** → **Cache Rules** → **Create rule**:

- **Rule name**: `BodyStack API`
- **Custom filter expression**, po kliknięciu **Edit expression**:

  ```
  (http.host eq "__HOST__" and starts_with(http.request.uri.path, "/api/"))
  ```

- **Cache eligibility**: **Bypass cache**

Zapisz przyciskiem **Deploy**.

### 6. Włącz zaporę (zalecane)

Zrób to, zanim strona będzie dostępna z internetu. Gdyby ktoś kiedyś włamał się do aplikacji, zapora nie pozwoli mu przejść z niej na serwer ani do Twojej sieci domowej. Najpierw zobacz, co się zmieni. To polecenie nic nie robi:

```bash
./firewall.sh
```

Potem włącz ją:

```bash
./firewall.sh on
```

Skrypt sprawdzi, czy aplikacja nadal odpowiada i ma dostęp do internetu, a jeśli nie, sam usunie zaporę. W tym celu aplikacja raz pobierze małą stronę z cloudflare.com. Zapora włącza się sama po restarcie serwera i po restarcie usługi `nftables`, i nie zmienia reguł innych usług. Czy działa, sprawdzisz poleceniem `./firewall.sh status`.

Jeśli skrypt powie, że brakuje programu `nft`, zainstaluj go poleceniem `sudo apt install nftables`.

Gdyby coś przestało działać, jedno polecenie cofa wszystko i usuwa zaporę w całości:

```bash
./firewall.sh off
```

### 7. Dodaj rekord DNS

Odczytaj identyfikator tunelu z linii `credentials-file:`:

```bash
sudo grep '^credentials-file:' /etc/cloudflared/config.yml
```

Linia kończy się nazwą pliku, na przykład `/etc/cloudflared/1a2b3c4d-1234-5678-9abc-1a2b3c4d5e6f.json`. Identyfikator to ta nazwa bez `.json`. Nie bierz go z linii `tunnel:`, bo tam może być nazwa tunelu, a z nią rekord DNS nie zadziała.

W panelu Cloudflare wybierz swoją domenę, potem **DNS** → **Records** → **Add record**:

- **Type**: `CNAME`
- **Name**: pełny adres `__HOST__` (panel sam skróci go do samej subdomeny)
- **Target**: `IDENTYFIKATOR.cfargotunnel.com`, z identyfikatorem tunelu
- **Proxy status**: włączone (pomarańczowa chmurka)

W **SSL/TLS** → **Edge Certificates** sprawdź też, czy włączone jest **Always Use HTTPS**. Logowanie działa tylko przez HTTPS.

### 8. Sprawdź, czy wszystko działa

```bash
./deploy.sh status
```

Powinno pojawić się `Aplikacja odpowiada poprawnie na serwerze.` i `Adres https://__HOST__ działa.` Nowy rekord DNS czasem zaczyna działać dopiero po kilku minutach.

W panelu Cloudflare sprawdź też, czy reguła `BodyStack API` z kroku 5 jest włączona.

Na koniec otwórz https://__HOST__ w przeglądarce, obejrzyj demo i zaloguj się na swoje konto.

## Nowe hasło

Gdy zapomnisz hasła albo podejrzewasz, że ktoś je zna:

```bash
./deploy.sh set-password
```

Skrypt zapyta o adres e-mail konta i dwa razy o nowe hasło. Wszystkie przeglądarki, w których konto jest zalogowane, zostaną wylogowane w ciągu kilku minut. Dane i połączenia z Fitatu oraz Suunto zostają.

Jeśli przy logowaniu zobaczysz, że prób było za dużo, poczekaj 15 minut. Konto nie jest zablokowane.

## Aktualizacja

Skopiuj nową paczkę jak w kroku 1, do katalogu z jej numerem wersji, i uruchom w nim `./deploy.sh`. Aplikacja nie działa przez chwilę, zwykle krócej niż minutę. Skrypt:

1. sprawdza paczkę i wczytuje nową wersję, gdy stara jeszcze działa,
2. zatrzymuje aplikację i robi kopię bazy danych,
3. uruchamia nową wersję i sprawdza, czy działa,
4. jeśli coś się nie uda, sam wraca do poprzedniej wersji i danych sprzed zmiany.

Po pierwszej aktualizacji do wersji 1.2.0 lub nowszej dane z zegarka muszą się raz pobrać od nowa, więc przez chwilę mogą się jeszcze wczytywać. Potem są zapisane w bazie i widać je od razu, także po kolejnych aktualizacjach.

Jeśli przerwiesz skrypt albo serwer się wyłączy, uruchom `./deploy.sh` jeszcze raz. Najpierw przywróci działającą wersję.

## Powrót do poprzedniej wersji

```bash
./deploy.sh rollback
```

Nowa wersja mogła zmienić budowę bazy danych tak, że starsza jej nie odczyta. Skrypt to sprawdza:

- **Budowa się nie zmieniła:** wraca starsza wersja, a wszystkie dane zostają.
- **Budowa się zmieniła:** trzeba przywrócić bazę z kopii zrobionej tuż przed aktualizacją, więc znika wszystko, co zapisano później: nowe konta, połączenia, pobrane posiłki, wpisane wagi i biegi z planami. Posiłki da się pobrać jeszcze raz, ale wagi i biegi trzeba wpisać od nowa. Skrypt najpierw to wyjaśni i poczeka, aż wpiszesz `TAK`. Obecną bazę też zapisze w kopii.

Wrócić można o jedną wersję. Drugie uruchomienie `rollback` nic nie zmienia.

## Gdzie co jest

| Co | Gdzie |
| --- | --- |
| Hasła do bazy i sekret Fitatu | `~/bodystack/secrets` |
| Kopie bazy sprzed zmian wersji (co najmniej 10 ostatnich) | `~/bodystack/backups` |
| Baza danych i klucze szyfrujące | wolumeny Dockera `bodystack-prod-db` i `bodystack-prod-keys` |

Nie usuwaj `~/bodystack` ani tych wolumenów. Bez pliku `secrets` aplikacja nie otworzy bazy, a bez kluczy trzeba będzie zalogować się i połączyć Fitatu oraz Suunto od nowa.

Kopie powstają tylko przy zmianie wersji i leżą na tym samym serwerze, więc nie chronią przed awarią dysku.

## Gdy coś nie działa

```bash
./deploy.sh status
sudo docker logs --tail 100 bodystack-prod-app-1
```

- **`Pool overlaps with other address space`**: sieć `172.30.13.0/27` jest zajęta. Nic nie zmieniaj ręcznie, potrzebna jest paczka z inną siecią.
- **`port is already allocated`** lub **`address already in use`**: coś innego używa portu 8013.
- **Strona Cloudflare z błędem 502**: tunel działa, ale aplikacja nie. Sprawdź `./deploy.sh status`.
- **Strona z błędem 404**: tunel nie zna adresu. Sprawdź krok 4, także to, czy nowa reguła jest przed `http_status:404`.

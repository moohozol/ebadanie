# ebadanie

Aplikacja webowa ASP.NET Core Blazor Server na .NET 11, z interfejsem opartym na Radzen.Blazor. Repo pełni rolę czystego szablonu bazowego do powielania w kolejnych projektach.

## Funkcje

- Opcjonalne logowanie członków jednej organizacji przez Microsoft Entra ID; role aplikacji pochodzą z tokenu. Dotychczasowe formularze kont lokalnych oraz zarządzanie lokalnymi użytkownikami i rolami są wyłączone.
- Istniejące tabele Identity pozostają w SQL Server; migracje są wykonywane jawnie w każdym środowisku.
- Interfejs po polsku (domyślnie), angielsku i ukraińsku. Tłumaczenia angielskie i ukraińskie są robocze.
- Logowanie Serilog do konsoli oraz ujednolicony format błędów API `Result<T>`.
- Telemetria i analityka **Azure Application Insights** (`Microsoft.ApplicationInsights.AspNetCore`): aktywowana automatycznie po ustawieniu `ApplicationInsights:ConnectionString` lub zmiennej `APPLICATIONINSIGHTS_CONNECTION_STRING` w Azure App Service (zbiera żądania HTTP, zależności SQL/HTTP, wyjątki oraz odsłony stron przez `JavaScriptSnippet` w `Components/App.razor`).
- Eksport arkuszy Excel przez Open XML SDK oraz raportów MindColors do PDF w języku ankiety. Raport PDF zawiera wyniki, wykres, rekomendacje oraz publiczne wezwanie do działania z linkiem i kodem QR do kwestionariusza; używa A4 pionowo z marginesami 2 cm.
- Anonimowy kwestionariusz kolorów osobowości: raport pozostaje w sesji, chyba że użytkownik zdecyduje się go zapisać. Zapisany raport można otworzyć kodem dostępu lub kodem QR przez rok.
- Cechy można układać przez przeciąganie na wybraną pozycję lub przyciskami strzałek; po przesunięciu fokus pozostaje przy tej samej cesze. Kolejność wyznacza punkty od 4 do 1.
- Wejście przez link zaproszenia pomija startowe okno kalendarza bez zużywania jego dziennego limitu (w Development: limitu sesji); przy zwykłym wejściu okno działa jak dotychczas. Przycisk opisu metody w kwestionariuszu jest tymczasowo ukryty, a strona opisu pozostaje dostępna w nawigacji.
- Wersja aplikacji widoczna w stopce menu bocznego jest pobierana z wersji zestawu ustawionej we właściwości `Version` pliku projektu.
- Menu grupuje „Kolory umysłu” pod „Kwestionariuszami”, a „Komunikację” pod „Ćwiczeniami i warsztatami”. Wszystkie rozwijalne grupy menu są domyślnie zwinięte. Materiały komunikacji są dostępne po polsku, angielsku i ukraińsku i obejmują landing, cele, program, podręcznik, ćwiczenia oraz „Kup szkolenie” z informacją o bezpłatnych materiałach i płatnych usługach.
- Moduł **Ocena 180/270/360** (`Features/Eval360`) w trybie demo: publicznie dostępny w menu głównym (z rozdzieleniem na **Panel administratora** oraz **Respondent kwestionariusza**) oraz na kafelku strony startowej, z spójnym układem Hero i przezroczystymi grafikami na wszystkich podstronach, izolowaną bazą SQLite `:memory:` per sesja zasilaną z plików JSON (bez zapisu danych testowych w bazie produkcyjnej) oraz pełną lokalizacją interfejsu wszystkich stron modułu (`pl`, `en`, `uk`) w plikach `LocalizationResource*.resx`. Lista języków domeny jest zrównana ze stałą listą języków aplikacji (`pl`, `en`, `uk`), a obszary obejmują:
  - **Skale ocen** (`/eval360/admin/rating-scales`): dowolna długość skali oraz typ pozycji (`RatingLevelKind`: ocena standardowa, odmowa odpowiedzi, brak możliwości obserwacji; domyślnie `0` „Odmowa odpowiedzi”, `1–5` od „Nigdy nie spełnia” do „Zawsze spełnia” oraz `6` „Nie mam opinii”).
  - **Kompetencje i zachowania** (`/eval360/admin/competencies`): katalog kompetencji (`CompetencyType`: `Soft`, `Technical`, `Other`) z zagnieżdżonymi zachowaniami, profilami kompetencyjnymi działów (`CompetencyDepartments`), walidacją unikalności i ochroną przed usunięciem kompetencji mającej zachowania (domyślnie 5 kompetencji po 10 zachowań z zakresu psychologii pozytywnej w biznesie; wersja tekstowa w `docs/eval360-kompetencje-i-zachowania.txt`).
  - **Działy** (`/eval360/admin/departments`): słownik działów organizacji (CRUD) z ochroną przed usunięciem działu przypisanego do kompetencji.
  - **Relacje** (`/eval360/admin/relations`): słownik relacji oceniających (`Relation`, `RelationTranslation`) z flagami `IsBoss` i `IsSelfEsteem`, walidacją unikalności oraz zlokalizowanymi etykietami flag (`pl`, `en`, `uk`; domyślnie: *Zwierzchnik*, *Współpracownik*, *Podwładny*, *Inna relacja*, *Samoocena*).
  - **Uczestnicy oceny** (`/eval360/admin/participants`): hierarchiczna lista osób ocenianych (`AssessedParticipant`) i przypisanych oceniających (`ParticipantEvaluator`), opcjonalny adres e-mail dla wersji papierowej, pobieranie szablonu `.xlsx` z 3 przykładami oraz import z pliku Excel z walidacją i pomijaniem duplikatów (domyślnie 5 osób i 15 przypisań).
  - **Zaproszenia i portal respondenta** (`/eval360/admin/invitations`, `/eval360/surveys/{AccessCode}`): unikalne kody dostępu per oceniający, statystyki postępu i kolumna realizacji, podgląd i symulacja wysyłki pojedynczych oraz zbiorczych zaproszeń e-mail (w `pl`, `en`, `uk` z prefiksem przypomnienia przy ponownej wysyłce), zbiorcze uzupełnianie nieukończonych ankiet danymi testowymi, pobieranie anonimowej ankiety papierowej PDF w wybranym języku (`PaperSurveyPdfService`) oraz publiczny widok zbioru ankiet respondenta z formularzem oceny dopasowanym do profilu kompetencyjnego działu, zapisem szkicu, polami jakościowymi (*Silne strony*, *Obszary rozwojowe*), losowym wypełnianiem (oceny `3–5` i teksty jakościowe) oraz możliwością wyczyszczenia ukończonego wyniku.
  - **Raporty** (`/eval360/admin/reports`): wybór jednej lub wielu osób z przypisaną samooceną (sortowanie po dziale, nazwisku i imieniu), generowanie raportu indywidualnego lub zagregowanego raportu grupowego z porównaniem *Średniej otoczenia* (bez samooceny) i *Samooceny*, wykresem pozycji percepcyjnych, wynikami kompetencji/zachowań (*Otoczenie/Zwierzchnik* vs *Samoocena*), anonimowymi alfabetycznymi ramkami jakościowymi oraz eksportem do PDF w wybranym języku (`ReportPdfService`, `pl`/`en`/`uk`), z wykluczeniem odmów i braku obserwacji ze średnich.
- Paleta MindColors jest dostępna w szablonie jako zmienne CSS `--app-palette-red`, `--app-palette-blue`, `--app-palette-yellow` i `--app-palette-green`, zgodne z kolorami słupków PDF. Są to kolory dekoracyjne, niezależne od kolorów stanów; tekst i elementy interaktywne wymagają dobrania kontrastujących kolorów.

## Dokumenty projektu

Aktualne instrukcje dodatkowe, w tym wdrażanie Azure i konfiguracja poczty, znajdują się w [indeksie dokumentów](docs/dokumenty/README.md).

## TODO

- Uzupełnić opis celów kwestionariusza: jasno wyjaśnić, że nie jest on standaryzowanym narzędziem psychometrycznym i nie aspiruje do tego, by nim zostać. Jego rolą jest wspieranie komunikacji, zwiększanie świadomości różnic w ludzkich postawach oraz pomaganie ludziom pełniej rozumieć siebie i innych.
- Przy następnym dużym refaktorze ujednolicić nazwę klucza raportów na `EbadanieStorage__EncryptionKey` w kodzie, konfiguracji Azure i dokumentacji. Zachować tę samą referencję i wartość sekretu, bez rotacji klucza.

## Start nowego projektu z tego szablonu

1. Utwórz nowe repozytorium na bazie `ebadanie` (*Use this template* na GitHubie lub klon bez historii poprzednich zmian i podpięcie nowego `origin`).
2. Zmień nazwę solucji, pliku `.csproj` oraz głównej przestrzeni nazw (`Ebadanie` $\rightarrow$ nazwa nowego projektu). Nazwy w `Features/MindColors` dotyczą odrębnego modułu i zmieniaj je tylko wtedy, gdy zmieniasz nazwę tego modułu.
3. Zaktualizuj konfigurację wspólnego połączenia SQL Server (`ConnectionStrings:Ebadanie`, ustawiane poza repozytorium) oraz wymagane sekrety raportów i Entra.
4. Jeśli zmieniasz schemat bazy danych, wygeneruj nową migrację EF Core.
5. Dodaj pierwszy dedykowany pion funkcjonalny w `Features/[NazwaModulu]/` oraz opisz domenę nowego projektu w tym pliku `README.md` (i opcjonalnie w `.github/copilot-instructions.md`).

## Architektura

Kod backendu jest organizowany według **Vertical Slice Architecture**: każdy obszar funkcjonalny trzyma swoje endpointy, logikę oraz powiązaną walidację razem w katalogu `Features/`.

- Przykładowo `Features/Identity/Users` zawiera endpointy i walidator użytkownika, a `Features/Identity/Roles` endpointy i walidator ról.
- Logika kwestionariusza znajduje się w `Features/MindColors`; każdy `mindcolors.<lang>.json` rozdziela językowo niezależną definicję ankiety (identyfikatory wierszy i cech oraz przypisania kolorów) od treści (teksty cech, opisy rekomendacji, nazwy i historie kolorów, cytaty i teksty interfejsu). Pliki pozostają edytowalnym źródłem treści, a cache współdzielony w procesie unika wielokrotnego odczytu.
- Strony i komponenty materiałów komunikacyjnych znajdują się w pionowym wycinku `Features/InterpersonalCommunication`; treść PL/EN/UK jest przechowywana w `Data/communication.<lang>.json`, sześć zoptymalizowanych ilustracji Hero w `wwwroot/images/communication-*.webp`, a przezroczyste miniatury w `wwwroot/images/exercise-*.webp` i `wwwroot/images/pricing-icon.webp`, bez dodatkowych zależności. Dawny adres `/pricing` przekierowuje do `/purchase`.
- Komponenty kwestionariusza i ich style znajdują się w tym samym katalogu. Główne adresy to `/mindcolors`, `/mindcolors/introduction`, `/mindcolors/report` i `/mindcolors/report/open`; odpowiedniki zaczynające się od `/survey` również pozostają dostępne.
- SQL Server, EF Core, migracje, szyfrowanie i zapis raportów znajdują się w `Features/MindColors/Infrastructure`; nie zawierają logiki punktacji ani wyboru rekomendacji.
- Kod globalny aplikacji używa przestrzeni nazw `Ebadanie.*`; `Ebadanie.Features.MindColors` jest odrębnym pionowym wycinkiem kwestionariusza. Nazwy tras publicznych i ustawień kompatybilnych wstecznie pozostają bez zmian.
- Polskie opisy cech dla ocen 4 i 3 pochodzą z arkusza „Opis”; tłumaczenia angielskie i ukraińskie są robocze. Dane i tłumaczenia stron MindColors są ładowane wyłącznie z JSON, bez tabel ani zapytań do bazy treści. `.resx` pozostaje źródłem tekstów pozostałej części aplikacji.
- Pozostałe obszary to `Account`, `Culture`, `Eval360`, `Exports`, `Reports` i `Uploads`.
- Moduł `Features/Eval360` jest projektowany jako przenośny pion funkcjonalny (kod i symbole w języku angielskim, domyślny interfejs po polsku): korzysta z abstrakcji `IEval360UserContext` (niezależnej od Entra ID lub logowania formularzowego), własnego kontekstu `Eval360DbContext` (schemat `Eval360` dla SQL Server lub izolowana sesyjna baza SQLite `:memory:` w trybie demo) oraz seedów JSON w `Features/Eval360/SeedData/`.
- Nowe funkcjonalności biznesowe dodawaj jako osobne podfoldery w `Features/` zamiast rozbudowywać generyczne warstwy serwisów/repozytoriów.
- Strony publiczne i kwestionariusz są anonimowe; planowanie badań i dostęp do powiązanych ukończonych raportów wymagają aktywnej sesji członka organizacji.
- Nieoczekiwane błędy interfejsu i żądań HTTP są logowane, a użytkownik widzi ogólny komunikat bez danych technicznych; nieoczekiwane błędy interakcji Blazor zastępują menu ekranem błędu. Błąd startu bazy przed uruchomieniem serwera jest dostępny wyłącznie w logach procesu, ponieważ aplikacja nie nasłuchuje jeszcze żądań. Błędy po rozpoczęciu odpowiedzi HTTP nie mogą zmienić jej statusu.
- Modele, konteksty EF Core, lokalizacja i infrastruktura pozostają współdzielonymi elementami aplikacji. Lokalne endpointy kont i OData użytkowników oraz ról nie są dostępne.

## Wymagania

- .NET SDK 11.0
- Dostęp do NuGet podczas pierwszego przywracania pakietów
- Na Windows: SQL Server Express LocalDB z instancją `MSSQLLocalDB`

## Uruchomienie

W katalogu z plikiem `.csproj` wykonaj:

```powershell
dotnet restore
dotnet build
dotnet run --project .\ebadanie.csproj
```

Testy: `dotnet test .\tests\ebadanie.Tests\ebadanie.Tests.csproj` oraz `node --test .\tests\ebadanie.Tests\*.test.cjs` (wymaga Node.js; testy schowka i okna powitalnego).

W środowisku Development oraz dla zalogowanych użytkowników w pozostałych środowiskach dostępne są skróty do potwierdzenia wszystkich zestawów i wygenerowania losowych odpowiedzi. Dla publicznej ankiety generator otwiera raport bez automatycznego zapisu; ankieta z zaproszenia zapisuje raport po ukończeniu. Skróty nie wymagają roli aplikacji.

Zapisany raport można otworzyć kodem dostępu, skopiowanym linkiem z tej witryny lub kodem QR. Kod, link i QR zapewniają dostęp do raportu każdemu, kto je posiada, dlatego należy przechowywać je bezpiecznie.

## Konfiguracja

Ustawienia aplikacji znajdują się w `appsettings.json`, `appsettings.Development.json` oraz `application.json`. Treści i ustawienia stron MindColors są przechowywane w plikach JSON.

| Ustawienie | Zastosowanie |
|---|---|
| `Database:Provider`, `ConnectionStrings:Ebadanie` | Aplikacja używa wyłącznie SQL Server. Identity, dane aplikacji i raporty korzystają ze wspólnego połączenia. W Development jest to baza LocalDB `EbadanieLocal`; pozostałe środowiska muszą skonfigurować własne połączenie. |
| `Database:AutoMigrate` | Automatyczne migracje są wyłączone we wszystkich środowiskach. Ustawienie `true` blokuje start lub operację przed dostępem do bazy; zmiany schematu wymagają osobno przygotowanej i przejrzanej procedury. |
| `Database:ResetOnStartup` | Reset przy starcie jest wyłączony we wszystkich środowiskach. Ustawienie `true` blokuje start aplikacji; nie ma zdalnej ani lokalnej ścieżki resetu. |
| `EbadanieStorage:EncryptionKey` | Stały, tajny klucz Base64 o długości 32 bajtów, skonfigurowany poza repozytorium. Obsługiwana jest też starsza nazwa `ReportStorage:EncryptionKey`. Jego utrata lub zastąpienie uniemożliwia odczyt zapisanych raportów. |
| `ReportStorage:PublicBaseUrl` | Publiczny bazowy adres HTTPS zakończony `/`, wymagany poza Development przed zapisem raportu oraz do tworzenia linku i QR; w Development domyślnie bieżący adres aplikacji. |
| `AzureAd:TenantId`, `AzureAd:ClientId`, `AzureAd:ClientSecret` | Identyfikatory jednej dzierżawy i osobnej rejestracji logowania oraz jej sekret, przechowywany poza repozytorium. Bez kompletnej konfiguracji strony publiczne działają, a próba logowania zwraca 503. |
| `DataProtection:KeyVaultKeyUri` | Poza Development wymagany bezwersyjny URI klucza Key Vault do szyfrowania kluczy Data Protection. Brak lub błąd konfiguracji uniemożliwia start całej aplikacji. |
| `ContactSmtp:TenantId`, `ContactSmtp:ClientId`, `ContactSmtp:ManagedIdentityClientId`, `ContactSmtp:Mailbox` | Poczta kontaktowa i zaproszenia: identyfikatory dzierżawy, aplikacji Entra i przypisanej tożsamości zarządzanej oraz główny adres skrzynki nadawczej Exchange Online. Brak lub błąd konfiguracji uniemożliwia wysyłkę. |
| `Serilog` | Poziomy logowania, wzbogacanie kontekstem i wyjście do konsoli. |

Linki zaproszeń są wysyłane z adresem `https://ebadanie.com`, niezależnie od hosta żądania i `ReportStorage:PublicBaseUrl`; w Development na `localhost` używany jest lokalny adres aplikacji.

Ukończone zaproszenie można ponownie wysłać po potwierdzeniu korekty. Dotychczasowy raport pozostaje dostępny do ukończenia nowej ankiety; następnie przypisanie wskazuje nowy raport, a poprzedni jest przechowywany do upływu swojego okresu retencji.

Nowe klucze tłumaczeń interfejsu pozostałych części aplikacji dodawaj do `LocalizationResource.resx` (angielski), `LocalizationResource.pl.resx` (polski) i `LocalizationResource.uk.resx` (ukraiński). Cała treść stron MindColors należy do ich JSON. Teksty wbudowanych kontrolek Radzen znajdują się w `ApplicationRadzenLocalizer.cs`.

### Logowanie Microsoft Entra

Utwórz **oddzielną** rejestrację aplikacji webowej w jednej dzierżawie organizacji, inną niż rejestracje dla GitHub Actions i poczty. W ustawieniach tokenów dodaj opcjonalne żądanie `acct` do **ID token**: tylko `acct=0` oraz `tid` zgodne ze skonfigurowaną dzierżawą pozwalają na logowanie; goście (`acct=1`) i tokeny bez tego żądania są odrzucane. Single tenant sam w sobie nie wyklucza gości B2B. Role aplikacji i ich przypisania definiuje administrator Entra po ustaleniu uprawnień; nie są potrzebne uprawnienia Microsoft Graph. Aplikacja używa kodu autoryzacji i PKCE, weryfikuje podpis, wystawcę oraz odbiorcę, a tokenów nie zapisuje w cookie.

Dodaj jako **Web redirect URI** dokładne adresy używanych profili:

- `https://localhost:5001/signin-oidc` (profil projektu);
- `https://localhost:44395/signin-oidc` (IIS Express, jeśli używany);
- `https://ebadanie-gmhzbhdkambfg5a9.polandcentral-01.azurewebsites.net/signin-oidc` (tymczasowy App Service);
- `https://ebadanie.com/signin-oidc` (domena kanoniczna);
- `https://www.ebadanie.com/signin-oidc` (dla logowań rozpoczętych przed przekierowaniem `www`).

W tej samej platformie Web dodaj także odpowiadający każdemu używanemu adresowi URI wylogowania `/signout-callback-oidc` (np. `https://localhost:5001/signout-callback-oidc` i `https://ebadanie.com/signout-callback-oidc`); Entra wymaga zarejestrowania adresu powrotu po wylogowaniu.

Od wersji 1.0.9 anonimowe wejścia na `www.ebadanie.com` są przekierowywane na `https://ebadanie.com`, z zachowaniem ścieżki, parametrów i metody HTTP. Przeglądarki zachowują także fragment linku raportu, który nie jest wysyłany do serwera; inne klienty HTTP mogą zachować się inaczej. Rozpoczęte wcześniej logowanie i istniejące uwierzytelnione sesje pozostają na `www` do wylogowania lub wygaśnięcia, bez przedłużania sesji; nowe logowanie odbywa się na adresie kanonicznym. Nie usuwaj URI callbacków `www`, dopóki takie logowania i sesje mogą trwać. Lokalny host i adres App Service nie są przekierowywane.

Wybór języka jest zapisany osobno dla każdego hosta. Po pierwszym przejściu z `www` na domenę kanoniczną może być potrzebne ponowne wybranie języka; bez wyboru aplikacja korzysta z preferencji przeglądarki, a jeśli żadna nie pasuje, z polskiego. Cookie uwierzytelnienia nie jest współdzielone między hostami.

Lokalnie ustaw `AzureAd:TenantId`, `AzureAd:ClientId` i `AzureAd:ClientSecret` w User Secrets; w Azure odpowiednio `AzureAd__TenantId`, `AzureAd__ClientId` i `AzureAd__ClientSecret`, najlepiej jako referencję Key Vault dla sekretu. Nie wklejaj sekretu do repozytorium, logów ani czatu; zarządzaj jego wygaśnięciem i wymianą. Sama rejestracja lub zakup domeny nie oznacza, że binding domeny i certyfikat są skonfigurowane.

Sesja cookie trwa maksymalnie godzinę bez automatycznego przedłużania; aktywne obwody Blazor sprawdzają jej wygaśnięcie co minutę. Zmiana roli lub członkostwa w Entra nie unieważnia sesji natychmiast. Wylogowanie usuwa cookie w przeglądarce; przechwycone wcześniej cookie może działać do końca ważności. Syntetyczne testy nie zastępują logowania na rzeczywistym tenancie po konfiguracji.

### Klucze Data Protection

Od wersji 1.0.6 poza Development aplikacja używa katalogu `/home/ASP.NET/ebadanie-auth-keys` poza `wwwroot` oraz stałej nazwy `ebadanie`. Pliki key ring są szyfrowane osobnym kluczem Key Vault z użyciem **systemowej** managed identity. W App Service ustaw `DataProtection__KeyVaultKeyUri` na bezwersyjny adres w postaci `https://<vault>.vault.azure.net/keys/ebadanie-dataprotection` (bez parametrów i wersji). Systemowa tożsamość potrzebuje praw do tego klucza, w tym odczytu, wrap i unwrap; wystarcza przypisana na zakres klucza rola Key Vault Crypto User. To inny klucz niż `ReportStorage__EncryptionKey`, sekret Entra i certyfikaty TLS.

Przy starcie kod sprawdza zapisywalność katalogu przez proces aplikacji, szyfrowanie zapisanych kluczy wskazanym kluczem Key Vault i możliwość ich odszyfrowania. Brak konfiguracji, dostępnego katalogu lub dostępu do Key Vault zatrzymuje start całej aplikacji, także stron publicznych. Development zachowuje domyślne zachowanie platformy i nie wymaga Azure. Katalog musi być dostępny wyłącznie dla zaufanego procesu i administratorów: samo szyfrowanie nie zabezpiecza przed podmianą key ring przez osobę z prawem zapisu.

Uruchomienie produkcyjnej wersji 1.0.8 potwierdziło przejście kontroli zapisu przez proces .NET i dostępu do Key Vault. Trwałość utworzonego key ring po kolejnym restarcie nie została jeszcze potwierdzona; sama powłoka root z prawem zapisu tego nie dowodzi. Wiele instancji wymaga tego samego trwałego, współdzielonego katalogu i klucza Key Vault. Zmiana katalogu unieważni wcześniejsze cookies, stan OIDC i tokeny formularzy, ale nie zapisane raporty. Zachowuj bezpieczną kopię key ring i stare wersje klucza Key Vault potrzebne do odszyfrowania istniejących plików; utrata któregokolwiek może przerwać logowanie i odzyskiwanie sesji. Koszt obejmuje operacje Key Vault i istniejący App Service, bez nowego Storage Account; sprawdź bieżący cennik. Instrukcja kontroli po osobno uzgodnionym wdrożeniu znajduje się w [dokumentacji Azure](docs/dokumenty/azure-deployment.md#klucze-data-protection).

[Opcjonalne żądania tokenu](https://learn.microsoft.com/en-us/entra/identity-platform/optional-claims-reference) · [Role aplikacji](https://learn.microsoft.com/en-us/entra/identity-platform/howto-add-app-roles-in-apps) · [Data Protection w Azure](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview).

### Treść stron MindColors

Pliki `Features/MindColors/Data/mindcolors.pl.json`, `mindcolors.en.json` i `mindcolors.uk.json` zawierają pełny, niezależny zestaw danych i tekstów każdej strony: wiersze i cechy, opisy rekomendacji, nazwy i portrety kolorów, cytaty, etykiety, komunikaty, tłumaczenia oraz `ShuffleOrder`. Nowy język dodaje się przez utworzenie `mindcolors.<kod>.json` z tym samym układem, znormalizowanym kodem języka, kompletnymi tłumaczeniami, wszystkimi 15 wierszami i opisami obu wag dla każdej cechy.

`MindColorsPageContentProvider` jest singletonem aplikacji i współdzieli w procesie niezmienny cache definicji oraz treści, osobny dla każdego języka. Pierwsze żądanie danego języka czyta i waliduje jego JSON; równoległe sesje korzystają z jednego ładowania, a kolejne używają pamięci. Cache nie zawiera odpowiedzi, wyników ani stanu użytkownika i nie jest współdzielony pomiędzy serwerami. Wymaga restartu procesu, aby wczytać zmienione pliki.

## Wersjonowanie

Zwiększaj właściwość `Version` w `ebadanie.csproj` i dodawaj wpis dla tej wersji w `CHANGELOG.md`. Stopka menu bocznego pobiera numer z wersji zestawu, więc nie wymaga ręcznej synchronizacji.

### Planowanie badań w Visual Studio i LocalDB

Otwórz `ebadanie.csproj` w Visual Studio, wybierz profil **ebadanie.PlanningLocal** i uruchom projekt. Profil używa rzeczywistej aplikacji, logowania Entra i nadawcy SMTP, a nie fikcyjnego konta ani poczty; kieruje na `https://localhost:5001/mindcolors/planning` i ustawia bazę `(localdb)\MSSQLLocalDB`, `EbadaniePlanningLocal`. Inne profile nie mają tego ustawienia. Przed uruchomieniem sprawdź, czy `application.json` nie nadpisuje `ConnectionStrings:Ebadanie` ani ustawień `Database` (w repozytorium jest pusty); plik jest wczytywany po zmiennych środowiskowych. Nie wskazuj produkcyjnej bazy ani produkcyjnych sekretów.

Schemat nowej, nieistniejącej lokalnie bazy przygotuj **jawnie**, w PowerShell w katalogu projektu. Wymaga SQL Server LocalDB, `sqlcmd` oraz narzędzia `dotnet ef` zgodnego z wersją projektu. Jeżeli baza już istnieje, poniższa kontrola przerywa operację — nie usuwaj jej i nie uruchamiaj migracji ponownie bez ustalenia, jakie dane zawiera. W przygotowanym środowisku, w którym migracje już wykonano, przejdź bezpośrednio do uruchomienia projektu.

```powershell
$exists = (sqlcmd -S '(localdb)\MSSQLLocalDB' -E -b -h -1 -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'EbadaniePlanningLocal') IS NULL THEN 'ABSENT' ELSE 'PRESENT' END;").Trim()
if ($LASTEXITCODE -ne 0 -or $exists -ne 'ABSENT') { throw 'Baza istnieje lub nie można sprawdzić jej stanu; przerwano.' }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Database__AutoMigrate = 'false'
$env:Database__ResetOnStartup = 'false'
$connection = 'Server=(localdb)\MSSQLLocalDB;Database=EbadaniePlanningLocal;Integrated Security=true;TrustServerCertificate=true'
dotnet ef database update --context ApplicationIdentityDbContext --connection $connection
if ($LASTEXITCODE -ne 0) { throw 'Migracja Identity nie powiodła się.' }
dotnet ef database update --context ReportStorageContext --connection $connection
if ($LASTEXITCODE -ne 0) { throw 'Migracja MindColors nie powiodła się.' }
dotnet run --project .\ebadanie.csproj --launch-profile ebadanie.PlanningLocal
```

W razie potrzeby zaufaj lokalnemu certyfikatowi HTTPS za pomocą `dotnet dev-certs https --trust`. Do logowania wymagane są lokalnie skonfigurowane `AzureAd` oraz dopuszczony adres `https://localhost:5001/signin-oidc`. Do zapisu raportów wymagany jest trwały klucz opisany poniżej; istniejącego klucza nie należy zmieniać ani generować ponownie. Ponowne wysyłanie zaproszeń wymaga także zachowania lokalnych kluczy ASP.NET Data Protection.

Do rzeczywistej wysyłki wymagane są ustawienia `ContactSmtp` oraz dostępna przypisana tożsamość zarządzana Exchange. Samo ustawienie profilu nie zapewnia jej na lokalnym Windows; w takim przypadku wysyłka zgłosi błąd. Nie kieruj testowych wiadomości do rzeczywistych respondentów bez odpowiedniej konfiguracji i zgody.

W SSMS wybierz **Windows Authentication**, serwer `(localdb)\MSSQLLocalDB`, a następnie bazę `EbadaniePlanningLocal`. W **Tables** znajdują się m.in. `MindColors.PlannedSurveys`, `MindColors.Reports`, tabele `dbo.AspNet*` i `dbo.__EFMigrationsHistory`. Metadane kolumn można obejrzeć bez odczytu danych:

```sql
SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'MindColors'
ORDER BY TABLE_NAME, ORDINAL_POSITION;
```

Migracja `20261204070000_CreatePlannedSurveys` dodaje tylko tabelę planowania oraz indeksy i relację do istniejącej tabeli raportów. Jej `Down` **usuwa całą tabelę planowania i jej dane**: nie stosuj rollbacku na bazie z rzeczywistymi wpisami. Test Up/Down/Up wykonuje się wyłącznie na nowej, izolowanej bazie testowej. Migracja produkcyjna wymaga osobnego przeglądu, kopii zapasowej i akceptacji; nie jest wykonywana przy starcie.

### Lokalne zapisywanie raportów

Przy starcie aplikacja nie resetuje, nie tworzy ani nie migruje bazy, także w Development. Schemat przygotowuje się wyłącznie jawną, sprawdzoną procedurą. Treść MindColors jest wczytywana z JSON do pamięci procesu. Publiczny raport zapisuje się po wyborze użytkownika; ukończenie ankiety z zaproszenia zapisuje go po uprzedniej informacji o udostępnieniu. Instrukcja odizolowanego uruchomienia planowania i przeglądu bazy znajduje się powyżej. Jeśli masz już lokalny klucz `ReportStorage:EncryptionKey`, możesz przenieść go bez wyświetlania ani generowania nowej wartości, wykonując poniższy skrypt w PowerShell:

```powershell
$secretFile = Join-Path $env:APPDATA 'Microsoft\UserSecrets\ebadanie-local-reports\secrets.json'
if (-not (Test-Path -LiteralPath $secretFile)) { throw 'Nie znaleziono pliku lokalnych User Secrets.' }
$secrets = Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
$oldName = 'ReportStorage:EncryptionKey'
$newName = 'EbadanieStorage:EncryptionKey'
$oldProperty = $secrets.PSObject.Properties[$oldName]
$newProperty = $secrets.PSObject.Properties[$newName]
if ($null -eq $oldProperty -and $null -eq $newProperty) { throw 'Nie znaleziono istniejącego klucza raportów.' }
if ($null -ne $oldProperty) {
    $keyBytes = [Convert]::FromBase64String([string]$oldProperty.Value)
    if ($keyBytes.Length -ne 32) { throw 'Istniejący klucz nie ma wymaganej długości; plik nie został zmieniony.' }
    if ($null -ne $newProperty -and [string]$newProperty.Value -cne [string]$oldProperty.Value) {
        throw 'Istniejący klucz pod nową nazwą ma inną wartość; plik nie został zmieniony.'
    }
    if ($null -eq $newProperty) {
        $secrets | Add-Member -MemberType NoteProperty -Name $newName -Value $oldProperty.Value
    }
    $secrets.PSObject.Properties.Remove($oldName)
} else {
    $keyBytes = [Convert]::FromBase64String([string]$newProperty.Value)
    if ($keyBytes.Length -ne 32) { throw 'Klucz pod nową nazwą nie ma wymaganej długości; plik nie został zmieniony.' }
}
$secretDirectory = Split-Path -Parent $secretFile
$tempFile = Join-Path $secretDirectory ([IO.Path]::GetRandomFileName())
$backupFile = Join-Path $secretDirectory ([IO.Path]::GetRandomFileName())
try {
    [IO.File]::WriteAllText($tempFile, (ConvertTo-Json -InputObject $secrets), [Text.UTF8Encoding]::new($false))
    [IO.File]::Replace($tempFile, $secretFile, $backupFile)
    Remove-Item -LiteralPath $backupFile -Force
} finally {
    if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile -Force }
    if (Test-Path -LiteralPath $backupFile) { Remove-Item -LiteralPath $backupFile -Force }
}
Write-Output 'Klucz przeniesiono bez ujawniania jego wartości.'
```

Skrypt zachowuje pozostałe wpisy User Secrets i bezpiecznie zastępuje plik tymczasowy; nie pokazuje ani nie zapisuje klucza w historii poleceń. Kod nadal tymczasowo akceptuje starą nazwę, jeśli nowa nie istnieje; jeśli obie są skonfigurowane, ich wartości muszą być identyczne. Dla nowej instalacji bez istniejących raportów wygeneruj **raz** klucz i zachowaj go w User Secrets:

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
dotnet user-secrets set "EbadanieStorage:EncryptionKey" ([Convert]::ToBase64String($bytes))
```

User Secrets nie szyfruje danych i służy wyłącznie do lokalnego programowania. Nie uruchamiaj tego polecenia ponownie dla istniejących raportów. Odpowiedzi, wynik i treść rekomendacji są szyfrowane AES-GCM; w bazie przechowywany jest skrót losowego kodu, a nie sam kod. Kod i QR dają dostęp każdemu, kto je posiada. Raport przestaje być dostępny po roku; wygasłe rekordy są usuwane przy kolejnym zapisie lub przez codzienne zadanie retencji, więc fizyczne usunięcie może nastąpić później. Kopie zapasowe również wymagają odrębnej polityki retencji.

W Azure skonfiguruj wspólne połączenie do trwałej bazy SQL Server i stabilny klucz raportów zabezpieczony np. odwołaniem do Azure Key Vault. Ogranicz dostęp do bazy, klucza oraz kopii; przed wdrożeniem sprawdź migracje, uprawnienia, odzyskiwanie i koszty. Ustawienia App Service nie są zmieniane przez workflow wdrożeniowy.

### Przygotowanie Azure SQL i klucza raportów

Poniższa procedura opisuje również historyczne uprawnienia lokalnego Identity. Od wersji 1.0.5 lokalne logowanie i zarządzanie kontami są wyłączone; przed nadaniem lub usunięciem jakichkolwiek uprawnień zweryfikuj aktualne użycie oraz uzgodnij osobną procedurę. Nie zmieniaj uprawnień istniejącej bazy automatycznie.

Poniższa procedura dotyczy nowej bazy `ebadanie`, współdzielonej przez Identity i raporty, także jeśli wykonano już w niej pierwsze migracje i istnieje `dbo.Reports`. Nie przenosi użytkowników ani ról z dotychczasowej bazy. Przed migracją sprawdź istniejący schemat, historię migracji i kopię zapasową. Przeniesienie tabeli wymaga skoordynowania z wdrożeniem: stara wersja aplikacji korzysta z `dbo.Reports`, nowa z `MindColors.Reports`, więc w czasie przejścia zapis i odczyt raportów mogą być niedostępne. Ustawienia App Service mogą spowodować restart; nie zmieniaj ich ani nie wdrażaj przed uzgodnieniem terminu.

1. Sprawdź, czy SQL Server ma administratora Microsoft Entra, system-assigned managed identity aplikacji ma użytkownika w bazie oraz App Service ma dostęp sieciowy do serwera SQL. Preferuj prywatne połączenie lub ograniczone reguły sieciowe zamiast szerokiego dostępu dla usług Azure. Zweryfikuj koszty i dostępność sieci przed zmianami.
2. Na komputerze deweloperskim, z tej samej wersji kodu, wygeneruj skrypty SQL Server. Wymagane są .NET SDK i zgodne narzędzie `dotnet-ef` w wersji 11; skrypty nie łączą się z bazą. Uruchom poniższe polecenia w osobnym oknie PowerShell i zamknij je po wygenerowaniu skryptów, aby zmienne nie pozostały w późniejszych uruchomieniach. **Nie ustawiaj produkcyjnych danych połączenia w tym kroku.**

   ```powershell
   $env:ASPNETCORE_ENVIRONMENT = 'Development'
   $env:Database__Provider = 'SqlServer'
   $env:ConnectionStrings__Ebadanie = 'Server=(localdb)\MSSQLLocalDB;Database=EbadanieLocal;Integrated Security=true;TrustServerCertificate=true'
   dotnet ef migrations script --configuration Release --context ApplicationIdentityDbContext --idempotent --output "$env:TEMP\ebadanie-identity.sql"
   if ($LASTEXITCODE -ne 0) { throw 'Nie udało się wygenerować migracji Identity.' }
   dotnet ef migrations script --configuration Release --context ReportStorageContext --idempotent --output "$env:TEMP\ebadanie-reports.sql"
   if ($LASTEXITCODE -ne 0) { throw 'Nie udało się wygenerować migracji raportów.' }
   ```

3. Administrator bazy przegląda skrypty i wykonuje je kolejno: Identity i raporty, na właściwej bazie `ebadanie`. Użyj narzędzia obsługującego `GO` (SSMS lub `sqlcmd -I -b`); `-I` włącza `QUOTED_IDENTIFIER`, wymagane dla indeksów filtrowanych. Konteksty używają `dbo.__EFMigrationsHistory` i różnych identyfikatorów migracji. Sprawdź, że historia zawiera `00000000000000_CreateIdentitySchema`, `20261201000000_CreateReportStorage` i `20261201180000_MoveReportsToMindColorsSchema`, oraz że istnieją `MindColors.Reports` i siedem tabel `dbo.AspNet*`. Nowa migracja raportów przenosi istniejącą tabelę wraz z danymi i indeksami; nie zmieniaj wcześniejszej historii ani nie usuwaj tabeli. Treści ankiety nie wymagają schematu ani seedowania w bazie. Skrypty można ponownie wykonać, ale idempotentność nie naprawia ręcznie zmienionego lub niekompletnego schematu. Zmiany schematu wykonuje odrębna tożsamość administracyjna, nie aplikacja.
4. Administrator nadaje istniejącemu użytkownikowi managed identity aplikacji wymagane uprawnienia w bazie `ebadanie`. **Przeniesienie obiektu między schematami usuwa jego jawne uprawnienia**: nawet jeśli przyznano je wcześniej dla `dbo.Reports`, trzeba nadać je ponownie dla `MindColors.Reports`. Zastąp `[APP_IDENTITY]` dokładną nazwą utworzonego użytkownika bazy, nie nazwą serwera ani kluczem. Nie nadawaj aplikacji `db_owner`, `db_ddladmin` ani dostępu do całej bazy. Przy kolejnych migracjach przejrzyj nowe wymagane uprawnienia.

   ```sql
   GRANT SELECT, INSERT, DELETE ON OBJECT::MindColors.Reports TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetUsers TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetRoles TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetUserClaims TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetUserLogins TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetUserRoles TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetUserTokens TO [APP_IDENTITY];
   GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.AspNetRoleClaims TO [APP_IDENTITY];
   ```

5. **Tylko dla nowej instalacji bez zapisanych raportów** utwórz odrębny trwały sekret w Azure Key Vault: 32 kryptograficznie losowe bajty zakodowane Base64. Dla istniejącej instalacji zachowaj dotychczasowy sekret. Nowy klucz wygeneruj raz bez wysyłania do czatu, logów ani repozytorium. TDE szyfruje bazę w spoczynku, lecz nie zastępuje tego klucza aplikacyjnego. Zapewnij możliwość odtworzenia sekretu i ogranicz dostęp administratorów. Utrata lub zmiana klucza uniemożliwi odczyt starych raportów; aktualny kod nie obsługuje rotacji ani wielu kluczy. Nadaj managed identity dostęp do odczytu tego sekretu, np. `Key Vault Secrets User` na zakresie sekretu przy modelu RBAC, i zapewnij dostęp sieciowy. Referencję przypnij do konkretnej wersji sekretu, by przypadkowo nie przełączyć klucza. Rozważ osobne vaulty dla środowisk.
6. Dopiero przy uzgodnionym wdrożeniu ustaw w **produkcyjnym** App Service wartości poniżej. Przykład nie zawiera hasła; `User ID` pomiń dla system-assigned identity. Serwer zastąp rzeczywistą nazwą FQDN. Aplikacja używa SqlClient z rozszerzeniem Azure; poprawność managed identity i połączenia musi zostać sprawdzona w rzeczywistym środowisku Azure. Reset pozostaw wyłączony w produkcji.

   ```text
   ASPNETCORE_ENVIRONMENT = Production
   Database__Provider = SqlServer
   Database__AutoMigrate = false
   Database__ResetOnStartup = false
   ConnectionStrings__Ebadanie = Server=tcp:<serwer>.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;
   ReportStorage__EncryptionKey = @Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/<sekret>/<wersja>)
   ReportStorage__PublicBaseUrl = https://<adres-aplikacji>/
   ```

   Wartości podane jako **App settings** stosują podwójne podkreślenie. Jeśli korzystasz z sekcji Connection strings portalu, użyj nazwy `Ebadanie` i typu SQLAzure. Identity, dane aplikacji i raporty korzystają z tego samego serwera i bazy. `Database__ResetOnStartup` i `Database__AutoMigrate` muszą pozostać `false` (lub być pominięte) we wszystkich środowiskach; kod blokuje automatyczne resety i migracje niezależnie od środowiska. Zmiany schematu wymagają osobnej, przejrzanej procedury. Obecne Azure używa obsługiwanej starszej nazwy `ReportStorage__EncryptionKey` z referencją do Key Vault; pozostaje ona bez zmian do kolejnego dużego refaktoru, gdy docelowo zostanie ujednolicona na `EbadanieStorage__EncryptionKey`. Zmiana nazwy musi zachować dokładnie tę samą referencję i wartość sekretu; nie generuj ani nie rotuj klucza. Jeśli obie nazwy są ustawione, muszą mieć identyczne wartości. Workflow wdrożeniowy nie zmienia konfiguracji Azure. W Key Vault reference App Service używa domyślnie system-assigned identity; sprawdź w portalu status rozwiązania referencji bez ujawniania jej wartości. Wydziel środowiska/sloty i klucze.

7. Po wdrożeniu, przed dopuszczeniem użytkowników, sprawdź logowanie i role oraz zapis testowego raportu po zgodzie, odtworzenie kodem i QR po restarcie i błąd braku dostępu; potwierdź, że bez zgody nie powstaje rekord. Sprawdź także, czy strony MindColors ładują się z JSON i działają dla obsługiwanych języków. Zweryfikuj kopie bazy i odtworzenie również z właściwą wersją sekretu. Wygasłe raporty nie są dostępne po roku, a fizyczne usunięcie następuje przy następnym zapisie lub przez codzienne zadanie retencji; kopie wymagają osobnej polityki retencji.

Dokumentacja: [migracje EF Core](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying), [managed identity i Azure SQL](https://learn.microsoft.com/en-us/azure/app-service/tutorial-connect-msi-azure-database), [uwierzytelnianie SqlClient](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/azure-active-directory-authentication), [referencje Key Vault](https://learn.microsoft.com/en-us/azure/app-service/app-service-key-vault-references).

### Reset developerskiej bazy

Reset bazy oraz automatyczne migracje są wyłączone w kodzie we wszystkich środowiskach. Ustawienie `Database:ResetOnStartup=true` lub `Database:AutoMigrate=true` zatrzymuje start albo operację przed dostępem do bazy. Nie ma ścieżki drop/create ani seedowania przy starcie. Zmiany schematu należy przygotować jako skrypty, przejrzeć i wykonać osobną procedurą.


### Formularz kontaktowy w Azure App Service

Formularz korzysta z Exchange Online SMTP AUTH z OAuth app-only: `smtp.office365.com:587` i obowiązkowy STARTTLS. Aplikacja Entra uzyskuje token przy użyciu federacji z **user-assigned managed identity** przypisaną do App Service; nie jest używane hasło skrzynki. Konieczne są `SMTP.SendAsApp`, zgoda administratora, rejestracja service principal w Exchange i `FullAccess` do jednej wskazanej skrzynki. FullAccess jest szerszy niż sama wysyłka. Szczegóły: [Microsoft — SMTP OAuth](https://learn.microsoft.com/en-us/exchange/client-developer/legacy-protocols/how-to-authenticate-an-imap-pop-smtp-application-by-using-oauth) i [federacja tożsamości](https://learn.microsoft.com/en-us/entra/workload-id/workload-identity-federation-config-app-trust-managed-identity).

Microsoft dokumentuje oba mechanizmy; ich połączenie w tej dzierżawie wymaga jeszcze weryfikacji po konfiguracji. Nie zakładamy bezpośredniego uwierzytelnienia samej managed identity do SMTP.

W App Service ustaw `ContactSmtp__TenantId`, `ContactSmtp__ClientId`, `ContactSmtp__ManagedIdentityClientId` oraz `ContactSmtp__Mailbox` (główna skrzynka nadawcza, nie alias). Nadawcą jest `pomoc@ebadanie.com`, a wiadomości kierowane są na jej alias `pomoc@terapeutycznesos.pl`. Ustawienie SMTP AUTH dla skrzynki oraz zasady dzierżawy muszą pozwalać na tę metodę; **Security Defaults wyłączają SMTP AUTH**. Nie wyłączaj zabezpieczeń globalnych w celu obejścia blokady — skonsultuj alternatywę z administratorem. Zapis ustawień App Service może zrestartować działającą aplikację.

Sprawdź połączenie wychodzące na port 587, limity i koszty oraz po wdrożeniu wyślij wiadomość testową i sprawdź jej doręczenie. Przyjęcie przez serwer SMTP nie gwarantuje doręczenia. Konfiguracja Azure i rzeczywista wysyłka nie są potwierdzone samymi testami lokalnymi.

Formularz dopuszcza jedną próbę na adres klienta co 3 minuty oraz 30 prób na całą instancję w ciągu 10 minut. Limity obejmują także nieprawidłowe zgłoszenia i błędy wysyłki. Liczniki są w pamięci, resetują się po restarcie i nie są współdzielone między instancjami; użytkownicy korzystający z tego samego adresu IP dzielą limit. Za proxy adres klienta może pochodzić z przekazywanych nagłówków, a obecna konfiguracja nie ogranicza zaufanych proxy: wiarygodność adresu wymaga potwierdzenia dla rzeczywistej topologii Azure i sposobu obsługi nagłówka X-Forwarded-For. Przy większej skali lub nasilonym spamie potrzebna jest dodatkowa, współdzielona ochrona na brzegu sieci. Treść formularza nie jest zapisywana po błędzie wysyłki lub walidacji.

Dla przyszłej wysyłki inicjowanej wewnętrznie zarejestrowano osobny `InternalMailRateLimiter`: dopuszcza trzy próby w dowolnej minucie, niezależnie od limitów formularza. Przyszły kod wysyłki musi jawnie wywołać `TryAcquire()` bezpośrednio przed wysłaniem każdej wiadomości i obsłużyć odmowę; obecnie nie ma takiej ścieżki wysyłki, więc sam limiter nie ogranicza innego kodu. Każda dopuszczona próba, także zakończona błędem, zajmuje miejsce w limicie. Licznik jest lokalny dla instancji i resetuje się po restarcie; jeśli obie ścieżki użyją tej samej skrzynki, nadal obowiązują ich wspólne limity dostawcy poczty.

## Obsługa błędów

`Result<T>` udostępnia pola `IsSuccess`, `Value` i `Error` i jest standardowym typem zwracanym przez operacje w poszczególnych pionach `Features/`. Nieobsłużone wyjątki endpointów API są logowane przez Serilog; odpowiedź zawiera bezpieczny komunikat błędu w tym samym formacie.

## Zewnętrzne biblioteki i licencje

Poniższa tabela obejmuje bezpośrednie zależności z `ebadanie.csproj`.

| Biblioteka | Wersja zadeklarowana (rozwiązana obecnie) | Zastosowanie | Licencja upstream |
|---|---|---|---|
| `Azure.Identity` | `1.21.0` | Pobieranie tokenu aplikacji przez tożsamość zarządzaną, także dla Key Vault. | [MIT](https://github.com/Azure/azure-sdk-for-net/blob/main/LICENSE.txt) |
| `Azure.Extensions.AspNetCore.DataProtection.Keys` | `1.6.5` | Szyfrowanie kluczy Data Protection kluczem Azure Key Vault. | [MIT](https://github.com/Azure/azure-sdk-for-net/blob/main/LICENSE.txt) |
| `Microsoft.Identity.Web` | `4.18.0` | Logowanie OpenID Connect przez Microsoft Entra ID. | [MIT](https://github.com/AzureAD/microsoft-identity-web/blob/master/LICENSE) |
| `Microsoft.Data.SqlClient`, `Microsoft.Data.SqlClient.Extensions.Azure` | `7.1.1` | Połączenie SQL Server i uwierzytelnianie Microsoft Entra, w tym managed identity. | [MIT](https://github.com/dotnet/SqlClient/blob/main/LICENSE) |
| `MailKit` | `5.0.0` | SMTP z STARTTLS i OAuth2; korzysta z MimeKit.Core. | [MIT](https://github.com/jstedfast/MailKit/blob/master/LICENSE) |
| `Radzen.Blazor` | `*` (`13.3.0`) | Komponenty interfejsu i lokalizacja kontrolek Radzen. | [MIT](https://opensource.org/license/mit) |
| `DocumentFormat.OpenXml` | `2.20.0` | Tworzenie eksportów Excel w `ExportController`. | [MIT](https://opensource.org/license/mit) |
| `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design` | `11.*-*` (`11.0.0`) | ORM, SQL Server i narzędzia projektowe/migracje. | [MIT](https://opensource.org/license/mit) |
| `QRCoder` | `1.7.0` | Lokalne generowanie kodów QR. | [MIT](https://github.com/codebude/QRCoder/blob/master/LICENSE.txt) |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.HeaderPropagation` | `11.*-*` (`11.0.0`) | Zachowany schemat Identity i przekazywanie nagłówka cookie. | [MIT](https://opensource.org/license/mit) |
| `Microsoft.AspNetCore.OData` | `9.*-*` (`9.5.0`) | Zachowana infrastruktura OData; endpointy lokalnych użytkowników i ról są wyłączone. | [MIT](https://opensource.org/license/mit) |
| `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` | `12.2.0` | Reguły walidacji oraz rejestracja walidatorów w DI. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `Serilog.AspNetCore` | `11.0.0` | Integracja Serilog z hostem ASP.NET Core. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `Serilog.Sinks.Console` | `6.1.1` | Zapis logów Serilog do konsoli. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `MiniExcel` | `2.0.0` | Biblioteka do odczytu i zapisu arkuszy Excel; nie jest jeszcze używana w kodzie aplikacji. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `PDFsharp-MigraDoc` | `6.2.3` | Wieloplatformowe generowanie dokumentów PDF. | [MIT](https://github.com/empira/PDFsharp/blob/v6.2.3/LICENSE) |

Microsoft .NET i ASP.NET Core są dostarczane przez SDK/framework, a nie jako bezpośrednie pakiety powyższej tabeli. Projekt nie zawiera obecnie własnego pliku `LICENSE`, więc licencje wymienione w tabeli dotyczą bibliotek i **nie określają licencji kodu tego repozytorium**.

Raport PDF osadza czcionki Noto Sans Regular i Bold (Copyright 2022 The Noto Project Authors) z plików `Features/MindColors/Fonts`. Czcionki są objęte licencją SIL Open Font License 1.1; jej tekst i atrybucję zawiera `Features/MindColors/Fonts/OFL.txt`. Dzięki osadzeniu czcionek generowanie polskich i ukraińskich znaków nie zależy od czcionek zainstalowanych w systemie Windows ani Azure Linux.

Przed dystrybucją aplikacji sprawdź warunki wszystkich bibliotek bezpośrednich i przechodnich oraz dołącz wymagane informacje o prawach autorskich/licencjach. Listę pakietów przechodnich można uzyskać poleceniem `dotnet list ebadanie.csproj package --include-transitive`.

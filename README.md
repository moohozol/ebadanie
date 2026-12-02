# ebadanie

Aplikacja webowa ASP.NET Core Blazor Server na .NET 11, z interfejsem opartym na Radzen.Blazor. Repo pełni rolę czystego szablonu bazowego do powielania w kolejnych projektach.

## Funkcje

- Logowanie, rejestracja, potwierdzanie adresu e-mail, weryfikacja kodem, reset hasła i profil użytkownika.
- Zarządzanie użytkownikami i rolami z użyciem ASP.NET Core Identity i lokalnie SQL Server Express LocalDB.
- Endpointy OData dla użytkowników i ról; migracje są automatyczne lokalnie, a poza Development wykonywane osobno.
- Interfejs po polsku (domyślnie), angielsku i ukraińsku, z przełącznikiem języka także na ekranie logowania. Tłumaczenia angielskie i ukraińskie są robocze.
- Walidacja danych użytkownika i roli przez FluentValidation.
- Logowanie Serilog do konsoli oraz ujednolicony format błędów API `Result<T>`.
- Eksport arkuszy Excel przez Open XML SDK. MiniExcel i QuestPDF są dodane jako zależności, ale ich funkcje eksportu nie są jeszcze podłączone do aplikacji.
- Anonimowy kwestionariusz kolorów osobowości: raport pozostaje w sesji, chyba że użytkownik zdecyduje się go zapisać. Zapisany raport można otworzyć kodem dostępu lub kodem QR przez rok.

## Dokumenty projektu

Aktualne instrukcje dodatkowe, w tym wdrażanie Azure i konfiguracja poczty, znajdują się w [indeksie dokumentów](docs/dokumenty/README.md).

## TODO

- Uzupełnić opis celów kwestionariusza: jasno wyjaśnić, że nie jest on standaryzowanym narzędziem psychometrycznym i nie aspiruje do tego, by nim zostać. Jego rolą jest wspieranie komunikacji, zwiększanie świadomości różnic w ludzkich postawach oraz pomaganie ludziom pełniej rozumieć siebie i innych.

## Start nowego projektu z tego szablonu

1. Utwórz nowe repozytorium na bazie `ebadanie` (*Use this template* na GitHubie lub klon bez historii poprzednich zmian i podpięcie nowego `origin`).
2. Zmień nazwę solucji, pliku `.csproj` oraz głównej przestrzeni nazw (`Ebadanie` $\rightarrow$ nazwa nowego projektu). Nazwy w `Features/MindColors` dotyczą odrębnego modułu i zmieniaj je tylko wtedy, gdy zmieniasz nazwę tego modułu.
3. Zaktualizuj `appsettings.json` (nowa nazwa pliku/bazy SQLite w `ConnectionStrings`, ewentualny typ licencji `QuestPDF:License`) oraz skonfiguruj sekrety (`Smtp__Password`) poza repozytorium.
4. Jeśli zmieniasz schemat bazy danych na starcie, wygeneruj nową migrację EF Core i usuń lokalny plik testowej bazy `DataBase`.
5. Dodaj pierwszy dedykowany pion funkcjonalny w `Features/[NazwaModulu]/` oraz opisz domenę nowego projektu w tym pliku `README.md` (i opcjonalnie w `.github/copilot-instructions.md`).

## Architektura

Kod backendu jest organizowany według **Vertical Slice Architecture**: każdy obszar funkcjonalny trzyma swoje endpointy, logikę oraz powiązaną walidację razem w katalogu `Features/`.

- Przykładowo `Features/Identity/Users` zawiera endpointy i walidator użytkownika, a `Features/Identity/Roles` endpointy i walidator ról.
- Logika kwestionariusza znajduje się w `Features/MindColors`; edytowalne dane polskie i robocze tłumaczenia są w plikach `Features/MindColors/Data/survey.pl.json`, `survey.en.json` i `survey.uk.json`.
- Komponenty kwestionariusza i ich style znajdują się w tym samym katalogu. Główne adresy to `/mindcolors`, `/mindcolors/introduction`, `/mindcolors/report` i `/mindcolors/report/open`; odpowiedniki zaczynające się od `/survey` również pozostają dostępne.
- Kod globalny aplikacji używa przestrzeni nazw `Ebadanie.*`; `Ebadanie.Features.MindColors` jest odrębnym pionowym wycinkiem kwestionariusza. Nazwy tras publicznych i ustawień kompatybilnych wstecznie pozostają bez zmian.
- Opisy cech dla ocen 4 i 3 znajdują się w `Features/MindColors/Data/descriptions.pl.json`, `descriptions.en.json` i `descriptions.uk.json`. Polskie opisy pochodzą z arkusza „Opis”; tłumaczenia angielskie i ukraińskie są robocze.
- Pozostałe obszary to `Account`, `Culture`, `Exports`, `Reports` i `Uploads`.
- Nowe funkcjonalności biznesowe dodawaj jako osobne podfoldery w `Features/` zamiast rozbudowywać generyczne warstwy serwisów/repozytoriów.
- Dostęp do stron jest określany per komponent: strona główna i kwestionariusz kolorów są anonimowe, a strony zarządzania użytkownikami i rolami zachowują `[Authorize]`. `Components/Routes.razor` egzekwuje te metadane przez `AuthorizeRouteView`.
- Modele, konteksty EF Core, lokalizacja i infrastruktura pozostają współdzielonymi elementami aplikacji. Trasy HTTP/OData i kontrakty API pozostają bez zmian.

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

## Konfiguracja

Ustawienia aplikacji znajdują się w `appsettings.json`, `appsettings.Development.json` oraz `application.json` (ustawienia kwestionariusza).

| Ustawienie | Zastosowanie |
|---|---|
| `Database:Provider`, `ConnectionStrings:MindColorsConnection` | Zachowana dotychczasowa konfiguracja bazy Identity i współdzielonego kontekstu aplikacji. W Development używa SQL Server i LocalDB `MindColorsLocal`; domyślnie poza Development pozostaje SQLite. Nie zmieniaj jej w ramach samego refaktoru nazw. |
| `ConnectionStrings:Ebadanie` | Docelowa wspólna nazwa połączenia aplikacji; obecnie używana przez magazyn raportów. Lokalnie pozostaje osobna baza `MindColorsReportsLocal` w LocalDB. W Azure przed wdrożeniem zmień nazwę raportowego ustawienia (`ReportStorage` lub `MindColorsReports`) na `Ebadanie`; nie zmieniaj ustawienia Identity ani jego bazy/providerów. |
| `Database:AutoMigrate` | `true` w Development: migracja Identity przy starcie, raportów przy użyciu (oraz przy starcie po resecie). Poza Development domyślnie `false`: schemat należy przygotować osobno. Nie włączaj w Azure bez osobnej procedury migracji. |
| `Database:ResetOnStartup`, `Database:ResetTarget` | W Development dropuje i tworzy od nowa tylko dwie jawnie dozwolone bazy LocalDB; poza Development tylko w `Test`, po jawnym włączeniu i potwierdzeniu dokładnego celu `ebadanie`. Tworzy bazę przez `master`; produkcja odrzuca reset, a inne bazy na serwerze pozostają nietknięte. |
| `EbadanieStorage:EncryptionKey` | Stały, tajny klucz Base64 o długości 32 bajtów, skonfigurowany poza repozytorium. Jego utrata lub zastąpienie uniemożliwia odczyt zapisanych raportów. |
| `ReportStorage:PublicBaseUrl` | Publiczny bazowy adres HTTPS zakończony `/`, wymagany poza Development do generowania QR; w Development domyślnie bieżący adres aplikacji. |
| `Smtp:Host`, `Smtp:Port`, `Smtp:Ssl`, `Smtp:User`, `Smtp:Password` | Wysyłka potwierdzeń rejestracji i wiadomości do resetowania hasła. Wartości w repozytorium są przykładowe; skonfiguruj właściwe dane poza repozytorium, np. przez User Secrets lub zmienne środowiskowe (`Smtp__Password`). |
| `ContactSmtp:TenantId`, `ContactSmtp:ClientId`, `ContactSmtp:ManagedIdentityClientId`, `ContactSmtp:Mailbox` | Formularz kontaktowy: identyfikatory dzierżawy, aplikacji Entra i przypisanej tożsamości zarządzanej oraz główny adres skrzynki nadawczej Exchange Online. Brak lub błąd konfiguracji uniemożliwia wysyłkę. |
| `Serilog` | Poziomy logowania, wzbogacanie kontekstem i wyjście do konsoli. |
| `QuestPDF:License` | Typ licencji ustawiany przy starcie aplikacji; obecnie `Community`. |
| `Survey:ShuffleOrder` w `application.json` | Opcjonalne losowanie kolejności 15 wierszy oraz cech w wierszu; domyślnie wyłączone. Losowanie nie zmienia składu wierszy, przypisania kolorów ani wyniku. |

Nowe klucze tłumaczeń dodawaj do `LocalizationResource.resx` (angielski), `LocalizationResource.pl.resx` (polski) i `LocalizationResource.uk.resx` (ukraiński). Teksty wbudowanych kontrolek Radzen znajdują się w `ApplicationRadzenLocalizer.cs`.

### Lokalne zapisywanie raportów

LocalDB tworzy dwie nowe bazy przy pierwszym użyciu; w Development każdy start aplikacji usuwa z nich wyłącznie tabele Identity, `MindColors.Reports` i historię migracji, po czym odtwarza schemat migracjami. Usuwane są więc lokalne konta i zapisane raporty. Reset nie kasuje pliku SQLite `DataBase`, nie usuwa całych baz ani nie dotyka innych baz. Zmiana providera lub nazw baz bez zmiany bezpiecznej listy powoduje odmowę startu. Istniejąca tabela raportów `dbo.Reports` jest lokalnie automatycznie przenoszona do `MindColors.Reports` przy pierwszym użyciu raportów, ale kolejny reset Development odtworzy jej pusty schemat. Raporty nie są zapisywane bez zgody użytkownika. Jeśli masz już lokalny klucz `ReportStorage:EncryptionKey`, przenieś go bez wyświetlania ani generowania nowej wartości, wykonując poniższy skrypt w PowerShell:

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

User Secrets nie szyfruje danych i służy wyłącznie do lokalnego programowania. Nie uruchamiaj tego polecenia ponownie dla istniejących raportów. Odpowiedzi, wynik i treść rekomendacji są szyfrowane AES-GCM; w bazie przechowywany jest skrót losowego kodu, a nie sam kod. Kod i QR dają dostęp każdemu, kto je posiada. Raport przestaje być dostępny po roku; wygasłe rekordy są usuwane przy kolejnym zapisie, więc fizyczne usunięcie może nastąpić później. Kopie zapasowe również wymagają odrębnej polityki retencji.

Na produkcji skonfiguruj osobną trwałą bazę SQL Server, stabilny klucz zabezpieczony np. odwołaniem do Azure Key Vault, bazowy adres HTTPS i kopie zapasowe. Ogranicz dostęp do bazy, klucza oraz kopii; przed wdrożeniem sprawdź migracje, uprawnienia, odzyskiwanie i koszty. Nie przechowuj SQLite w `/home` na Linux App Service: [Microsoft wskazuje brak obsługi wymaganych blokad](https://learn.microsoft.com/en-us/troubleshoot/azure/app-service/faqs-app-service-linux-new#can-i-use-a-file-based-database-like-sqlite-with-my-linux-web-app). Ta zmiana nie konfiguruje Azure ani nie przenosi istniejących danych Identity.

### Przygotowanie Azure SQL i klucza raportów

Poniższa procedura dotyczy nowej bazy `ebadanie`, współdzielonej przez Identity i raporty, także jeśli wykonano już w niej pierwsze migracje i istnieje `dbo.Reports`. Nie przenosi użytkowników ani ról z dotychczasowej bazy. Przed migracją sprawdź istniejący schemat, historię migracji i kopię zapasową. Przeniesienie tabeli wymaga skoordynowania z wdrożeniem: stara wersja aplikacji korzysta z `dbo.Reports`, nowa z `MindColors.Reports`, więc w czasie przejścia zapis i odczyt raportów mogą być niedostępne. Ustawienia App Service mogą spowodować restart; nie zmieniaj ich ani nie wdrażaj przed uzgodnieniem terminu.

1. Sprawdź, czy SQL Server ma administratora Microsoft Entra, system-assigned managed identity aplikacji ma użytkownika w bazie oraz App Service ma dostęp sieciowy do serwera SQL. Preferuj prywatne połączenie lub ograniczone reguły sieciowe zamiast szerokiego dostępu dla usług Azure. Zweryfikuj koszty i dostępność sieci przed zmianami.
2. Na komputerze deweloperskim, z tej samej wersji kodu, wygeneruj skrypty SQL Server. Wymagane są .NET SDK i zgodne narzędzie `dotnet-ef` w wersji 11; skrypty nie łączą się z bazą. Uruchom poniższe polecenia w osobnym oknie PowerShell i zamknij je po wygenerowaniu skryptów, aby zmienne nie pozostały w późniejszych uruchomieniach. **Nie ustawiaj produkcyjnych danych połączenia w tym kroku.**

   ```powershell
   $env:ASPNETCORE_ENVIRONMENT = 'Development'
   $env:Database__Provider = 'SqlServer'
   $env:ConnectionStrings__MindColorsConnection = 'Server=(localdb)\MSSQLLocalDB;Database=MindColorsLocal;Integrated Security=true;TrustServerCertificate=true'
   $env:ConnectionStrings__Ebadanie = 'Server=(localdb)\MSSQLLocalDB;Database=MindColorsReportsLocal;Integrated Security=true;TrustServerCertificate=true'
   dotnet ef migrations script --configuration Release --context ApplicationIdentityDbContext --idempotent --output "$env:TEMP\ebadanie-identity.sql"
   if ($LASTEXITCODE -ne 0) { throw 'Nie udało się wygenerować migracji Identity.' }
   dotnet ef migrations script --configuration Release --context ReportStorageContext --idempotent --output "$env:TEMP\ebadanie-reports.sql"
   if ($LASTEXITCODE -ne 0) { throw 'Nie udało się wygenerować migracji raportów.' }
   ```

3. Administrator bazy przegląda skrypty i wykonuje je kolejno: Identity, potem raporty, na właściwej bazie `ebadanie`, z domyślnym schematem `dbo`. Użyj narzędzia obsługującego `GO` (SSMS lub `sqlcmd -I -b`); `-I` włącza `QUOTED_IDENTIFIER`, wymagane dla indeksów filtrowanych. Oba konteksty używają `dbo.__EFMigrationsHistory` i różnych identyfikatorów migracji. Sprawdź, że zawiera `00000000000000_CreateIdentitySchema`, `20261201000000_CreateReportStorage` i `20261201180000_MoveReportsToMindColorsSchema`, oraz że istnieją `MindColors.Reports` i siedem tabel `dbo.AspNet*`. Nowa migracja przenosi istniejącą tabelę wraz z danymi i indeksami; nie zmieniaj wcześniejszej historii ani nie usuwaj tabeli. Skrypty można ponownie wykonać, ale idempotentność nie naprawia ręcznie zmienionego lub niekompletnego schematu. Zmiany schematu wykonuje odrębna tożsamość administracyjna, nie aplikacja.
4. Po migracji administrator nadaje istniejącemu użytkownikowi managed identity aplikacji poniższe uprawnienia w bazie `ebadanie`. **Przeniesienie obiektu między schematami usuwa jego jawne uprawnienia**: nawet jeśli przyznano je wcześniej dla `dbo.Reports`, trzeba nadać je ponownie dla `MindColors.Reports`. Zastąp `[APP_IDENTITY]` dokładną nazwą utworzonego użytkownika bazy, nie nazwą serwera ani kluczem. Nie nadawaj aplikacji `db_owner`, `db_ddladmin` ani dostępu do całej bazy. Przy kolejnych migracjach przejrzyj nowe wymagane uprawnienia.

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

5. Utwórz **odrębny** trwały sekret w Azure Key Vault: 32 kryptograficznie losowe bajty zakodowane Base64. Wygeneruj go raz bez wysyłania do czatu, logów ani repozytorium. TDE szyfruje bazę w spoczynku, lecz nie zastępuje tego klucza aplikacyjnego. Zapewnij możliwość odtworzenia sekretu i ogranicz dostęp administratorów. Utrata lub zmiana klucza uniemożliwi odczyt starych raportów; aktualny kod nie obsługuje rotacji ani wielu kluczy. Nadaj managed identity dostęp do odczytu tego sekretu, np. `Key Vault Secrets User` na zakresie sekretu przy modelu RBAC, i zapewnij dostęp sieciowy. Referencję przypnij do konkretnej wersji sekretu, by przypadkowo nie przełączyć klucza. Rozważ osobne vaulty dla środowisk.
6. Dopiero przy uzgodnionym wdrożeniu ustaw w **produkcyjnym** App Service wartości poniżej. Przykład nie zawiera hasła; `User ID` pomiń dla system-assigned identity. Serwer zastąp rzeczywistą nazwą FQDN. Aplikacja używa SqlClient z rozszerzeniem Azure; poprawność managed identity i połączenia musi zostać sprawdzona w rzeczywistym środowisku Azure. Reset pozostaw wyłączony w produkcji.

   ```text
   ASPNETCORE_ENVIRONMENT = Production
   Database__Provider = SqlServer
   Database__AutoMigrate = false
   Database__ResetOnStartup = false
   ConnectionStrings__MindColorsConnection = Server=tcp:<serwer>.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;
   ConnectionStrings__Ebadanie = Server=tcp:<serwer>.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;
   EbadanieStorage__EncryptionKey = @Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/<sekret>/<wersja>)
   ReportStorage__PublicBaseUrl = https://<adres-aplikacji>/
   ```

   Wartości podane jako **App settings** stosują podwójne podkreślenie. Jeśli korzystasz z sekcji Connection strings portalu, użyj nazw `MindColorsConnection` i `Ebadanie` oraz typu SQLAzure, nie powyższych nazw App settings. Wartości dla Identity i raportów muszą wskazywać ten sam serwer i bazę `ebadanie`. `Database__ResetOnStartup` ma pozostać `false` (lub być pominięte) w produkcji. Przy wdrożeniu zmień wyłącznie nazwę aplikacyjnego ustawienia klucza z `ReportStorage__EncryptionKey` na `EbadanieStorage__EncryptionKey`, zachowując dokładnie tę samą referencję Key Vault i wartość sekretu; nie generuj ani nie rotuj klucza. Azure nie zostało zmienione przez tę zmianę kodu. W Key Vault reference App Service używa domyślnie system-assigned identity; sprawdź w portalu status rozwiązania referencji bez ujawniania jej wartości. Wydziel środowiska/sloty i klucze.

   **Wyłącznie dla odrębnej, izolowanej bazy testowej** (nie dla produkcyjnej bazy `ebadanie`) reset zdalny wymaga jawnego `ASPNETCORE_ENVIRONMENT=Test`, `Database__ResetOnStartup=true` oraz `Database__ResetTarget` równego `Data Source|Initial Catalog` obu connection strings, np. `tcp:<serwer-testowy>.database.windows.net,1433|ebadanie`. Oba connection strings muszą wskazywać ten sam serwer i bazę, a baza nie może zawierać danych produkcyjnych ani cudzych tabel wymagających zachowania. Reset usuwa wymienione tabele aplikacji i historię migracji; nie usuwa bazy ani nie dotyka innych baz na serwerze. **Konflikt uprawnień:** obecne minimalne granty DML nie wystarczą. Reset i odtworzenie schematu wymagają DDL; tożsamość aplikacji w środowisku testowym musiałaby mieć `db_owner` (lub równoważne prawa DDL) ograniczone do tej testowej bazy. Użyj odrębnej tożsamości testowej i odbierz jej te prawa przed jakimkolwiek użyciem produkcyjnym. Jeśli tożsamość lub baza nie są odrębne i izolowane, nie włączaj resetu. Produkcja odrzuca tę opcję nawet przy przypadkowo włączonej fladze. Nie przyznano uprawnień ani nie zmieniono Azure; przed włączeniem zdalnego resetu trzeba potwierdzić izolację bazy i tożsamości.
7. Po wdrożeniu, przed dopuszczeniem użytkowników, sprawdź logowanie i role oraz zapis testowego raportu po zgodzie, odtworzenie kodem i QR po restarcie i błąd braku dostępu; potwierdź, że bez zgody nie powstaje rekord. Zweryfikuj kopie bazy i odtworzenie również z właściwą wersją sekretu. Wygasłe raporty nie są dostępne po roku, lecz fizyczne usunięcie następuje dopiero przy następnym zapisie; kopie wymagają osobnej polityki retencji.

Dokumentacja: [migracje EF Core](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying), [managed identity i Azure SQL](https://learn.microsoft.com/en-us/azure/app-service/tutorial-connect-msi-azure-database), [uwierzytelnianie SqlClient](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/azure-active-directory-authentication), [referencje Key Vault](https://learn.microsoft.com/en-us/azure/app-service/app-service-key-vault-references).

### Drop/create testowej bazy

Aktualny kod z `Database:ResetOnStartup=true` usuwa i tworzy od nowa całą wskazaną bazę, a nie tylko jej tabele; ta zasada zastępuje wcześniejsze opisy czyszczenia tabel. W `Development` lista ogranicza się do dwóch nazwanych baz LocalDB. W `Test` operacja wymaga jawnej flagi, dokładnego `Database:ResetTarget` oraz zgodności obu connection strings; usuwa wszystkie dane, role, użytkowników i ustawienia na poziomie bazy `ebadanie`, po czym migracje tworzą schemat. `Production` odrzuca reset, a inne bazy na współdzielonym serwerze nie są celem polecenia.

Zdalny reset wymaga `ASPNETCORE_ENVIRONMENT=Test`, `Database__Provider=SqlServer`, `Database__ResetOnStartup=true` oraz `Database__ResetTarget=tcp:<serwer-testowy>.database.windows.net,1433|ebadanie`; oba connection strings muszą wskazywać tę samą bazę. Tożsamość testowa musi łączyć się z `master` i mieć rolę `dbmanager`, a oba application connection strings muszą używać tej samej tożsamości, która utworzy bazę. Użyj odrębnej tożsamości testowej i nigdy produkcyjnej bazy. Reset wymaga zatrzymania innych instancji aplikacji i połączeń do tej bazy; w przeciwnym razie serwer może odmówić `DROP DATABASE`. `CREATE DATABASE` stosuje domyślne opcje serwera, więc przed zdalnym włączeniem administrator musi sprawdzić tier, pulę, redundancję, TDE i koszt odtwarzanej bazy. Nie przyznano uprawnień ani nie zmieniono Azure; nie włączaj resetu zdalnie, dopóki izolacja i te ustawienia nie zostaną potwierdzone.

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
| `Azure.Identity` | `1.18.0` | Pobieranie tokenu aplikacji przez federowaną tożsamość zarządzaną. | [MIT](https://github.com/Azure/azure-sdk-for-net/blob/main/LICENSE.txt) |
| `Microsoft.Data.SqlClient`, `Microsoft.Data.SqlClient.Extensions.Azure` | `7.1.1` | Połączenie SQL Server i uwierzytelnianie Microsoft Entra, w tym managed identity. | [MIT](https://github.com/dotnet/SqlClient/blob/main/LICENSE) |
| `MailKit` | `5.0.0` | SMTP z STARTTLS i OAuth2; korzysta z MimeKit.Core. | [MIT](https://github.com/jstedfast/MailKit/blob/master/LICENSE) |
| `Radzen.Blazor` | `*` (`13.3.0`) | Komponenty interfejsu i lokalizacja kontrolek Radzen. | [MIT](https://opensource.org/license/mit) |
| `DocumentFormat.OpenXml` | `2.20.0` | Tworzenie eksportów Excel w `ExportController`. | [MIT](https://opensource.org/license/mit) |
| `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Sqlite`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design` | `11.*-*` (`11.0.0`) | ORM, SQLite, SQL Server i narzędzia projektowe/migracje. | [MIT](https://opensource.org/license/mit) |
| `QRCoder` | `1.7.0` | Lokalne generowanie kodów QR. | [MIT](https://github.com/codebude/QRCoder/blob/master/LICENSE.txt) |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.HeaderPropagation` | `11.*-*` (`11.0.0`) | Tożsamość użytkowników i przekazywanie nagłówka cookie. | [MIT](https://opensource.org/license/mit) |
| `Microsoft.AspNetCore.OData` | `9.*-*` (`9.5.0`) | Endpointy OData dla użytkowników i ról. | [MIT](https://opensource.org/license/mit) |
| `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` | `12.2.0` | Reguły walidacji oraz rejestracja walidatorów w DI. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `Serilog.AspNetCore` | `11.0.0` | Integracja Serilog z hostem ASP.NET Core. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `Serilog.Sinks.Console` | `6.1.1` | Zapis logów Serilog do konsoli. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `MiniExcel` | `2.0.0` | Biblioteka do odczytu i zapisu arkuszy Excel; nie jest jeszcze używana w kodzie aplikacji. | [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0) |
| `QuestPDF` | `2026.9.2` | Biblioteka generowania PDF; nie jest jeszcze używana przez endpoint eksportu. | QuestPDF Community License (własne warunki, bez identyfikatora SPDX) |

Microsoft .NET i ASP.NET Core są dostarczane przez SDK/framework, a nie jako bezpośrednie pakiety powyższej tabeli. Projekt nie zawiera obecnie własnego pliku `LICENSE`, więc licencje wymienione w tabeli dotyczą bibliotek i **nie określają licencji kodu tego repozytorium**.

### Warunki QuestPDF Community

`QuestPDF:License` jest ustawiony na `Community`. Według aktualnych warunków QuestPDF licencja Community jest dostępna m.in. dla osób i organizacji o rocznych przychodach brutto poniżej 1 mln USD. Niezależnie od przychodów mogą kwalifikować się określone organizacje charytatywne, publiczne lub non-profit instytucje akademickie oraz projekty open source rozpowszechniane na licencji zatwierdzonej przez OSI. Organizacje rządowe i sektora publicznego oraz spółki giełdowe nie kwalifikują się; wyjątkiem są kwalifikujące się publiczne instytucje akademickie. Przed wdrożeniem sprawdź aktualne kryteria i warunki: [QuestPDF — licencje i kwalifikacja](https://www.questpdf.com/pricing.html).

Przed dystrybucją aplikacji sprawdź warunki wszystkich bibliotek bezpośrednich i przechodnich oraz dołącz wymagane informacje o prawach autorskich/licencjach. Listę pakietów przechodnich można uzyskać poleceniem `dotnet list ebadanie.csproj package --include-transitive`.

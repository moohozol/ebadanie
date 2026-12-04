# Automatyczne wdrażanie `ebadanie` do Azure

Workflow `.github/workflows/deploy-azure.yml` buduje aplikację i uruchamia testy z lokalnym SQL Serverem przy każdym pushu do `main`, a następnie wdraża paczkę na domyślny slot Azure App Service `ebadanie`. Można go też uruchomić ręcznie w GitHub Actions. Logowanie do Azure używa krótkotrwałego tokenu OIDC — nie wymaga hasła, klucza ani publish profile. Przed pierwszym uruchomieniem skonfiguruj tożsamość oraz zmienne GitHub opisane poniżej. Workflow wdraża pliki aplikacji, ale nie zmienia konfiguracji App Service.

## Jak czytać nazwy w polskim interfejsie

Przy nazwach opcji podaję polski odpowiednik, a w nawiasie angielską nazwę ułatwiającą dopasowanie. Polskie nazwy zweryfikowałem w oficjalnych artykułach Microsoft Learn w wersji `pl-pl`; tłumaczenia w tych artykułach bywają niespójne lub nie odzwierciedlają dokładnie aktualnego tekstu w portalu. Oznaczenie **przybliżona nazwa** znaczy, że nie mogłem potwierdzić dosłownej etykiety interfejsu — kieruj się angielską nazwą w nawiasie, funkcją opcji i opisem miejsca w menu. Nazwy techniczne, takie jak `AZURE_CLIENT_ID`, `main` i wartości OIDC, wpisuj bez tłumaczenia.

Artykuły Microsoft o GitHub Actions podają ścieżki GitHub po angielsku. Polskie nazwy w ścieżkach GitHub poniżej są więc **przybliżonymi odpowiednikami**; jeśli widzisz angielski interfejs, użyj dokładnej nazwy angielskiej w nawiasie.

## Stan aplikacji i założenia

Według przekazanego zrzutu z Azure Portal aplikacja `ebadanie` ma system Linux, stos .NET 11.0 ze stanem „W dobrej kondycji”, model publikacji „Kod” i plan Free F1. Centrum wdrażania pokazuje dostawcę `None`. Workflow wdraża pliki opublikowane przez `dotnet publish`; nie zmienia konfiguracji stosu ani ustawień aplikacji w Azure.

> Aplikacja używa wyłącznie SQL Server; Identity, dane aplikacji i raporty korzystają z jednego `ConnectionStrings:Ebadanie`. Workflow wdraża bezpośrednio na domyślny slot `ebadanie` i nie modyfikuje App Settings. Przed wdrożeniem sprawdź tożsamość, serwer, bazę oraz ustawienia `ConnectionStrings__Ebadanie`, klucza szyfrowania i `ReportStorage__PublicBaseUrl`; testy wymagające zmian danych wykonuj wyłącznie w izolowanym środowisku testowym. Nie ujawniaj ani nie generuj ponownie istniejącego klucza szyfrującego.
>
> Automatyczne resety i migracje są wyłączone w kodzie we wszystkich środowiskach; ustawienie odpowiedniej flagi na `true` zatrzymuje start lub operację przed dostępem do bazy. W Azure pozostaw `Database__ResetOnStartup` i `Database__AutoMigrate` wyłączone. Zmiany schematu wymagają osobnego, sprawdzonego skryptu migracji; aplikacja nie uruchamia seedowania.

### Planowanie badań: migracja i retencja

Migracja `20261204070000_CreatePlannedSurveys` dodaje tabelę i indeksy w schemacie `MindColors`, nie zmieniając istniejących danych raportów. **Nie uruchamiaj jej na produkcji bez osobnej akceptacji po odbiorze lokalnym.** Przed zatwierdzonym wdrożeniem sprawdź tożsamość docelowej bazy, kopię zapasową, historię migracji i zgodność schematu; jeśli stan różni się od oczekiwanego, przerwij procedurę. Przygotuj do przeglądu skrypt od istniejącej migracji `20261201180000_MoveReportsToMindColorsSchema` do nowej, np. poleceniem `dotnet ef migrations script 20261201180000_MoveReportsToMindColorsSchema 20261204070000_CreatePlannedSurveys --context ReportStorageContext --idempotent`. Generowanie skryptu nie jest jego wykonaniem. Po akceptacji operator wykonuje sprawdzony skrypt w oddzielnym, kontrolowanym kroku i weryfikuje schemat; nie włącza automatycznych migracji. Cofnięcie migracji usuwa nową tabelę i zapisane w niej zaproszenia, więc wymaga osobnego planu oraz akceptacji.

Link zaproszenia jest ważny 7 dni od utworzenia; ponowne wysłanie w tym okresie używa tego samego linku i nie wydłuża ważności. Po zmianie projektu lub adresu poprzedni link jest unieważniany. SMTP potwierdza przyjęcie do wysłania, a nie dostarczenie; przy niejednoznacznym błędzie transportu ponowienie może dostarczyć wiadomość więcej niż raz. Fragment linku zawiera sekret i nie powinien trafiać do logów ani analityki.

Wpis oczekujący jest usuwany po roku od utworzenia, a ukończony wpis i jego raport po roku od ukończenia; administrator może je usunąć wcześniej, a ręczne usunięcie ukończonego wpisu wymaga potwierdzenia. Zadanie retencji działa przy starcie i następnie co 24 godziny, więc fizyczne usunięcie może nastąpić później, zwłaszcza gdy aplikacja nie działa. Sam raport przestaje być dostępny po roku niezależnie od zadania retencji. Klucze Data Protection muszą przetrwać restart i być współdzielone przez instancje, aby ponowne wysłanie aktywnego zaproszenia działało.

Wdrożenie z `main` trafia bezpośrednio na działającą aplikację. Plan F1 nie zapewnia slotów wdrożeniowych do testowego wdrożenia i zamiany (swap), więc najpierw uruchamiane są testy, ale samo wdrożenie może zrestartować aplikację. Ręczne uruchomienie z gałęzi innej niż `main` zakończy część budującą, lecz wdrożenie zostanie pominięte.

### Ustawienia aplikacji przekazane 2 grudnia 2026

Użytkownik wskazał następujące nazwy ustawień dla `ebadanie`; poniżej nie zapisujemy ich wartości:

| Nazwa | Wskazane miejsce |
| --- | --- |
| `ConnectionStrings__Ebadanie` | App Service |
| `ContactSmtp__ClientId` | App Service |
| `ContactSmtp__Mailbox` | App Service |
| `ContactSmtp__ManagedIdentityClientId` | App Service |
| `ContactSmtp__TenantId` | App Service |
| `ReportStorage__EncryptionKey` | Referencja do Key Vault |
| `ReportStorage__PublicBaseUrl` | App Service |

`ReportStorage__PublicBaseUrl` jest wymagany poza Development już przy zapisie raportu: musi być bezwzględnym publicznym adresem HTTPS zakończonym `/`, bez danych uwierzytelniających w adresie, parametrów zapytania i fragmentu. Służy również do linku i QR. Po dodaniu ustawienia użytkownik potwierdził działanie zapisu raportu.

`ReportStorage__EncryptionKey` jest nadal obsługiwaną starszą nazwą klucza i pozostaje obecnie bez zmian. Przy następnym dużym refaktorze zaplanowano ujednolicenie nazwy na `EbadanieStorage__EncryptionKey` w kodzie, konfiguracji i dokumentacji. Zmiana wymaga zachowania tej samej referencji Key Vault i wartości sekretu, bez generowania nowego klucza ani jego rotacji. Jeżeli skonfigurowano obie nazwy, ich wartości muszą być identyczne. Nie zmieniaj ustawień Azure bez osobnej procedury.

### Logowanie użytkowników Entra

Począwszy od wersji 1.0.5 logowanie wymaga **osobnej** rejestracji webowej w Entra, niezwiązanej z rejestracją GitHub Actions ani poczty. Procedura, URI przekierowania, wymagany claim `acct`, ograniczenia sesji i przekierowanie `www` od wersji 1.0.9 znajdują się w [README](../../README.md#logowanie-microsoft-entra). Użytkownik potwierdził logowanie na domenie kanonicznej i na `www` po dodaniu URI w Entra.

Przed wdrożeniem administrator ustawia `AzureAd__TenantId`, `AzureAd__ClientId` i `AzureAd__ClientSecret`; sekret powinien być referencją do Key Vault. Bez konfiguracji Entra logowanie jest niedostępne, ale strony pozostają publiczne, o ile spełniono wymagania Data Protection opisane poniżej. Po osobno uzgodnionym wdrożeniu sprawdź przekierowanie obu domen, wybrany język, logowanie członka, odmowę gościa, role, wylogowanie i działanie po restarcie.

### Klucze Data Protection

Od 1.0.6 każda instancja poza Development wymaga ustawienia App Service `DataProtection__KeyVaultKeyUri` z bezwersyjnym adresem `https://<vault>.vault.azure.net/keys/ebadanie-dataprotection`. To URI klucza, nie wartość sekretu ani referencja do sekretu; nie dodawaj wersji, parametrów lub fragmentu. Systemowej managed identity App Service przyznano według informacji użytkownika rolę **Key Vault Crypto User** na zakres tego klucza. Aplikacja używa jej bezpośrednio, niezależnie od tożsamości pocztowej; przy starcie sprawdza zapis w `/home/ASP.NET/ebadanie-auth-keys`, szyfrowanie i odszyfrowanie key ring. Brak spełnienia warunków blokuje uruchomienie całej aplikacji. Katalog i jego kopie muszą być zabezpieczone przed nieuprawnionym zapisem.

To rozwiązanie nie wymaga nowego Storage Account, ale operacje Key Vault są płatne zgodnie z bieżącym cennikiem. `HOME=/home` i test zapisu z powłoki root nie dowodzą ani prawa zapisu procesu .NET, ani trwałości po restarcie. Dla własnych kontenerów Linux dokumentacja App Service wymaga osobnego sprawdzenia `WEBSITES_ENABLE_APP_SERVICE_STORAGE`; nie należy zakładać tych samych ustawień domyślnych dla wbudowanego stosu. Przed wdrożeniem potwierdź zachowanie dla rzeczywistego stosu i planu w izolowanym środowisku.

Po osobno uzgodnionym wdrożeniu, bez ujawniania app settings, zawartości XML lub tokenów, sprawdź uruchomienie i liczbę plików `key-*.xml` w katalogu, zaloguj się i po uzgodnionym restarcie potwierdź utrzymanie plików oraz sesji. Sam licznik nie dowodzi poprawności szyfrowania ani trwałości; kontrolę szyfrowania wykonuje kod przy starcie. Restart może powodować przerwę. Dla skalowania wszystkie instancje muszą widzieć ten sam trwały katalog, mieć dostęp do klucza i tę samą nazwę aplikacji. Zapewnij bezpieczne kopie key ring oraz zachowaj stare wersje klucza Key Vault przy rotacji; nie zmieniaj klucza raportów. Nowy katalog unieważni poprzednie cookies, stan OIDC i tokeny formularzy, ale nie zapisane raporty.

Liczbę plików można sprawdzić w powłoce głównego kontenera bez wyświetlania ich zawartości: `find /home/ASP.NET/ebadanie-auth-keys -maxdepth 1 -type f -name 'key-*.xml' | wc -l`. Nie udostępniaj plików ani logów zawierających tokeny.

## 1. Sprawdź aplikację w Azure Portal

1. Otwórz [Portal Azure (Azure Portal)](https://portal.azure.com). W wyszukiwarce portalu wpisz `ebadanie`; otwórz zasób typu **App Service** (polska nazwa listy **App Services** może być wyświetlana jako **Usługi App Service** — to przybliżony odpowiednik).
2. Na stronie **Przegląd (Overview)** sprawdź nazwę aplikacji i grupę zasobów.
3. Otwórz **Konfiguracja (Configuration)** → **Ustawienia ogólne (General settings; polskie etykiety mogą się różnić)**. Sprawdź, że system operacyjny to **Linux**, a stos runtime to **.NET 11.0**. Rozpoznasz tę stronę po ustawieniach stosu/runtime i systemu operacyjnego. Pozostaw je bez zmian — są potwierdzone jako działające.
4. Otwórz **Centrum wdrażania (Deployment Center)**. Nie konfiguruj tu dodatkowego dostawcy; wdrożeniem zarządza workflow zapisany w repozytorium.

## 2. Utwórz tożsamość dla GitHub Actions

Zalecana dla tego workflow jest rejestracja aplikacji Microsoft Entra ID z poświadczeniem federacyjnym. Nie twórz dla niej client secret.

1. Otwórz [centrum administracyjne Microsoft Entra](https://entra.microsoft.com/) (**Microsoft Entra admin center**) i wyszukaj pozycję **Rejestracje aplikacji (App registrations)**. Wybierz **Nowa rejestracja (New registration)**.
2. Wpisz nazwę rejestracji aplikacji, np. `github-actions-ebadanie`. To nazwa aplikacji, której jednostki usługi będziesz szukać później w IAM. Dla typu kont wybierz **Konta tylko w tym katalogu organizacyjnym (Accounts in this organizational directory only; jedna dzierżawa / single tenant)**, a następnie **Zarejestruj (Register)**.
3. Na stronie **Przegląd (Overview)** aplikacji zapisz **Identyfikator aplikacji (klienta) (Application (client) ID)** oraz **Identyfikator katalogu (dzierżawy) (Directory (tenant) ID)**. Później dodasz je do konfiguracji repozytorium.
4. W menu aplikacji otwórz **Certyfikaty i wpisy tajne (Certificates & secrets)**. W polskich materiałach Microsoft spotyka się też wariant **Certyfikaty i tajne**. Następnie wybierz kartę **Poświadczenia federacyjne (Federated credentials)** → **Dodaj poświadczenie (Add credential)**.
5. Jeśli pojawi się lista scenariuszy, możesz wybrać **GitHub Actions deploying Azure resources** (polski artykuł Microsoft opisuje ten scenariusz jako **akcje GitHub wdrażające zasoby platformy Azure**). Nazwa w samym portalu może pozostać angielska. W formularzu wpisz:
   - **Organizacja (Organization):** `moohozol`
   - **Repozytorium (Repository):** `ebadanie`
   - **Typ encji (Entity type):** **Gałąź (Branch)**
   - **Nazwa gałęzi (Branch):** `main`
   - **Nazwa poświadczenia (Name; polski odpowiednik przybliżony):** np. `github-actions-ebadanie-main`. To tylko nazwa poświadczenia federacyjnego — nie jest nazwą aplikacji ani członkiem do wybrania w IAM.
6. **Koniecznie sprawdź wartość pola Podmiot (Subject identifier).** Repozytorium `moohozol/ebadanie` zostało utworzone 26 listopada 2026 r., więc według aktualnej reguły GitHub domyślny subject zawiera niezmienne identyfikatory właściciela i repozytorium. GitHub API podaje owner ID `19863404` i repository ID `1473030050`. Wartość dla tego workflow to:

   `repo:moohozol@19863404/ebadanie@1473030050:ref:refs/heads/main`

   Skopiuj i porównaj całą wartość, łącznie z identyfikatorami, `ref:refs/heads/main` i bez dodatkowych znaków. Tekst zastępczy, np. `{Organization ID}`, nawiasy klamrowe ani ucięta wartość typu `14...` nie są prawidłowe — nie zapisuj takiego poświadczenia. Nie próbuj odgadywać brakującej części z uciętego podglądu; rozwiń pole lub sprawdź pełną zapisaną wartość.

   Starszy format bez ID — `repo:moohozol/ebadanie:ref:refs/heads/main` — **nie jest właściwy dla tego nowo utworzonego repozytorium**. Szablon GitHub w Entra automatycznie wypełnia issuer, audience i subject; nie zapisuj go, jeśli pole Podmiot pokazuje starszy format. W takim wypadku wybierz scenariusz **Inny wystawca (Other issuer)**, który pozwala podać identyfikator podmiotu i wystawcę ręcznie, i sprawdź w podsumowaniu, że audience również ma wymaganą wartość. Jeśli portal nie pozwala ustawić wszystkich trzech wartości dokładnie, nie zapisuj poświadczenia — najpierw użyj dokumentacji Microsoft/Entra do utworzenia go metodą obsługującą te wartości. `Subject` musi być dokładny. Podana wartość zakłada, że organizacja/repozytorium nie mają skonfigurowanego własnego formatu subject; jeśli taka reguła istnieje w ustawieniach GitHub, użyj subject wygenerowanego według tej reguły. W formularzu może być też pole **Opis (Description; tłumaczenie może się różnić)** — jest opcjonalne.

   | Pole w formularzu | Wartość |
   | --- | --- |
   | Wystawca (Issuer) | `https://token.actions.githubusercontent.com` |
   | Odbiorcy (Audience) | `api://AzureADTokenExchange` |
   | Identyfikator podmiotu (Subject identifier) | `repo:moohozol@19863404/ebadanie@1473030050:ref:refs/heads/main` |

## 3. Nadaj dostęp tylko do tej aplikacji

1. Otwórz zasób `ebadanie` → **Kontrola dostępu (Zarządzanie dostępem i tożsamościami) (Access control (IAM))** → **Dodaj (Add)** → **Dodaj przypisanie roli (Add role assignment)**.
2. Wybierz rolę **Współautor witryny sieci Web (Website Contributor)**. Potwierdź ją po angielskiej nazwie oraz identyfikatorze wbudowanej roli `de139f84-1756-47ae-9be6-808fbbe84772`. Oficjalny opis po polsku: „Zarządzanie witrynami internetowymi, ale nie planami internetowymi. Nie zezwala na przypisywanie ról w kontroli dostępu opartej na rolach platformy Azure.” Nie kieruj się samym tłumaczeniem nazwy — porównaj identyfikator w szczegółach roli.

   W selektorze ról ustaw zakres kategorii na wszystkie kategorie, a nie tylko jedną. Oficjalna instrukcja Microsoft opisuje karty **Role funkcji** i **Role administratora uprzywilejowanego**; nie potwierdzałem literalnej polskiej etykiety filtra „wszystkie”, więc kieruj się jego działaniem, nie zgadywaną nazwą. Jeśli nie ma opcji obejmującej wszystkie kategorie, usuń ograniczające filtry i wyszukaj po nazwie lub identyfikatorze. **Logic Apps Standard Operator** nie jest zamiennikiem — dotyczy usługi Logic Apps Standard, a nie zarządzania zasobem App Service.

   Przypisz rolę wyłącznie do zasobu App Service `ebadanie`, nie do planu App Service, grupy zasobów ani subskrypcji.
3. Na karcie **Członkowie (Members)** w polu **Przypisz dostęp do (Assign access to)** wybierz **Użytkownik, grupa lub jednostka usługi (User, group, or service principal)**. Wybierz **Wybierz członków (Select members)** i wyszukaj nazwę rejestracji aplikacji `github-actions-ebadanie` — nie nazwę poświadczenia `github-actions-ebadanie-main`. Wybierz wynik typu jednostka usługi (service principal) z właściwej dzierżawy, a nie podobnie nazwanego użytkownika lub grupę domenową. Jeśli jednostki usługi nie widać, sprawdź, czy jesteś w tej samej dzierżawie i czy nazwa rejestracji aplikacji jest poprawna; nie wybieraj innego istniejącego członka tylko dlatego, że pojawia się na liście.
4. Wybierz **Przejrzyj i przypisz (Review + assign)**, a następnie zatwierdź. Osoba wykonująca tę czynność musi mieć uprawnienia do tworzenia przypisań ról w zakresie aplikacji; samo prawo do rejestracji aplikacji może nie wystarczyć.

## 4. Dodaj identyfikatory do GitHub

W repozytorium [moohozol/ebadanie](https://github.com/moohozol/ebadanie) otwórz **Ustawienia (Settings)**. W lewym panelu **Security and quality** jest nagłówkiem sekcji, a nie klikalnym menu. Bezpośrednio pod nim rozwiń **Secrets and variables** → wybierz **Actions** → kartę **Variables** → **New repository variable**. Nazwy mogą być wyświetlane po polsku.

| Nazwa zmiennej | Wartość z Azure |
| --- | --- |
| `AZURE_CLIENT_ID` | **Identyfikator aplikacji (klienta) (Application (client) ID)** rejestracji |
| `AZURE_TENANT_ID` | **Identyfikator katalogu (dzierżawy) (Directory (tenant) ID)** dzierżawy |
| `AZURE_SUBSCRIPTION_ID` | **Identyfikator subskrypcji (Subscription ID)** subskrypcji zawierającej App Service |

Są to identyfikatory, nie hasła ani klucze; workflow pobiera je jako `vars.*`. Nie wpisuj ich do plików workflow, kodu aplikacji ani logów. Nie twórz `AZURE_CLIENT_SECRET` — logowanie opiera się na OIDC.

## 5. Uruchom i sprawdź wdrożenie

Po scaleniu zmian do `main`:

1. W repozytorium GitHub otwórz kartę **Akcje (Actions; polska nazwa przybliżona)** i wybierz przepływ pracy **Deploy ebadanie to Azure**. Tę nazwę pozostaw bez tłumaczenia — tak nazywa się workflow.
2. Push do `main` uruchamia workflow automatycznie. Aby uruchomić go ręcznie, wybierz **Uruchom przepływ pracy (Run workflow; polska nazwa przybliżona)** i gałąź `main`.
3. Sprawdź, czy kroki **Run tests**, **Sign in to Azure with OIDC** i **Deploy to Azure App Service** zakończyły się powodzeniem.
4. W portalu Azure otwórz zasób **ebadanie** → **Przegląd (Overview)**, przejdź do adresu aplikacji i sprawdź, czy strona odpowiada. W razie problemu sprawdź **Monitorowanie (Monitoring; nazwa przybliżona)** → **Strumień dzienników (Log stream; nazwa przybliżona)** oraz log wdrożenia workflow.

## Rozwiązywanie problemów z OIDC

Jeśli logowanie kończy się błędem `AADSTS700213` o braku pasującego federacyjnego poświadczenia, w centrum administracyjnym Microsoft Entra otwórz **Rejestracje aplikacji (App registrations)** → aplikację → **Certyfikaty i wpisy tajne (Certificates & secrets)** → **Poświadczenia federacyjne (Federated credentials)** i sprawdź dokładne wartości: `repo:moohozol@19863404/ebadanie@1473030050:ref:refs/heads/main`, issuer `https://token.actions.githubusercontent.com` oraz audience `api://AzureADTokenExchange`. Najczęstsze przyczyny to starszy format subject bez ID, zła nazwa/ID repozytorium, inna gałąź lub literówka. Workflow celowo nie ustawia GitHub Environment, ponieważ zmieniłoby to końcową część subject z `ref:refs/heads/main` na `environment:NAZWA`.

Jeśli OIDC loguje się poprawnie, ale wdrożenie zwraca błąd uprawnień, sprawdź przypisanie roli **Współautor witryny sieci Web (Website Contributor)** (`de139f84-1756-47ae-9be6-808fbbe84772`) dla właściwej jednostki usługi i zakresu dokładnie zasobu App Service. Jeśli aplikacja po wdrożeniu nie startuje, sprawdź ponownie stos Linux/.NET 11.0 w App Service oraz **Strumień dzienników (Log stream; nazwa przybliżona)**.

## Ważne: rejestracja aplikacji a managed identity

Rejestracja aplikacji używana tu przez GitHub Actions jest inną tożsamością niż managed identity przypisana do App Service. App Service managed identity służy aplikacji do dostępu wychodzącego do innych zasobów Azure; nie jest automatycznie tożsamością wdrażającą z GitHub. Nie przyznawaj jej dodatkowych uprawnień dla tego workflow.

Alternatywnie GitHub OIDC obsługuje **user-assigned managed identity**. Aby użyć tej opcji:

1. W Portal Azure wyszukaj **Tożsamości zarządzane (Managed Identities; nazwa usługi może pozostać angielska)** → **Utwórz (Create)**. Utwórz tożsamość przypisaną przez użytkownika (user-assigned managed identity) w subskrypcji i dzierżawie aplikacji `ebadanie`.
2. Otwórz utworzoną tożsamość → **Poświadczenia federacyjne (Federated credentials)** → **Dodaj poświadczenie (Add credential)** i skonfiguruj ją tak samo jak wyżej, z dokładnym subject: `repo:moohozol@19863404/ebadanie@1473030050:ref:refs/heads/main`.
3. W aplikacji `ebadanie` otwórz **Kontrola dostępu (Zarządzanie dostępem i tożsamościami) (Access control (IAM))** i przypisz tej managed identity rolę **Współautor witryny sieci Web (Website Contributor)** (`de139f84-1756-47ae-9be6-808fbbe84772`) w zakresie tylko tego zasobu App Service.
4. W GitHub ustaw `AZURE_CLIENT_ID` na **Identyfikator klienta (Client ID)** user-assigned managed identity; tenant i subscription ID pozostają identyfikatorami używanymi przez workflow.

Nie należy mylić user-assigned identity z system-assigned identity aplikacji — konfiguracja i identyfikatory są inne, a system-assigned identity nie jest tożsamością wdrażającą z GitHub. Wybierz jedną metodę i nie mieszaj jej client ID z ID drugiej tożsamości.

## Dokumentacja i źródła

- [Wdrażanie przy użyciu funkcji GitHub Actions — Azure App Service (PL)](https://learn.microsoft.com/pl-pl/azure/app-service/deploy-github-actions)
- [Połączenie GitHub i Azure — instrukcje OIDC w portalu (PL)](https://learn.microsoft.com/pl-pl/azure/developer/github/connect-from-azure)
- [Rejestrowanie aplikacji Microsoft Entra i tworzenie jednostki usługi (PL)](https://learn.microsoft.com/pl-pl/entra/identity-platform/howto-create-service-principal-portal)
- [Tworzenie relacji zaufania i poświadczeń tożsamości federacyjnej (PL)](https://learn.microsoft.com/pl-pl/entra/workload-id/workload-identity-federation-create-trust)
- [Konfigurowanie aplikacji ASP.NET Core — Azure App Service (PL)](https://learn.microsoft.com/pl-pl/azure/app-service/configure-language-dotnetcore)
- [Wbudowane role Azure dla sieci Web i aplikacji mobilnych (PL)](https://learn.microsoft.com/pl-pl/azure/role-based-access-control/built-in-roles/web-and-mobile)
- [Przypisywanie ról platformy Azure przy użyciu Azure Portal (PL)](https://learn.microsoft.com/pl-pl/azure/role-based-access-control/role-assignments-portal)
- [Wbudowane role Azure dla integracji (EN)](https://learn.microsoft.com/en-us/azure/role-based-access-control/built-in-roles/integration)
- [Wdrażanie plików — Azure App Service (PL)](https://learn.microsoft.com/pl-pl/azure/app-service/deploy-zip)
- [Data Protection w Azure](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview)
- [Trwały magazyn niestandardowego kontenera App Service](https://learn.microsoft.com/en-us/azure/app-service/configure-custom-container#use-persistent-shared-storage)
- [Configuring OpenID Connect in Azure — GitHub Docs (EN)](https://docs.github.com/en/actions/how-tos/secure-your-work/security-hardening-your-deployments/oidc-in-azure)
- [OpenID Connect reference: immutable subject claims — GitHub Docs (EN)](https://docs.github.com/en/actions/reference/security/oidc#immutable-subject-claims)

# Wysyłka poczty z ebadanie.com: Azure i Exchange Online

Instrukcja odtworzenia i diagnozowania konfiguracji formularza kontaktowego. Stan opisany na podstawie prac z 1 grudnia 2026 r.; nazwy menu i zasady Microsoft mogą się zmienić.

## Co już działa

Formularz został wdrożony, a użytkownik potwierdził otrzymanie wiadomości wysłanej przez formularz. Pierwsza próba zgłosiła błąd; późniejsza diagnostyka potwierdziła połączenie, STARTTLS, uzyskanie tokenu i uwierzytelnienie SMTP. Przyczyna pierwszego błędu nie została ustalona.

Wiadomość wychodzi z głównej skrzynki **pomoc@ebadanie.com**, a adres odbiorczy **pomoc@terapeutycznesos.pl** jest jej aliasem. W obecnym kodzie odbiorca jest ustawiony w aplikacji; zmiana skrzynki wymaga również sprawdzenia kodu i wymagań dotyczących nadawcy.

## Jak to działa

`App Service → user-assigned managed identity → federacja → rejestracja Entra → token Exchange → SMTP OAuth → skrzynka`

- Serwer: `smtp.office365.com`, port `587`, obowiązkowy STARTTLS.
- Aplikacja używa OAuth app-only i rejestracji Entra **pomoc ebadanie**; nie używa hasła skrzynki.
- Tożsamość zarządzana przypisana przez użytkownika jest poświadczeniem federacyjnym tej rejestracji. Nie zakładamy, że sama tożsamość może bezpośrednio uwierzytelnić SMTP.
- Rejestracja **github-actions-ebadanie** służy do wdrażania i jest odrębna. Tożsamość systemowa używana do SQL i Key Vault też nie zastępuje tożsamości pocztowej.
- Exchange wymaga dostępu aplikacji do wskazanej skrzynki. Użyte `FullAccess` jest szersze niż sama wysyłka: obejmuje dostęp do skrzynki. Zostało zaakceptowane dla jednej skrzynki, nie dla całej organizacji.

**Bezpieczeństwo:** nie zapisuj haseł, tokenów ani kodów MFA w tym dokumencie, repozytorium lub rozmowie. Przed zmianami potwierdź dzierżawę, subskrypcję i tożsamość. Nie wyłączaj globalnych zabezpieczeń ani MFA jako sposobu na usunięcie problemu. Zmiany App Service mogą zrestartować aplikację.

## Odtworzenie konfiguracji

Najpierw sprawdź, czy obiekty i uprawnienia już istnieją. Nie twórz ponownie istniejącej tożsamości, rejestracji ani wpisu Exchange. Poniższe czynności wymagają odpowiednich uprawnień administratora Azure, Entra i Exchange.

### 1. Tożsamość zarządzana i aplikacja Entra

1. W Azure otwórz **App Services → ebadanie → Tożsamość → Przypisana przez użytkownika**. Sprawdź, czy jest przypisana właściwa tożsamość pocztowa. Przy nowym środowisku utwórz lub wybierz osobną user-assigned managed identity i przypisz ją do App Service.
2. W centrum Microsoft Entra otwórz **Rejestracje aplikacji → pomoc ebadanie** albo utwórz osobną rejestrację pocztową w tej samej dzierżawie. Nie używaj rejestracji wdrożeniowej.
3. W **Uprawnienia interfejsu API** dodaj, jeśli brakuje, **Office 365 Exchange Online → Uprawnienia aplikacji → SMTP.SendAsApp**. Administrator udziela zgody dla dzierżawy; sprawdź jej status.
4. W rejestracji przejdź do **Certyfikaty i wpisy tajne → Poświadczenia federacyjne**. Dodaj lub sprawdź poświadczenie typu **Managed Identity**, wskazujące tożsamość pocztową. Dla publicznej chmury audience to `api://AzureADTokenExchange`. Issuer musi odpowiadać dzierżawie, a subject identyfikatorowi **Principal/Object ID** tej tożsamości.

Zapamiętaj różnicę identyfikatorów:

| Identyfikator | Gdzie go znaleźć | Zastosowanie |
|---|---|---|
| Tenant ID | Przegląd rejestracji Entra | Dzierżawa aplikacji |
| Application/Client ID rejestracji | Przegląd rejestracji aplikacji | Aplikacja Entra żądająca tokenu Exchange |
| Client ID user-assigned identity | Przegląd zasobu tożsamości zarządzanej | Wybór tożsamości w App Service |
| Principal/Object ID user-assigned identity | Przegląd zasobu tożsamości | Subject poświadczenia federacyjnego |
| Object ID aplikacji przedsiębiorstwa | Entra → Aplikacje dla przedsiębiorstw → odpowiednia aplikacja → Przegląd | Rejestracja jednostki usługi w Exchange |

Object ID z rejestracji aplikacji **nie jest** Object ID aplikacji przedsiębiorstwa. Przed użyciem identyfikatorów porównaj je w odpowiednich ekranach; nie wklejaj ich ani danych uwierzytelniania do publicznych zgłoszeń.

### 2. Zarejestruj aplikację w Exchange i ogranicz dostęp

Administrator uruchamia lokalny PowerShell, sprawdza dostępność modułu `ExchangeOnlineManagement` i łączy się z właściwą dzierżawą:

```powershell
Get-Module -ListAvailable ExchangeOnlineManagement
Import-Module ExchangeOnlineManagement
Connect-ExchangeOnline -UserPrincipalName "<LOGIN_ADMINISTRATORA>"
Get-ConnectionInformation | Format-List State,UserPrincipalName,TenantID
```

Jeśli modułu nie ma, zainstaluj go zgodnie z polityką organizacji. Po uruchomieniu polecenia może otworzyć się oficjalne okno logowania Microsoft albo karta przeglądarki. Wybierz konto administratora właściwej dzierżawy i wykonaj MFA wyłącznie w tym oknie. Nie wpisuj haseł ani kodów MFA w PowerShell, czacie lub repozytorium. Po powrocie sprawdź `Connected`, konto oraz dzierżawę. Samo połączenie nie gwarantuje uprawnień do dalszych poleceń.

Sprawdź, czy jednostka usługi jest już zarejestrowana:

```powershell
Get-ServicePrincipal | Format-List
```

**Tylko gdy jej nie ma**, administrator używa identyfikatora klienta rejestracji oraz identyfikatora obiektu z **Aplikacji dla przedsiębiorstw**:

```powershell
New-ServicePrincipal -AppId "<CLIENT_ID_REJESTRACJI>" -ObjectId "<OBJECT_ID_APLIKACJI_PRZEDSIEBIORSTWA>" -DisplayName "kontakt-smtp"
```

Ponownie sprawdź `Get-ServicePrincipal | Format-List` i ustal dokładnie jeden właściwy wpis. Sprawdź, czy ma już dostęp do skrzynki; jeśli nie, administrator nadaje go tylko tej skrzynce i weryfikuje:

```powershell
Get-MailboxPermission -Identity "pomoc@ebadanie.com" -User "<IDENTITY_WPISU_EXCHANGE>"
Add-MailboxPermission -Identity "pomoc@ebadanie.com" -User "<IDENTITY_WPISU_EXCHANGE>" -AccessRights FullAccess
Get-MailboxPermission -Identity "pomoc@ebadanie.com" -User "<IDENTITY_WPISU_EXCHANGE>"
Disconnect-ExchangeOnline
```

`Add-MailboxPermission` wykonuj tylko, jeśli dostęp nie został już prawidłowo nadany i jego zakres został zaakceptowany. `FullAccess` nie jest `Send As`. Przy zmianie adresu nadawcy sprawdź osobno wymagania Exchange dotyczące `Send As`; nie nadawaj go automatycznie.

### 3. Sprawdź SMTP AUTH

W centrum administracyjnym Microsoft 365: **Użytkownicy → Aktywni użytkownicy → właściwy użytkownik → Poczta → Aplikacje poczty e-mail → Zarządzaj → Uwierzytelniony SMTP**. Sprawdź także ustawienia dzierżawy i obowiązujące polityki.

W Exchange Online PowerShell można odczytać ustawienia:

```powershell
Get-TransportConfig | Format-List SmtpClientAuthenticationDisabled
Get-CASMailbox -Identity "pomoc@ebadanie.com" | Format-List SmtpClientAuthenticationDisabled
```

Wartość skrzynki `False` oznacza włączenie, `True` wyłączenie, a pusta wartość dziedziczenie ustawienia organizacji. Polityki mogą wprowadzać dalsze ograniczenia. Microsoft wskazuje, że Security Defaults wyłączają SMTP AUTH. Jeżeli występuje konflikt, uzgodnij bezpieczną alternatywę z administratorem, zamiast osłabiać zabezpieczenia organizacji.

### 4. Ustaw App Service

W **App Service → Zmienne środowiskowe → Ustawienia aplikacji** dodaj lub sprawdź:

| Nazwa | Wartość |
|---|---|
| `ContactSmtp__TenantId` | Tenant ID dzierżawy |
| `ContactSmtp__ClientId` | Application/Client ID rejestracji pocztowej Entra |
| `ContactSmtp__ManagedIdentityClientId` | Client ID user-assigned managed identity, nie Principal ID |
| `ContactSmtp__Mailbox` | Główny adres skrzynki: `pomoc@ebadanie.com` |

Zapisz w oknie edycji i zastosuj zmiany na stronie ustawień. Po restarcie sprawdź, czy wpisy pozostały oraz czy strona działa. Nie zastępuj niepowiązanych ustawień. Samo zapisanie konfiguracji nie dowodzi, że wysyłka działa.

### 5. Sprawdź działanie

1. Sprawdź możliwość połączenia z `smtp.office365.com:587`, użycie STARTTLS i poprawność federacji oraz uprawnień. Nie loguj tokenu ani treści formularza.
2. Za zgodą użytkownika wyślij wiadomość testową przez **rzeczywisty formularz** i sprawdź jej dotarcie do skrzynki. Przyjęcie przez SMTP nie gwarantuje doręczenia.
3. Uwzględnij ograniczenie formularza: jedna próba na adres klienta na trzy minuty oraz limit całej instancji. Błędne próby także zajmują limit. Liczniki są lokalne dla instancji i resetują się po restarcie; wiarygodność adresu klienta za proxy wymaga osobnego sprawdzenia.
4. Osobny limit przyszłej wysyłki wewnętrznej to trzy próby na minutę, ale zadziała dopiero, gdy przyszła ścieżka wysyłki jawnie go użyje.

## Gdy wysyłka nie działa

- **Brak tokenu:** sprawdź dzierżawę, Client ID aplikacji i tożsamości, przypisanie identity do App Service oraz issuer/subject/audience federacji.
- **Błąd SMTP AUTH:** sprawdź `SMTP.SendAsApp`, zgodę administratora, wpis service principal w Exchange, dostęp do właściwej skrzynki i zasady SMTP AUTH. Nie zakładaj, że nadanie jednego uprawnienia wystarcza.
- **Timeout lub błąd TLS:** sprawdź połączenie wychodzące do portu 587, DNS i STARTTLS; nie wyłączaj weryfikacji certyfikatów.
- **SMTP przyjął, ale nie ma wiadomości:** sprawdź alias, skrzynkę, reguły i śledzenie wiadomości w Exchange; akceptacja nie oznacza doręczenia.
- **Pierwsza próba po zmianach nie działa:** propagacja uprawnień może potrwać, ale jest tylko jedną z hipotez. Sprawdź komunikat i konfigurację, nie uznawaj propagacji za potwierdzoną przyczynę.

## Dokumentacja Microsoft

- [SMTP OAuth i konfiguracja aplikacji Exchange](https://learn.microsoft.com/en-us/exchange/client-developer/legacy-protocols/how-to-authenticate-an-imap-pop-smtp-application-by-using-oauth)
- [Federacja rejestracji aplikacji z managed identity](https://learn.microsoft.com/en-us/entra/workload-id/workload-identity-federation-config-app-trust-managed-identity)
- [Ustawienia SMTP AUTH i Security Defaults](https://learn.microsoft.com/en-us/exchange/clients-and-mobile-in-exchange-online/authenticated-client-smtp-submission)
- [Łączenie z Exchange Online PowerShell](https://learn.microsoft.com/en-us/powershell/exchange/connect-to-exchange-online-powershell)
- [Ustawienia aplikacji App Service](https://learn.microsoft.com/en-us/azure/app-service/configure-common)

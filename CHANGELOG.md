# Changelog

## 1.2.2 - 2026-12-10

- Dodano telemetrię i analitykę **Azure Application Insights** (`Microsoft.ApplicationInsights.AspNetCore` `3.2.0`): konfiguracja serwerowa w `Program.cs` (aktywowana po ustawieniu `ApplicationInsights:ConnectionString` lub `APPLICATIONINSIGHTS_CONNECTION_STRING`) oraz skrypt przeglądarkowy `JavaScriptSnippet` w `Components/App.razor` do zbierania statystyk odwiedzin, żądań HTTP, zależności SQL/HTTP i wyjątków.
- Zaktualizowano wersję projektu w `ebadanie.csproj` do `1.2.2` oraz dokumentację w `README.md`.

## 1.2.1 - 2026-12-10

- Przeprowadzono refaktoryzację zestawu testów (`tests/ebadanie.Tests`): usunięto zbędne i kruche testy powielające dosłowne ciągi tłumaczeń oraz sprawdzające pojedyncze reguły CSS z plików źródłowych (`UkrainianLocalizationTests` zastąpione zwięzłym `LocalizationParityTests`, odchudzone `HomePageTests`, `AboutPageTests`, `ContactPageTests`, `PageLayoutConsistencyTests`, `SurveyIntroductionPageTests`, `InterpersonalCommunicationPageTests`, `AdventCalendarTests`).
- Wydzielono wspólne metody pomocnicze modułu `Eval360` (`Eval360Helpers`: `BuildIdentityKey`, `NormalizeLanguage`, `PickTranslation`) w `Features/Eval360/Infrastructure/Eval360Helpers.cs`, usuwając powtórzenia z `InvitationService` i `EvaluationSurveyService`.
- Zaktualizowano wersję projektu w `ebadanie.csproj` do `1.2.1`.

## 1.2.0 - 2026-12-10

- Otwarto cały moduł demo **Ocena 180/270/360** (`Features/Eval360`) dla wszystkich odwiedzających (`[AllowAnonymous]`) oraz dodano trzeci kafelek prowadzący do oceny wieloźródłowej na stronie startowej (`Index.razor`).
- Dodano spójny układ **Hero** (`.app-page-hero.eval360-hero` bez ramki) wraz z dedykowanymi przezroczystymi grafikami RGBA PNG oraz rozbudowanymi opisami celu każdej z podstron modułu `Eval360`.
- Rozdzielono menu boczne (`MainLayout`) oraz stronę przeglądu (`/eval360`) na część **Panel administratora** oraz **Respondent kwestionariusza** (z dedykowanymi grafikami w lewych kolumnach kart), a także dodano informację ofertową dla klientów w bloku Hero przeglądu (wersja produkcyjna, white-label, szacunkowy koszt wdrożenia i instalacja on-premise/RODO).
- Dodano stronę wejściową portalu respondenta (`/eval360/surveys`, `EvaluatorPortalEntry`) z wejściem kodem dostępu, listą przykładowych respondentów demo (z nazwą relacji w trzecim wierszu), przyciskiem zbiorczego generowania danych testowych i wskazówką oraz bezpośrednim linkiem **„Podgląd raportu”** po ukończeniu samooceny i co najmniej jednej ankiety otoczenia.
- Dodano na stronie wysyłek (`/eval360/admin/invitations`) oraz w widoku ankiet respondenta (`/eval360/surveys/{AccessCode}`) wyeksponowane na czerwono przyciski szybkiego generowania sztucznych odpowiedzi wraz z blokami podpowiedzi oraz ujednolicono odcień przycisków w oknach modalnych Radzena (`site.css`).
- Uzupełniono tłumaczenia wszystkich nowych i zaktualizowanych kluczy dla języków polskiego (`LocalizationResource.pl.resx`), angielskiego (`LocalizationResource.resx`) i ukraińskiego (`LocalizationResource.uk.resx`).
- Zaktualizowano wersję projektu w `ebadanie.csproj` do `1.2.0` oraz wpis w `README.md`.

## 1.0.66 - 2026-12-09

- Zastąpiono słowo „Konfrontacja” słowem „Porównanie” na stronie raportów (`ReportsAdmin`), w generatorze PDF (`ReportPdfService`) oraz w dokumentacji.
- Zlokalizowano interfejs strony raportów oraz eksportu PDF raportu (`ReportPdfService`) dla wszystkich obsługiwanych języków (`pl`, `en`, `uk`) w `LocalizationResource*.resx`.
- Zaktualizowano wersję projektu w `ebadanie.csproj` do `1.0.66`.

## 1.0.65 - 2026-12-09

- Dodano moduł raportowania oceny 180/270/360 (`Features/Eval360/Reports`: `ReportService`, `ReportPdfService`, `/eval360/admin/reports`) oraz pozycję **„Raporty”** w menu bocznym i na stronie przeglądu `/eval360`.
- Dodano tabelę kandydatów z przypisaną samooceną (sortowaną domyślnie po dziale, następnie po nazwisku i imieniu), z filtrem po dziale, wyszukiwarką i wielokrotnym wyborem do generowania raportu indywidualnego lub zagregowanego raportu grupowego.
- Zaimplementowano analizę danych z wyraźnym rozdzieleniem i porównaniem **Średniej otoczenia** (z wyłączeniem samooceny) oraz **Samooceny** w kafelkach Hero i na poziomym wykresie w wierszach, podsumowanie i wykres dla poszczególnych pozycji percepcyjnych, tabelę kompetencji i zachowań (*Otoczenie/Zwierzchnik* i *Samoocena*) oraz dwie anonimowe, alfabetycznie posortowane ramki oceny jakościowej (*Silne strony*, *Obszary rozwojowe*).
- Wszelkie średnie w raportach wyliczane są wyłącznie z ocen standardowych (`RatingLevelKind.Standard`), z pominięciem odmów odpowiedzi i braku obserwacji.
- Dodano eksport raportu do pliku PDF (`ReportPdfService`) z wyeksponowanymi wskaźnikami Hero, spójnymi wykresami w wierszach zabezpieczonymi przed podziałem strony A4 oraz przyciskiem **„Pobierz PDF”**.
- Zaktualizowano wersję projektu w `ebadanie.csproj` do `1.0.65`.

## 1.0.64 - 2026-12-09

- Zlokalizowano generator ankiety papierowej PDF (`PaperSurveyPdfService`) dla języków `pl`, `en` i `uk` (tytuł, nagłówek, legenda skali, nagłówki tabeli i sekcja oceny jakościowej) oraz podłączono bieżący `IStringLocalizer` przy pobieraniu PDF w `EvaluatorSurveys` i `InvitationsAdmin`.
- Uzupełniono pełne tłumaczenia `en` i `uk` w plikach danych startowych (`rating-scales.json`, `relations.json`, `competencies.json`) oraz naprawiono błędny znak na początku `LocalizationResource.uk.resx`.
- Dodano przycisk **„Uzupełnij wszystkie”** na ekranie zaproszeń (`InvitationsAdmin` + `EvaluationSurveyService.FillAllIncompleteRandomAsync`) generujący sztuczne oceny (`3–5`) i przykładowe komentarze jakościowe dla wszystkich nieukończonych ankiet.
- Rozszerzono funkcję **„Wypełnij danymi losowymi”** w `EvaluationSurveyForm` o losowe teksty dla pól *Silne strony* i *Obszary rozwojowe* w aktualnym języku interfejsu (`pl`, `en`, `uk`).

## 1.0.63 - 2026-12-09

- Zlokalizowano treść oraz temat podglądu wiadomości e-mail w `InvitationService.BuildEmailPreview` (`pl`, `en`, `uk`) i powiązano je z modalem zaproszeń w `InvitationsAdmin`.
- Zlokalizowano etykiety typów poziomów skali (`RatingLevelKind`) oraz typów kompetencji (`CompetencyType`) i przełączono widoki administracyjne (`RatingLevelsAdmin`, `CompetenciesAdmin`, `RelationsAdmin`) na ładowanie tłumaczeń zgodnie z bieżącym językiem interfejsu.

## 1.0.62 - 2026-12-09

- Zlokalizowano interfejs wszystkich stron i komponentów modułu `Eval360` (`Eval360Home`, `RatingLevelsAdmin`, `CompetenciesAdmin`, `DepartmentsAdmin`, `RelationsAdmin`, `ParticipantsAdmin`, `InvitationsAdmin`, `InvitationPreviewDialog`, `EvaluatorSurveys`, `EvaluationSurveyForm`) z użyciem `IStringLocalizer<LocalizationResource>`.
- Dodano komplet kluczy `Eval360*` w językach polskim (`LocalizationResource.pl.resx`), angielskim (`LocalizationResource.resx`) oraz ukraińskim (`LocalizationResource.uk.resx`), z zachowaniem terminologii *kwestionariusz* w polskiej wersji językowej.

## 1.0.61 - 2026-12-09

- Rozbudowano ankietę elektroniczną (`EvaluationSurveyForm`) oraz papierowy formularz PDF (`PaperSurveyPdfService`) o dwa pola oceny jakościowej: *Silne strony* i *Obszary rozwojowe*, zapisywane w `ParticipantEvaluator`.
- Przeniesiono standardowe odpowiedzi (1–5) do osobnego wiersza poniżej opcji specjalnych (*Odmowa odpowiedzi*, *Nie mam opinii*) w ankiecie elektronicznej, dodano komunikaty walidacyjne także przy dolnych przyciskach akcji oraz przyciski **„Wypełnij danymi losowymi”** (wartości 3–5) u góry i na dole formularza.
- Dodano funkcję **„Wyczyść wynik”** (`EvaluationSurveyService.ResetSurveyAsync`) na liście ankiet respondenta i w podglądzie ukończonej ankiety, ukryto przycisk **„Pobierz PDF”** dla ukończonych ankiet oraz zastąpiono górny link powrotu w podglądzie przyciskami **„Powrót do listy ankiet”** nad i pod ankietą.
- Rozszerzono panel wysyłki (`/eval360/admin/invitations`) o statystyki postępu prac nad tabelą (wszystkie ankiety, wysłane zaproszenia, ukończone ankiety), kolumnę **„Realizacja”**, automatyczną szerokość kolumn, zbiorczą symulację wysyłki do osób z nieukończonymi ankietami oraz prefiks **„Przypomnienie:”** w tytule wiadomości przy ponownej wysyłce.
- Dodano ikony z lewego menu (oraz nowe ikony dla użytkownika i języków) na kafelkach strony przeglądu `/eval360`.

## 1.0.60 - 2026-12-09

- Dodano generowanie anonimowej ankiety papierowej w formacie PDF (`PaperSurveyPdfService`) dla modułu `Eval360`, z nagłówkiem wskazującym osobę ocenianą i relację z respondentem, legendą skali oraz tabelami kompetencji i zachowań.
- Wyróżniono w ankiecie papierowej kolumny specjalne (*Odmowa odpowiedzi*, *Nie mam opinii*) po lewej stronie z szarym tłem i wyraźną przerwą oddzielającą od kolumn właściwej skali ocen.
- Dodano przyciski **„Pobierz PDF”** na liście ankiet respondenta (`/eval360/surveys/{AccessCode}`) oraz na liście zaproszeń (`/eval360/admin/invitations`), pobierające PDF strumieniowo bezpośrednio z sesji Blazor (`DotNetStreamReference`).

## 1.0.59 - 2026-12-09

- Przeprowadzono refaktoring modułu `Eval180` na `Eval360` w całym kodzie, trasach (`/eval360`), bazie danych (`Eval360`), klasach CSS (`eval360-*`), testach i dokumentacji; w menu bocznym oraz nagłówkach zmieniono teksty na „Ocena 180/270/360” i rozszerzono teksty lead na pełną szerokość bloków.
- Rozszerzono słownik relacji o *Współpracownika* i *Podwładnego* oraz ustawiono w danych startowych wspólnego zwierzchnika (5 ankiet na liście zwierzchnika) i pełny zestaw relacji 360° dla Anny Kowalskiej (15 przypisań dla 11 unikalnych oceniających).
- Dodano ekran zaproszeń i symulacji wysyłki e-mail (`/eval360/admin/invitations`) z kodami dostępu `AccessCode` (skróconymi w tabeli do 8 znaków), podglądem wiadomości oraz modalem wysyłki.
- Dodano portal respondenta (`/eval360/surveys/{AccessCode}`) ze spisem przypisanych ankiet i statusami oraz formularz wypełniania ankiety (`/eval360/surveys/{AccessCode}/fill/{AssignmentId}`) filtrujący kompetencje według działu, z zapisem szkicu i wysyłką ukończonej oceny (`EvaluationAnswer`).

## 1.0.58 - 2026-12-09

- Dodano hierarchiczne zarządzanie uczestnikami oceny 180° (`AssessedParticipant`, `ParticipantEvaluator`) pod `/eval180/admin/participants`, z danymi startowymi dla 5 osób ocenianych i 11 przypisań oceniających (samoocena, zwierzchnik oraz dodatkowa inna relacja).
- Dodano pobieranie szablonu Excel (`GET /eval180/admin/participants/template.xlsx` z 3 przykładowymi pozycjami) oraz import z pliku `.xlsx` (`ParticipantExcelImporter`) z walidacją struktury/wierszy, pomijaniem powtarzających się pozycji i opcjonalnym adresem e-mail (dla wersji papierowej).
- Dodano słownik działów (`Department`) i tabelę wiążącą profile kompetencyjne działów (`CompetencyDepartment`), z wielokrotnym wyborem działów przy edycji kompetencji oraz osobnym ekranem CRUD dla działów (`/eval180/admin/departments`).

## 1.0.57 - 2026-12-09

- Dodano słownik i tabelę relacji oceniających w module `Eval180` (`Relation`, `RelationTranslation`) z flagami `IsBoss` i `IsSelfEsteem`, walidacją unikalności nazw oraz flag specjalnych, a także startowymi pozycjami: *Zwierzchnik*, *Inna relacja*, *Samoocena*.
- Dodano ekran administracyjny `/eval180/admin/relations`, podsumowanie na `/eval180`, pozycję w menu bocznym oraz wielojęzyczne tłumaczenia etykiet flag (`pl`, `en`, `uk`).

## 1.0.56 - 2026-12-09

- Dodano katalog kompetencji i zachowań w module `Eval180` (`Competency`, `Behavior`, `CompetencyType` enum: `Other`, `Soft`, `Technical`) wraz z wielojęzycznymi tłumaczeniami (`pl`, `en`, `uk`), walidacją unikalności nazw/opisów oraz ochroną przed usunięciem kompetencji posiadającej zachowania.
- Dodano ekran administracyjny `/eval180/admin/competencies` z wyszukiwarką, rozwijaną tabelą kompetencji i zagnieżdżonym edytorem zachowań oraz zaktualizowano podsumowanie na `/eval180` i menu boczne.
- Przygotowano startowy zestaw 5 kompetencji po 10 zachowań oparty na psychologii pozytywnej w organizacji biznesowej (`Features/Eval180/SeedData/competencies.json`) oraz jego eksport tekstowy dla zespołu w `docs/eval180-kompetencje-i-zachowania.txt`.
- Zaktualizowano odwołanie `Microsoft.Data.SqlClient` do `7.1.2` w `ebadanie.csproj`, eliminując błąd `NU1605`.

## 1.0.55 - 2026-12-09

- Dodano relację klucza obcego (`FK_RatingLevelTranslations_SupportedLanguages_LanguageCode`, `ON DELETE RESTRICT`) w `Eval180DbContext`, wymuszającą spójność kodów języków na poziomie bazy danych.
- Ujednolicono wygląd stron modułu `Eval180` (`Eval180Home`, `RatingLevelsAdmin`) z resztą aplikacji (karty `app-glass-surface`, cienie, przyciski, nagłówki i komunikaty; poprawiono ikonę `info` dla Material Symbols Outlined).
- Dodano enum `RatingLevelKind` (`Standard`, `Refusal`, `UnableToObserve`) oraz słownik `RatingLevelKinds`, umożliwiający oznaczanie na liście skal pozycji „Odmowa odpowiedzi” i „Brak możliwości obserwacji” na potrzeby przyszłych raportów (z walidacją unikalności typów specjalnych).
- Usunięto sztywny limit długości skali (`0–10`) w walidacji i formularzu administracyjnym oraz zaktualizowano domyślne etykiety `1–5` (od „Nigdy nie spełnia” do „Zawsze spełnia”), pozostawiając `0` i `6` bez zmian.
- Naprawiono brakującą konfigurację `UseRequestLocalization` w teście `EntraSignInFlowTests.OnlyValidMemberTokenCreatesSessionWithAppRoles`.

## 1.0.54 - 2026-12-08

- Rozszerzono domyślną skalę ocen `Eval180` o wartość `0` („Odmowa odpowiedzi”) oraz `6` („Nie mam opinii”), aktualizując seed JSON oraz walidację zakresu (`0–10`).
- Ujednolicono kontrolki w widokach `Eval180` do komponentów Radzen (`RadzenLink`) oraz dodano spójne zaokrąglenia narożników i stany fokusu/hover dla wszystkich kontrolek Radzen (`rz-textbox`, `rz-spinner`, `rz-dropdown`, `rz-button`, `rz-card`, `rz-alert`, `rz-data-grid`).

## 1.0.53 - 2026-12-08

- Ograniczono języki domeny `Eval180` do stałej listy języków aplikacji (`pl`, `en`, `uk`), usuwając ekran administracyjny dodawania i edycji języków (`/eval180/admin/languages`) oraz jego odnośnik w menu.
- Dodano walidację obsługiwanych kodów języków (`pl`, `en`, `uk`) przy zapisie tłumaczeń skali ocen.

## 1.0.52 - 2026-12-08

- Dodano fundament modułu oceny 180° (`Features/Eval180`) w architekturze Vertical Slice, zaprojektowany z myślą o łatwym przenoszeniu do odrębnych rozwiązań klientów (abstrakcja tożsamości `IEval180UserContext` oraz przełączalny backend `Eval180DbContext`).
- Skonfigurowano tryb demo z izolowaną bazą SQLite `:memory:` dla każdej sesji użytkownika, zasilaną przy starcie z plików JSON (`Features/Eval180/SeedData/`) i znikającą po zakończeniu sesji, bez zapisu danych testowych w bazie produkcyjnej.
- Dodano pozycję „Ocena 180°” w lewym menu na poziomie głównym, widoczną wyłącznie dla zalogowanych użytkowników i domyślnie zwiniętą.
- Zaimplementowano pierwszy obszar administracyjny: zarządzanie obsługiwanymi językami (`/eval180/admin/languages`) oraz skalami ocen (`/eval180/admin/rating-scales`), a także ekran przeglądu z funkcją resetu danych demo (`/eval180`).

## 1.0.51 - 2026-12-07

- Wszystkie rozwijalne grupy lewego menu są domyślnie zwinięte, również po bezpośrednim wejściu na podstronę.

## 1.0.50 - 2026-12-07

- Przeniesiono „Kolory umysłu” pod „Kwestionariusze”, a „Komunikację” pod „Ćwiczenia i warsztaty”; obie rozwijane grupy są domyślnie zwinięte.
- Zachowano dotychczasowe adresy i kolejność podstron, w tym zintegrowaną stronę „Kup szkolenie”.

## 1.0.49 - 2026-12-05

- Połączono zawartość Cennika ze stroną „Kup szkolenie” i usunięto osobną pozycję menu; dawny adres Cennika przekierowuje do „Kup szkolenie” bez tworzenia wpisu w historii przeglądarki.
- Etykieta nadrzędnej grupy brzmi „Komunikacja - warsztat”, z odpowiadającymi krótkimi tłumaczeniami w angielskim i ukraińskim.

## 1.0.48 - 2026-12-05

- Dodano pełne tłumaczenia angielskie i ukraińskie materiałów „Komunikacja interpersonalna”, w tym menu, strony, opisy grafiki i ćwiczenia.
- Dodano stronę „Cennik” z jawnym oświadczeniem o bezpłatnym prywatnym i komercyjnym wykorzystaniu materiałów, płatnym prowadzeniem 3-godzinnego warsztatu oraz indywidualną informacją zwrotną z wyceną indywidualną.
- „Kup szkolenie” prowadzi teraz do Cennika, a typowa cena 3000 PLN netto jest jasno opisane jako cena bazowa zależna od uzgodnionego zakresu.

## 1.0.47 - 2026-12-05

- Dodano zagnieżdżony w „Kolorach umysłu” dział „Komunikacja interpersonalna” z landingiem, celami szkolenia, programem, podręcznikiem, ćwiczeniami i informacją o zakupie prowadzenia.
- Opracowano polską treść 3-godzinnego warsztatu oraz dziewięć szczegółowych ćwiczeń z instrukcjami, pytaniami debriefowymi i wariantami.
- Dodano sześć zoptymalizowanych, przezroczystych ilustracji Hero oraz dziesięć przezroczystych miniatur dla sekcji bezpieczeństwa i ćwiczeń, zgodnych z trybem jasnym oraz ciemnym.
- Pozycja „Komunikacja interpersonalna” jest domyślnie zwinięta w menu; po rozwinięciu stan pozostaje zachowany podczas nawigacji po podstronach.
- Na stronie Warsztat miniatury tworzą wąską lewą kolumnę wyrównaną do góry, a całość treści każdego bloku zajmuje szeroką kolumnę po prawej; na małych ekranach układ zachowuje proporcję lub przechodzi do jednej kolumny przy bardzo wąskim widoku.

## 1.0.46 - 2026-12-04

- Poprawiono przeciąganie cech na koniec zestawu oraz zachowanie fokusu przy wielokrotnym przesuwaniu strzałkami.

## 1.0.45 - 2026-12-04

- Pominięto startowe okno kalendarza przy wejściu przez link zaproszenia bez zmiany limitu dziennego lub sesyjnego.
- Tymczasowo ukryto przycisk opisu metody w kwestionariuszu, zachowując stronę opisu w nawigacji.

## 1.0.44 - 2026-12-04

- Poprawiono adresy zaproszeń e-mail na kanoniczną domenę ebadanie.com, zachowując lokalne adresy podczas developmentu.
- Ujednolicono wygląd przycisków rozpoczęcia i rezygnacji z zaproszenia.
- Zwiększono odstęp komunikatu o drukowaniu od przycisku pobierania PDF.
- Umożliwiono ponowne zaproszenie po ukończeniu ankiety i zastąpienie raportu po zakończeniu korekty.

## 1.0.43 - 2026-12-04

- Poprawiono odświeżanie listy po dodaniu zaproszenia i komunikaty o błędach oraz aktywnych filtrach.
- Ujednolicono zaokrąglenia kontrolek i tabeli, poprawiono szerokość wyszukiwania oraz kolory komunikatów.
- Dodano angielskie i ukraińskie tłumaczenia planowania, zaproszeń i powiązanych komunikatów.

## 1.0.42 - 2026-12-04

- Rozszerzono wyszukiwanie planowania o daty UTC utworzenia, ukończenia i ważności kodu oraz identyfikator dostępnego raportu.

## 1.0.41 - 2026-12-04

- Dodano wyszukiwanie na żywo w tabeli planowania badań oraz zwiększono odstęp pod filtrami.
- Zmieniono ilustrację planowania i umieszczono ją po lewej stronie hero na szerszych ekranach.

## 1.0.40 - 2026-12-04

- Ujednolicono wygląd nagłówka i przycisku na stronie planowania oraz dodano ilustrację planowania badań.
- Zastąpiono wybór statusu kontrolką Radzen, zachowując współpracę z tabelą i jej stronicowaniem.

## 1.0.39 - 2026-12-04

- Dodano izolowany profil LocalDB dla planowania badań i instrukcję jawnej migracji oraz weryfikacji bazy.
- Sprawdzono odwrócenie migracji planowania na osobnej bazie testowej z zachowaniem istniejącego raportu.

## 1.0.38 - 2026-12-04

- Dodano planowanie badań MindColors dla zalogowanych pracowników: zaproszenia e-mail, bezpieczne linki, statusy i podgląd ukończonych raportów.
- Dodano roczną retencję danych zaproszeń i powiązanych raportów oraz migrację przygotowaną do osobnego, kontrolowanego wykonania.

## 1.0.37 - 2026-12-04

- Dodano angielskie i ukraińskie tłumaczenia modalu odblokowanych kartek kalendarza adwentowego.

## 1.0.36 - 2026-12-04

- Dodano dostępny modal powiększający odblokowane kartki kalendarza, z datą, perspektywą, treścią, choinką i przyciskiem zamknięcia oraz obsługą klawiatury.

## 1.0.34 - 2026-12-03

- Rozciągnięto końcową sekcję autorefleksji raportu MindColors na całą dostępną szerokość w wersji webowej, z zachowaniem czytelnego układu mobilnego.

## 1.0.33 - 2026-12-03

- Uzupełniono angielskie i ukraińskie tłumaczenia końcowej autorefleksji oraz klocków tematów po akceptacji polskiej wersji.

## 1.0.32 - 2026-12-03

- Przeniesiono link i kod QR na sam koniec raportu PDF oraz rozdzielono kafelki tematów do autorefleksji w wersji webowej i PDF.

## 1.0.31 - 2026-12-03

- Rozszerzono polskie raporty MindColors o końcowe wskazówki do autorefleksji i pastelowe bloki tematów przy opisach kolorów, także w eksporcie PDF i przykładach.

## 1.0.30 - 2026-12-03

- Zastąpiono komunikaty postępu zapisu raportu i generowania PDF szarymi wskaźnikami, zachowując dostępne opisy dla czytników ekranu.

## 1.0.29 - 2026-12-03

- Zablokowano automatyczne migracje i resety bazy danych we wszystkich środowiskach.

## 1.0.28 - 2026-12-03

- Dodano widoczne wskaźniki postępu zapisu raportu z kodem QR i generowania PDF, obsługę błędów oraz lokalizowane komunikaty PL/EN/UK.
- Udostępniono link do kwestionariusza obok strefy czasowej kalendarza również w wersjach EN i UK.

## 1.0.27 - 2026-12-03

- Dodano obok informacji o strefie czasowej przycisk do kwestionariusza Kolorów umysłu, z krótkim hasłem o lepszym rozumieniu kartek.

## 1.0.26 - 2026-12-03

- Ułożono kafelki strony głównej pionowo, z kalendarzem adwentowym na górze; dodano choinkę i poprawiono szerokość tekstu.
- W środowisku deweloperskim okienko powitalne pokazuje się raz na sesję karty; w produkcji zachowano wyświetlanie raz dziennie.
- Usunięto dolny niebieski komunikat o tymczasowych treściach kalendarza.

## 1.0.25 - 2026-12-03

- Przywrócono wspólny układ aplikacji dla kalendarza adwentowego, w tym dostęp do menu i pozostałych stron.

## 1.0.24 - 2026-12-03

- W okienku powitalnym pozostawiono wyłącznie link do kalendarza; nawigacja nie zapisuje zgody ani potwierdzenia zapoznania się.

## 1.0.23 - 2026-12-03

- Zmieniono etykietę przycisku potwierdzenia na „Rozumiem”.

## 1.0.22 - 2026-12-03

- Dodano wyłącznie w języku polskim jawne potwierdzenie zapoznania się z informacją o cookies, zapisane lokalnie i odrębne od zgody; potwierdzenie nie blokuje dostępu do serwisu.

## 1.0.21 - 2026-12-03

- Uproszczono informację o plikach cookie w okienku powitalnym i usunięto pogrubienie z dalszych akapitów.

## 1.0.20 - 2026-12-03

- Powiększono tekst okienka powitalnego i dodano w nim tytuł „Kalendarz adwentowy 2026”.

## 1.0.19 - 2026-12-03

- Dodano lokalizowany, dostępny komunikat powitalny pojawiający się najwyżej raz dziennie z informacją o rzeczywistych plikach cookie; komunikat nie zbiera zgody.
- Dodano autorską ilustrację choinki na stronie kalendarza i w komunikacie powitalnym.

## 1.0.18 - 2026-12-03

- Pokolorowano nazwy perspektyw i numery dni zgodnie z akcentem okienka; dobrano kontrastowe odcienie dla jasnego i ciemnego motywu.
- Zaktualizowano treści 8, 20 i 24 grudnia zgodnie z propozycjami użytkownika i uzupełniono tłumaczenia.

## 1.0.17 - 2026-12-03

- Usunięto przyciski kwestionariusza z otwartych dni kalendarza.
- Zachowano wszystkie treści, kolory oraz daty odkrywania.

## 1.0.16 - 2026-12-03

- Powiązano wpisy każdego dnia z nazwanym kolorem, łącząc humor z perspektywą bez przypisywania cech konkretnym osobom.
- Zlokalizowano kalendarz w językach PL/EN/UK.

## 1.0.15 - 2026-12-03

- Zainspirowano wybrane dni kalendarza humorem o planowaniu, sprawdzaniu szczegółów, wyobraźni i życzliwym wsparciu — bez przypisywania preferencji konkretnym osobom.
- Dodano dopasowane teksty PL/EN/UK; zaktualizowano wersję aplikacji.

## 1.0.14 - 2026-12-03

- Dodano responsywny, dostępny kalendarz adwentowy w językach PL/EN/UK z automatycznym otwieraniem dni według czasu Europe/Warsaw.
- Dodano tymczasowe świąteczne teksty, wyraźne oznaczenia dni zablokowanych, dostęp z menu i strony głównej oraz informację, że blokada nie zapewnia poufności treści.
- Zablokowano reset bazy i automatyczne migracje przy starcie poza środowiskiem Development; zdalny reset testowy nie jest obsługiwany.
- Wyłączono reset developerskiej bazy przy starcie domyślnie; jawnie włączony reset nadal jest ograniczony do LocalDB `EbadanieLocal`.

## 1.0.13 - 2026-12-02

- Dodano przykładowe raporty czterech kolorów z pełnymi odpowiedziami, losowymi pozostałymi rankingami i bez wpływu na bieżącą ankietę.
- Przekierowano anonimowy ruch z `www.ebadanie.com` na `ebadanie.com`, zachowując istniejące sesje, rozpoczęte logowania i obsługę starszych linków raportów.
- Zastosowano fingerprintowane adresy zasobów CSS i skryptu raportu, poprawiono odstęp komunikatu błędu PDF, dopracowano typografię raportu i usunięto obramowania wykresu.
- Dodano eksploracyjną analizę zakresu i ograniczeń MindColors w dokumentacji projektu.

## 1.0.11 - 2026-12-02

- Dopasowano podstawowy akcent i wykres raportu do palety słupków PDF, udostępniając cztery kolory w zmiennych CSS szablonu.
- Przeniesiono nazwę „Kolory umysłu” do osobnego wiersza w nagłówku strony raportu.

## 1.0.10 - 2026-12-02

- Dodano eksport bieżącego i odtworzonego raportu MindColors do PDF w języku ankiety, z wykresem, rekomendacjami, klikalnym odnośnikiem i kodem QR do kwestionariusza.
- Zastosowano układ A4 pionowo z marginesami 2 cm i osadzoną czcionką Noto Sans obsługującą polskie i ukraińskie znaki.
- Dopasowano wygląd raportu PDF do strony: ilustracje obok tekstu, czytelniejsze odstępy i wykres w kolorach grafiki.
- Zastąpiono nieużywaną zależność QuestPDF biblioteką PDFsharp/MigraDoc na licencji MIT.

## 1.0.9 - 2026-12-02

- Wprowadzono kanoniczny adres `ebadanie.com` z przejściową obsługą istniejących sesji i rozpoczętych logowań na `www`.
- Zapewniono pobieranie aktualnego arkusza stylów, aby link w nagłówku menu nie był podkreślony przez starszy CSS w pamięci przeglądarki.
- Zachowano obsługę starszych linków raportów z adresem `www` w formularzu kodu.

## 1.0.8 - 2026-12-02

- Formularze otwierania raportu przyjmują kod dostępu lub skopiowany link do raportu z tej witryny.
- Spłaszczono przycisk wylogowania, dopasowano wysokość przycisków logowania do wyboru języka i zwiększono odstęp od prawej krawędzi.

## 1.0.7 - 2026-12-02

- Udostępniono skróty ankiety zalogowanym użytkownikom także poza Development, z kontrolą aktywnej sesji przy wykonaniu.
- Zmniejszono przyciski logowania i wylogowania w nagłówku.
- Dodano odnośnik do strony głównej w nagłówku lewego menu.

## 1.0.6 - 2026-12-02

- Skonfigurowano katalog kluczy Data Protection poza wdrożeniem i ich szyfrowanie osobnym kluczem Azure Key Vault przez systemową managed identity; poza Development brak poprawnej konfiguracji blokuje start.
- Zaktualizowano `Azure.Identity` do 1.21.0 dla zgodności z biblioteką Key Vault.

## 1.0.5 - 2026-12-02

- Zastąpiono lokalne logowanie formularzowe logowaniem członków jednej organizacji przez Microsoft Entra ID i odczytem ról aplikacji z tokenu.
- Wyłączono lokalne formularze kont oraz endpointy i ekrany zarządzania użytkownikami i rolami; dane Identity w bazie pozostają bez zmian.
- Pozostawiono strony i ankietę publiczne; zasoby chronione zostaną określone później.

## 1.0.4 - 2026-12-02

- Skrócono etykietę developerskiego przycisku potwierdzania zestawów.
- Skorygowano konfigurację Azure: dodano `ReportStorage__PublicBaseUrl`; użytkownik potwierdził działanie zapisu raportu.

## 1.0.3 - 2026-12-02

- Dodano developerskie generowanie losowych odpowiedzi i przejście do raportu.

## 1.0.2 - 2026-12-02

- Dodano wspólny, bezpieczny widok nieoczekiwanych błędów bez menu oraz ochronę odpowiedzi HTTP i interakcji Blazor.
- Uporządkowano wygląd przełącznika zapisu raportu oraz dodano kopiowanie prywatnego linku do raportu.

## 1.0.1 - 2026-12-02

- Rozdzielono definicję domenową ankiety od lokalizowanych treści stron i opisów rekomendacji.
- Ujednolicono reguły rankingów i punktacji oraz rozdzielono wybór rekomendacji od ich lokalizacji.
- Uporządkowano SQL Server, EF Core, migracje i zapis raportów w infrastrukturze wycinka MindColors.
- Powiązano wersję stopki menu bocznego z wersją zestawu aplikacji.

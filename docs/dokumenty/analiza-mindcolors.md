# Analiza eksploracyjna MindColors: czy narzędzie faworyzuje lub pomija cechy?

**Wniosek w skrócie.** W konstrukcji nie widać mechanicznej przewagi wynikającej z liczby pozycji: każdy z czterech kolorów występuje w każdym zestawie dokładnie raz. Są natomiast dwa istotne ograniczenia interpretacji: wymuszony ranking mierzy względną preferencję między czterema cechami, a nie niezależne nasilenie każdej z nich; ponadto treść kolorów łączy różne cechy i ma nierówną walencję. To uzasadnia hipotezę, że niektóre cechy lub sformułowania mogą być wybierane częściej, ale **nie dowodzi, który kolor jest faktycznie preferowany lub niedomierzany**. Do tego potrzebne byłyby odpowiedzi tych samych osób w MindColors i w odpowiednio dobranych, niezależnych miarach.

## Zakres i rodzaj dowodów

Analiza obejmuje bieżącą definicję kwestionariusza, zasady punktacji, polskie opisy i prezentację wyniku w repozytorium. Nie analizowano odpowiedzi uczestników ani danych produkcyjnych; poniższe ustalenia dotyczą projektu narzędzia. Rozróżniam:

- **Fakt mechaniczny** — wynika bezpośrednio z definicji lub kodu.
- **Hipoteza o treści** — wiarygodna możliwość wynikająca z doboru słów, wymagająca sprawdzenia na odpowiedziach.
- **Nieustalone** — wniosek, którego nie można wyciągnąć bez sparowanych danych i walidacji.

## Cel produktu: autorefleksja i komunikacja, nie pomiar

Zgodnie z kierunkiem produktu przekazanym przez użytkownika, MindColors ma pomagać w autorefleksji i rozmowie o różnicach w komunikacji. Cztery opisy mają być prostą instrukcją do zastanowienia się, jak ludzie myślą i działają, a nie „linijką pomiarową” ani etykietą wartości człowieka; różnice między ludźmi nie zmieniają ich równości.

To jest **deklaracja celu i pozycjonowania produktu, nie dowód psychometryczny**. Nie potwierdza trafności, rzetelności, równoważności z Big Five, Hoganem ani DISC/TTI, ani nie rozstrzyga, czy konkretne pytania są wolne od wpływu sformułowań. Wnioski poniżej należy czytać jako audyt mechaniki i treści w służbie refleksji — nie jako próbę uczynienia z narzędzia testu diagnostycznego ani argument przeciw dalszej krytycznej ocenie.

## Co robi obecny kwestionariusz

Każdy z 15 zestawów zawiera po jednej cesze czerwonej, niebieskiej, żółtej i zielonej; walidator wymaga dokładnie 15 zestawów i jednej cechy każdego koloru w każdym zestawie (`Features/MindColors/SurveyDefinitionValidator.cs:11-13,32-34`; przykładowe przypisania w `Features/MindColors/Data/mindcolors.pl.json:9-325`). Użytkownik układa wszystkie cztery cechy od najlepiej do najsłabiej pasującej (`Features/MindColors/Data/mindcolors.pl.json:669`). Punkty za pozycje to 4, 3, 2 i 1 (`Features/MindColors/SurveyAnswerRules.cs:5-14`).

**Równa liczba pozycji wyklucza prostą przewagę konstrukcyjną liczebności.** Każdy kolor może otrzymać od 15 do 60 punktów; wynik prezentowany jako procent jest punktacją podzieloną przez maksimum 60 (`Features/MindColors/SurveyScoring.cs:41-45,65`). Ponieważ każdy zestaw rozdziela łącznie 10 punktów, suma dla czterech kolorów zawsze wynosi 150. W konsekwencji „procent” oznacza procent maksimum, a nie percentyl względem populacji ani niezależny pomiar poziomu cechy. Kolory są współzależne: wyższa pozycja jednego w danym zestawie oznacza niższą pozycję innego.

Poziomy „niski/średni/wysoki” wynikają z progów 34% i 66% (`Features/MindColors/SurveyScoring.cs:5-14`; etykiety: `Features/MindColors/Data/mindcolors.pl.json:720-723`). W przejrzanym kodzie nie ma norm populacyjnych ani uzasadnienia tych progów. Dominujący kolor jest zwracany tylko przy jednoznacznym pierwszym miejscu; remis nie daje jednego dominującego koloru (`Features/MindColors/SurveyScoring.cs:69-73`).

**Implikacja:** obecny wynik odpowiada na pytanie „które z tych czterech opisów względnie bardziej do mnie pasowały?”, a nie „jak wysoki jest mój poziom danej cechy w porównaniu z innymi ludźmi?”. Każdy uczestnik musi też wskazać kolejność, nawet jeśli kilka lub wszystkie cechy pasują podobnie albo żadna nie pasuje.

## Co może zawyżać albo osłabiać wybór cech

Kolory mają rozpoznawalne skupienia, ale nie są czterema czystymi, jednorodnymi konstruktami:

- **Czerwony** skupia sprawczość, dominację, rywalizację, osiąganie wyników, decyzyjność i ryzyko.
- **Niebieski** łączy porządek, dokładność i sumienność z analizą, krytycyzmem, ostrożnością oraz pesymizmem.
- **Żółty** łączy towarzyskość, rozmowność i entuzjazm z wyobraźnią, spontanicznością, otwartością i szybkim nudzeniem się.
- **Zielony** łączy empatię i wspieranie innych z ugodowością, uległością, unikaniem konfliktu, potrzebą bezpieczeństwa i niechęcią do zmian.

To podziały widoczne w mapowaniu cech (`Features/MindColors/Data/mindcolors.pl.json:9-325`) i opowieściach opisujących kolory (`Features/MindColors/Data/mindcolors.pl.json:632-651`), nie wyniki analizy czynnikowej.

**Hipoteza o walencji i porównywalności słów.** W pojedynczych zestawach cechy mogą różnić się atrakcyjnością społeczną albo stopniem jednoznaczności. Przykładowo „stanowczy”, „obiektywny” i „spontaniczny” są zestawione z „unika zmian” (zestaw 4; `Features/MindColors/Data/mindcolors.pl.json:72-92,339-343`); „rozwiązuje problemy”, „pesymistyczny”, „pomysłowy” i „obowiązkowy” (zestaw 10; `Features/MindColors/Data/mindcolors.pl.json:198-218,363-366`); „lubi ryzyko”, „konkretny”, „rozmowny” i „unika konfliktów” (zestaw 15; `Features/MindColors/Data/mindcolors.pl.json:303-325,383-386`). „Uległy”, „chaotyczny” i „pesymistyczny” mogą być odbierane bardziej negatywnie niż część alternatyw. To może wpływać na kolejność niezależnie od tego, jak często zachowanie występuje. Jednocześnie cechy o podobnie dodatnim brzmieniu występują we wszystkich kolorach; z samego przeglądu nie można ogłosić zwycięskiego koloru ani policzyć wielkości efektu.

Równie ważne jest **zróżnicowanie szerokości kategorii**: „zielony” zawiera jednocześnie troskę o innych, unikanie konfliktów i potrzebę stabilności, a „żółty” — zarówno kontaktowość, jak i kreatywność czy spontaniczność. Osoba może wysoko cenić jedną z tych rzeczy, a nie pozostałe, lecz nie może rozdzielić ich wyniku w obrębie koloru. Inne osoby mogą zaś uzyskać podobny kolor z zupełnie innych powodów.

## Ostrożne porównanie z Big Five, Hogan i DISC / TTI

IPIP opisuje pięć szerokich wymiarów Big Five jako ekstrawersję, ugodowość, sumienność, stabilność emocjonalną oraz intelekt/wyobraźnię. W jego przykładowych skalach każda cecha jest mierzona wieloma twierdzeniami ocenianymi niezależnie; klucze uwzględniają pozycje wprost i odwrócone, a wynik skali powstaje przez ich zsumowanie ([IPIP: klucz Big-Five Factor Markers](https://ipip.ori.org/newBigFive5broadKey.htm), [instrukcja punktacji](https://ipip.ori.org/newScoringInstructions.htm)). To inny format niż obowiązkowe porządkowanie czterech opisów.

Można postawić **robocze, niezwalidowane hipotezy o podobieństwie treści**: towarzyskość żółtego przypomina część ekstrawersji, zielony — część ugodowości, niebieski — fragmenty sumienności, a czerwony — sprawczość i asertywność. Nie ma jednak podstaw, by utożsamiać kolory z domenami Big Five. Żółty miesza kontaktowość z wyobraźnią, niebieski miesza sumienność z analitycznością i negatywną emocjonalnością, a zielony — ugodowość z unikaniem konfliktu i stabilnością. W obecnych pozycjach emocjonalna niestabilność i otwartość/intelekt nie są reprezentowane jako wyraźne, wielopozycyjne, niezależne skale.

Hogan opisuje HPI jako narzędzie oparte na modelu pięcioczynnikowym, ale z siedmioma głównymi skalami i podskalami — m.in. Ambition, Sociability, Interpersonal Sensitivity, Prudence i Inquisitive ([oficjalny opis HPI](https://www.hoganassessments.com/assessment/hogan-personality-inventory/); IPIP wymienia HPI wśród narzędzi wywodzących się z pięciu czynników: [multi-construct inventories](https://ipip.ori.org/newMultipleconstructs.htm)). To daje możliwe obszary porównania, nie gotowy klucz przekładający kolor na wynik Hogana. Bez sparowanych wyników nie można stwierdzić, czy MindColors pokrywa którąkolwiek skalę HPI ani w jakim stopniu.

TTI Success Insights opisuje DISC jako cztery **preferowane style zachowania**: Dominance, Influence, Steadiness i Compliance; podkreśla też, że narzędzia różnych wydawców różnią się i że sama etykieta modelu nie określa instrumentu ([strona TTI o DISC](https://www.ttisi.com/assessments/disc/)). Podobieństwa nazw i przykładów — czerwony/Dominance, żółty/Influence, zielony/Steadiness, niebieski/Compliance — są więc analogią do rozmowy, a nie walidacją. W szczególności nie dowodzą, że kolory mierzą te same konstrukty albo że rozkłady wyników powinny być jednakowe. TTI opisuje własny produkt; jego materiały nie są niezależnym potwierdzeniem trafności MindColors.

## Otwarte dane: co mogą, a czego nie mogą powiedzieć

**Pozycje IPIP są w domenie publicznej** i mogą być kopiowane, tłumaczone oraz używane bez uzyskiwania zgody ([IPIP — strona główna](https://ipip.ori.org/)). Nie oznacza to, że każdy zbiór odpowiedzi ma tę samą licencję ani że jego uczestnicy są reprezentatywni. IPIP zaznacza, że nie publikuje uniwersalnych norm i ostrzega przed gotowymi normami bez odpowiedniej populacji odniesienia ([IPIP: norms and data sets](https://ipip.ori.org/newNorms.htm)).

Open-Source Psychometrics Project publikuje anonimowe dane ankietowe, opisując zgodę uczestników na użycie badawcze i dołączane pliki z kodem zmiennych ([surowe dane i opis](https://openpsychometrics.org/_rawdata/)). Sam IPIP ostrzega jednak, że starszy zbiór „BIG5” (19 719 obserwacji) miał niejasne etykiety jednego czynnika i niestandardowy sposób punktacji, a jako lepszy do analizy wskazuje późniejszy zbiór IPIP-FFM z kodownikiem. Każdy konkretny zbiór wymaga więc sprawdzenia kodownika, wersji testu, jakości i warunków użycia; publiczny dostęp nie jest sam w sobie licencją na dowolne ponowne wykorzystanie.

Nawet poprawny zbiór IPIP/Big Five **nie zawiera automatycznie odpowiedzi tych samych osób w MindColors**. Jego rozkładów nie można użyć do odtworzenia kolorów, „przewidzenia” odpowiedzi konkretnych respondentów ani dowiedzenia, że jeden kolor jest niedomierzany. Takie odtworzenie byłoby modelowaną hipotezą. Nie należy też próbować łączyć anonimowych rekordów z innymi źródłami ani identyfikować ich autorów.

## Wnioski i sensowne następne sprawdzenia

1. **Nie ma widocznej przewagi punktowej wynikającej z liczby pozycji na kolor.** Nie oznacza to, że kolory są równie często wybierane ani że ich treść jest równie atrakcyjna.
2. **Najmocniejszym zastrzeżeniem konstrukcyjnym jest interpretacja wymuszonego rankingu.** Wynik jest względny i ipsatywny, a kolory sklejają różne cechy; etykiety „niski/średni/wysoki” mogą być mylone z poziomem normatywnym, którego kod tu nie ustanawia.
3. **Nie da się na obecnych dowodach wskazać koloru, który narzędzie faktycznie preferuje lub pomija.** Jako hipotezy do sprawdzenia wskazałbym wrażliwość rankingu na negatywne/niejednoznaczne słowa oraz niedostatecznie rozdzielone treści: otwartość/intelekt, stabilność emocjonalną i różne aspekty ugodowości.
4. **Najbezpieczniejsza walidacja** to dobrowolny, świadomy pilotaż, w którym te same osoby wypełniają MindColors i wybraną, opisaną wersję miary Big Five (oraz konkretny instrument TTI/Hogan, jeśli są dostępne właściwe prawa i dokumentacja). Analizę należy prowadzić na skalach ciągłych i jawnie określonych hipotezach, a nie przez przypisywanie respondentom kolorów na podstawie opisów. Równolegle niezależni recenzenci mogą ocenić każde słowo pod kątem konstruktu, walencji i zrozumiałości; wyniki tej oceny byłyby audytem treści, nie dowodem trafności psychometrycznej.

Do czasu takiego sprawdzenia narzędzie najlepiej przedstawiać jako **punkt wyjścia do autorefleksji i rozmowy**, zgodnie z obecnym opisem kolorów (`Features/MindColors/Data/mindcolors.pl.json:632-651`), a nie jako równoważnik Big Five, Hogan lub standaryzowanego DISC.

### Źródła

- [IPIP — International Personality Item Pool](https://ipip.ori.org/)
- [IPIP — Big-Five Factor Markers i klucze skal](https://ipip.ori.org/newBigFive5broadKey.htm)
- [IPIP — punktacja skal](https://ipip.ori.org/newScoringInstructions.htm)
- [IPIP — rzetelność i trafność skal](https://ipip.ori.org/ReliabilityValidity.htm)
- [IPIP — normy i zbiory danych](https://ipip.ori.org/newNorms.htm)
- [Hogan Personality Inventory — opis wydawcy](https://www.hoganassessments.com/assessment/hogan-personality-inventory/)
- [TTI Success Insights — DISC, opis wydawcy](https://www.ttisi.com/assessments/disc/)
- [Open-Source Psychometrics Project — surowe dane i opis zbiorów](https://openpsychometrics.org/_rawdata/)

Źródła internetowe sprawdzono 2 grudnia 2026 r. Wnioski o mechanice odnoszą się do plików wskazanych w tekście; oceny możliwego wpływu doboru słów są hipotezami, nie analizą wyników uczestników.

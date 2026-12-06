- Dopisać integracje z innym systemem mailowym
	- Mailpit powinien zostać tylko w formie lokalnej 
	- Dopisac integracje z Mailgun podczas wersji produkcyjnej 
- Napisać ładniejsze formaty maili
	- Uwzględnić branding, logo etc
	- Ustandaryzować wygląd maili 
- Link do zmiany hasła kieruje na dobrą stronę, ale przy próbie zmiany hasła ciągle jest informacja o nieprawidłowym haśle 
	- Możliwe że wynika to z tego że link do zmiany jest zbyt długi 
	  http://localhost:5173/reset-hasla#resetUserId=026a406c-2ce8-4c02-aa42-44fba67655b0&resetToken=Q2ZESjhHWlFSMSt2ak4xQW9mOEZJUmkyTFFtNjV0bjBzZ2prdkFxcjBEdlZhL1lCeUhuSEpYVTNwNmNRcWVKc2l1NzhvekhjemtDVFdETEVsTlpCcTQ3SURzdmcyTFVpcXNQc1dCdC8vVEJUZFhRK1kyeXRDYlJwSHFHWjcyRE1hVE05ay9VN1Yrc1ZTQWxRREwyUVc3MU1Lc0JXVWxNMUVnbHNEZko2blE0ZHpNMjNUZ2dTcHJuSllHU0xKRUtPQU1kYzhoZkJJSm1KWmZNRXhnWVNhTjNlLzFYV08yTW1nckxnWUozZTlNcG9HZTZm.
- urle nie powinny zawierać polskich ścieżek 
	- /reset-hasla 
	- /zaproszenie
	- /transakcje konta etc
- Na resecie hasła powinien być przycisk back z powrotem do logowania a nie sam tekst 
  ![[Pasted image 20261205214638.png]]
	- Dodatkowo dodaj pod Ustaw nowe hasło jakiś tekst w stylu zmiana użytkownika XXX (Może być to jak jest np. w texice walidacji pozytywnej czyli zielony text pod polami do wpisania)
- Przy rejestracji wiadomość co do nieprawidłowości hasła powinna być w formacie 
	- Hasło nieprawidłowe, musi XXX i XXX (w formie bullet points)
	  ![[Pasted image 20261205215112.png]]
- Podcas rejestracji i logowania w plain texcie są wysyłane dane, tak chyba nie powinno być ale nie wiem czy możemy coś z tym zrobić?
  ![[Pasted image 20261205224545.png]]![[Pasted image 20261205215436.png]]
- Na stronie logowania Nie pamiętasz hasła powinno być przyciskiem 
	- ![[Pasted image 20261205215656.png]]
- na ekranie tworzenia pierwszego konta dodaj przy Nazwie portfela, Nazwie pierwszego konta, Typ Konra i saldo początkowe małe znaki zapytania (jako szare ikony), po których na ich najechaniu będzie wyświetlał się toolip z informacją co znaczą te pola 
	  ![[Pasted image 20261205215846.png]]
- Mimo wybranego języka polskiego miesiące wyświetlają się po angielsku a wybieraczka działa po polsku ![[Pasted image 20261205223002.png]]
  ![[Pasted image 20261205222948.png]]
- Walidacja unikatowości kategorii powinna informować że istnieje już główna kategoria, podkategoria a nie na tym poziomie
  ![[Pasted image 20261205223157.png]]
  - W szukaniu po kategoriach dodaj też możliwość odfiltrowania wydatków/przychodów
- Usuń całkowicie tab i widok raporty, ponieważ ma przestarzały layout i na obecną chwile nie jest potrzebny 
- Do limitu kategorii dodaj opis ![[Pasted image 20261205223537.png]]
  - Layout miesięcznych limitów nie wygląda łądnie 
    - Dodaj tooltip ze znakiem zapytania co oznacza miesięczny limit kategorii
    - Przerwa między nagłówkiem a pierwszym rekordem jest spora 
    - Zmień nazwę nagłówka Limit wydatków i wybór miesiąca daj obok niej 
    
    ![[Pasted image 20261205223620.png]]
    
    - Usuń kolumnę opis 
      - jeżeli rekord zawiera opis to dodaj tooltip po najechaniu na który ten opis się pokaże 
      - Opis jeżeli jest pusty nie powinien miec kopiowanej wartości przychód/wydatek 
        ![[Pasted image 20261205224333.png]]
        ![[Pasted image 20261205224210.png]]
  - W sekcji ostatnie operacje na stronie przeglad opis nie powinien by kopiowany do nazwy, tylko jeżeli jest obecny to powinien być tooltip z po najechaniu na którą ma być opis 
	  - ![[Pasted image 20261205224422.png]]
- Na stronie transakcji po naciśnięciu na kolumne powinno sortować po tej kolumnie 
	  - kliknięcie raz descending
	  - dwa ascending
	  - 3 usunięcie sortowania 
	  - jedno sortowanie jednocześnie 
- Na filtrach nie da się wybrać własnego przedziału z zakresu dat na Ui, da się wpisać ręcznie ale po kliknięciu na jakiś dzień kalendarz się zamyka
  ![[Pasted image 20261205225208.png]]
  
- Transfer między kontami, możesz usunąć tą ikonkę z rogu![[Pasted image 20261205224934.png]]
  - na stronie rachunków cyklicznych brakuje informacji czym one właściwie są 
    ![[Pasted image 20261205225303.png]]
    - na powiadomieniach napewno brzydko wygląda lookup do wyboru częstotliwości, powinna być ile wcześniej (dni/miesięcy) i do wyboru lub konkretna data 
      ![[Pasted image 20261205225529.png]]
    - Na powiadomieniach push może być problematyczne do zozumienia dla osób nietechnicznych, powinno być więcej informacji i tooltipów o co chodzi z powiadomieniami 
    - Przycisk zapisz transakcje powinien mieć poprostu napis zapisz + po jego kliknięciu aplikacja dziwnie mruga 
      ![[Pasted image 20261205225813.png]]
      - Udostępnianie jest brzydkie bo przycisk do wyboru ról nie jest wycentrowany oraz przycisk wyślij zaproszenie moim zdaniem powinien być poniżej 
        + powinna być legenda co może właściciel a co może edytujący
        ![[Pasted image 20261205230950.png]]
  - Brakuje też miejsca gdzie osoba zapraszana może sprawdzić czy nie jest gdzieś zaproszona, obecnie jeżeli nie zauważy maila to nigdy nie będzie mogła zobaczyć zaproszenia 
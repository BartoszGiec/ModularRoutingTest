# Weryfikacja architektury (zadanie 11)

Wyniki domykającej weryfikacji prototypu routingu modułowego: testy jednostkowe, testy integracyjne API i scenariusz dodania trzeciego modułu. Podstawa: `tasks/11-verification.md`; ograniczenia zachowania: `docs/edge-cases.md`.

> **Update (milestone_02, zadanie 02 — 2026-12-26):** semantyka statusów zmieniona z fail-open na **fail-closed** (brak statusu = nieaktywny; decyzja 14 spec). Testy jednostkowe: **30/30** (routing 13 — m.in. konflikty ze ścieżkami Core, catch-all wyłączony z walidacji; statuses 5 — + `fetchModuleStatuses` z mockowanym fetch, ścieżka bannera); integracja: **26/26** (+ samonaprawczy scenariusz: przechwycenie `IsEnabled`, brak wiersza → 403, restore z weryfikacją → 200; licznik `skipped` w summary przy braku `sqlcmd`). Po review trzech agentów ( łaty A+C+D; B — banner poza `AppShell` — odłożone jako świadome „as-is"). Sekcje poniżej opisują stan na koniec milestone_01.

> **Update (milestone_02, zadanie 06 — 2026-12-26):** runtime ładowanie modułów FE (decyzje 16-18). Sales = pierwszy moduł ładowany dynamicznie (spike → **global bridge**: artefakt bez gołych importów, React hosta przez `window.__MRT_HOST__`); `GET /api/modules` scala wiersze DB z discovery (plugin bez wiersza = nieaktywny + `webEntryPoint`); `Plugins/<Id>/web/` serwowane statycznie pod `/modules-static/<Id>/` (niezależnie od statusu; `PhysicalFileProvider` = sandbox, traversal 404); Vite proxy obejmuje `/modules-static` (cel: `MRT_API_PROXY`). Walidacja nazwa katalogu vs `manifest.Id` (odłożenie zad. 04) — case-insensitive. Testy backendu: **77/77** (+2: patologiczny `webEntryPoint` bez crashu hosta, brak wycieku `WebAssets` przy nieudanym ładowaniu assembly); testy FE: **53/53** (6 plików; +15 `runtimeLoader`, +5 `findRouteConflict`, +2 `fetchModules`, +1 kontrakt `hostBridge`); integracja: **38/38** (+10: merge `/api/modules`, static serving, sandbox, traversal, dwukierunkowe asercje mostka + limit rozmiaru artefaktu). Pełny browser-look modułu runtime wymaga wiersza `sales` w DB (instalacja — zadanie 07).

> **Update (milestone_02, zadanie 07 — 2026-12-26):** cykl życia modułów (decyzje 12/13/15). **Upsert przy starcie** (decyzja 13): wiersze `Modules` dla wszystkich rejestrowanych modułów (wbudowane + odkryte bez kolizji); brakujące powstają jako **nieaktywne** (fail-closed, decyzja 14), istniejące nie są zmieniane — wybór admina przeżywa restart (dowód: restart z `sales` włączonym). **Migracje modułów** (decyzja 9): runner hosta skanuje też assembly odkrytych modułów — `SalesItems` przestała być uśpiona; awaria migracji = awaria startu (fail-fast; jeden runner nie izoluje stanu per moduł). `ModuleRegistration.FilterCollisions` — czysty helper kolizji plugin↔wbudowany + testy jednostkowe (carry-over zad. 04). Scenariusz manualny (:5091/:5092): upsert → 403 → PATCH 200 → GET 200 (seed = dowód migracji) → wyłączenie → 403; proxy Vite serwuje aktywny moduł (API + asset z mostkiem). Testy backendu: **82/82** (+5 `ModuleRegistrationTests`); testy FE: **53/53** (kontrakt FE bez zmian); integracja: **46/46** (+8: pre-start reset wiersza `sales` sqlcmd = prawdziwy dowód upsertu (decyzja 13) — capture `/api/modules` przed PATCH-em: wiersz utworzony **nieaktywny** (decyzja 14), normalizacyjny PATCH 200; cykl życia sales — enable → 200, seed = dowód migracji (decyzja 9), disable → 403; 403 po restarcie = upsert nie zmienia istniejących wierszy; guard „stale row" z zad. 05 wycofany). Prerequisite browser-looku z zadania 06 zrealizowane (wiersz `sales` + migracja); pełny rendering przeglądarkowy pozostaje po stronie użytkownika (brak toolingu przeglądarkowego w środowisku agenta).

> **Update (milestone_02, zadanie 08 — 2026-12-26):** panel modułów + gate admina (decyzja 45 spec, decyzja 12). `GET /api/modules` rozszerzone o `isDetected` (runtime: wbudowane + odkryte bez kolizji; wiersz DB spoza zbioru = osierocenie — status zachowany, flaga false; `installed` nie przechowywane — fail-fast migracji gwarantuje installed≡detected). Panel FE: badge stanu (Aktywny / Zainstalowany, nieaktywny / Nie wykryty), kontrolowany przełącznik (zablokowany dla osieroconych), komunikat o restarcie hosta przy instalacji; mapowanie `isDetected ?? false` (fail-closed dla starszego payloadu). **Gate API** `PATCH /api/modules/{id}`: `Development` + `Modules:AdminPanelEnabled` (domyślnie `true`; `AdminAccess.IsAllowed` — czysty helper, 4 kombinacje w testach); 403 przed walidacją; odczyty publiczne. Skrypt integracyjny: instance startowane z cwd=katolog buildu (ContentRoot — bez tego `appsettings.json` z flagą nie jest czytane, pierwszy bieg: 15 failures — flaga domyślnie false, bo konfiguracja nie była czytana); scenariusze: flaga off (PATCH 403 + ciało, 403 przed walidacją, stan bez zmian, GET 200) i Production (403; connection string jawnie — user-secrets ładują się tylko w Development, zweryfikowane empirycznie). Testy backendu: **88/88** (+4 `AdminAccessTests`, +2 `ModuleSummaryTests`: osierocenie, ordinalna case-sensitivity); testy FE: **54/54** (+1: payload bez `isDetected` → false); integracja: **56/56** (+10: `isDetected` sales/customers, probe osieroconego wiersza sqlcmd, gate flag-off ×5, gate Production ×2).

> **Update (Sales panel parity — 2026-12-27):** zgłoszenie `.scratch/sales-panel/spec.md` (ikona menu, tabela jak u wbudowanych, strona szczegółów, dodawanie sprzedaży). Re-otwarcie decyzji 17 za zgodą użytkownika: global bridge (`frontend/src/core/hostBridge.ts`) rozszerzony o `router` (useNavigate, useParams) i kontrolowany podzbiór `@mantine/core` (Badge, Button, Group, Paper, Stack, Table, Text, TextInput, Title); plugin vite w `modules/Sales/web` interceptuje oba specyfikatory → artefakt nadal bez gołych importów (~8.2 kB vs limit 20 kB; rozmiar zależy od buildu, więc celowo zaokrąglony; devDeps typów modułu muszą być zsynchronizowane z wersjami hosta przy bumpie — runtime i tak bierze instancję hosta, dryum wpływa tylko na typy). Moduł Sales: strony lista/szczegóły (`/sales/:itemId`)/formularz (`/sales/new`) w lookcie wbudowanych + ikona menu jako inline SVG (`MenuItem.icon` to generyczny `ComponentType` — bez @tabler). Backend: `SalesItemStore.Get` + `GET /api/sales/items/{id:int}` (200/404, kształt jak `CustomersModule`). Testy: backend **90/90** (GET-by-id: constraint `{id:int}` — nie-numeryczny id → 404 bez DB — w `SalesModuleTests`; ścieżki wymagające DB pokrywa integracja), FE **54/54** (asercje kontraktu podzbiórów bridge i tożsamości instancji router/ui dodane do istniejącego testu `hostBridge.test.ts`, licznik bez zmian), integracja **63/63** (+7 łącznie: GET by id 200 + pola, 999999 → 404, POST 201 = ścieżka formularza, cleanup `Script Sale`; needle'y router/ui dla artefaktu; 403 na `/sales/items/{id}` przy wyłączonym module). Blokada środowiskowa w trakcie: instancja użytkownika :5080 blokowała `Plugins/Sales/Sales.dll` (precedens zad. 07 — zatrzymana decyzją użytkownika).

## 1. Testy jednostkowe (vitest)

`npm test` — **25/25** (4 pliki):

- `core/registry.test.ts` (4): rejestracja modułu, throw dla duplikatu id, distinct ids, `getModules` zwraca kopię (mutacja nie wpływa na rejestr).
- `core/routing.test.ts` (10): kolejność scalania, konflikty (ścieżki absolutne, segmenty dynamiczne, zagnieżdżony index), ścieżka statyczna+dynamiczna na tym samym segmencie, trasy redirect bez zmian, wyłączenie modułu usuwa **całe poddrzewo**, konflikt przez prefiks trasy pathless, fail-open.
- `core/menu.test.ts` (8): pusty rejestr, flatten+sort, kolejność w grupie, bezgrupowe pierwsze, grupy alfabetycznie, remisy → kolejność rejestracji, filtrowanie wyłączonych, fail-open.
- `core/statuses.test.ts` (3): `isModuleEnabled` — wartość z mapy, nieznany id → `true`, mapa `null` → `true` (kontrakt fail-open).

## 2. Testy integracyjne API

`scripts/api-integration.sh` (Git Bash; izolowana instancja na :5090, osobny build w `%TEMP%`) — **23/23**:

- Endpoints: `health`, `modules`, `customers`, `products` → 200; nieznany id → 404.
- Walidacje: poprawny POST → 201; brak name/email → 400; ujemna cena → 400.
- Blokowanie modułu: wyłączony → 403 na GET (kolekcja i pojedynczy zasób) oraz POST; `health`/`modules`/`PATCH /api/modules/{id}` działają; PATCH nieznanego modułu → 404; brak `isEnabled` → 400.
- Trwałość: znacznikowy wiersz klienta **przetrzymuje restart instancji**; na koniec skrypt przywraca stany modułów i czyści dane testowe (`sqlcmd DELETE`).

## 3. Scenariusz trzeciego modułu (manualny)

Moduł `notes` (trasa `/notes`, pozycja menu „Notatki", grupa CRM) dodany wyłącznie przez:

- dwa nowe pliki: `frontend/src/modules/notes/NotesModule.tsx` i `NotesPage.tsx`;
- jeden import + `registerModule` w `frontend/src/modules/index.ts` (centralna lista importów dopuszczalna wg CLAUDE.md).

**Zero zmian routera Core** (`App.tsx`, `core/routing.ts`, `core/menu.ts`, `core/registry.ts`) — kryterium akceptacji spełnione.

Pod-scenariusz statusu: moduł frontendowy bez wiersza w tabeli `Modules` jest fail-open (widoczny w menu i routingu, ale nieobecny w Panelu modułów). Do sterowania statusem wymagany jest wiersz:

```sql
INSERT INTO Modules (Name, IsEnabled) VALUES ('notes', 1);
```

Po jego dodaniu moduł pojawia się w Panelu modułów; wyłączenie + F5 daje 404 i zniknięcie pozycji z menu.

Zweryfikowano w przeglądarce (2026-12-23): trasa `/notes` renderuje się, pozycja „Notatki" widoczna w menu; wyłączenie w panelu + F5 daje 404 i zniknięcie pozycji z menu; ponowne włączenie przywraca moduł. Po weryfikacji moduł `notes` został usunięty z repozytorium i bazy (scenariusz odtwarzalny wg powyższych kroków).

## Wnioski

1. **Dodanie modułu = nowy folder + jedna linia w `modules/index.ts`.** Router Core nie wymaga edycji; konflikty tras są wykrywane już na etapie budowania listy tras (testy w `routing.test.ts`).
2. **Baza steruje statusem tylko modułów z wiersza w tabeli `Modules`.** Nowy moduł frontendowy jest widoczny od razu (fail-open dla nieznanych id), ale nie trafi do panelu bez migracji/seedu wiersza.
3. **Fail-open chroni dostępność** — gdy `/api/modules` jest niedostępny, każdy moduł traktowany jest jako włączony, aż do skutecznego pobrania statusów.
4. **Backend niezależnie blokuje API wyłączonych modułów** (403) — wyłączenie nie opiera się wyłącznie na filtrowaniu tras po stronie frontendu.
5. **Zmiana statusu jest trwała** (SQL Server, przetrzymuje restarty) i obowiązuje po odświeżeniu aplikacji — zgodne z decyzjami w CLAUDE.md.

## Ograniczenia weryfikacji

- Skrypt integracyjny wymaga Git Bash, curl, .NET SDK, Node.js/npm (build modułu web Sales) oraz `taskkill`/`netstat` (Windows); `sqlcmd` jest opcjonalny (czyszczenie danych testowych).
- Build `Plugins/Sales` (krok skryptu integracyjnego oraz standardowego `dotnet test`) wymaga, żeby żadna działająca instancja hosta nie trzymała `Plugins/Sales/Sales.dll` w blokadzie zapisu (`Assembly.LoadFrom` blokuje do końca procesu) — uruchomiony `dotnet run` z odkritym pluginem powoduje MSB3021; standardowy obchód: zatrzymanie instancji na czas testów.
- Scenariusz przeglądarkowy pokrywa ścieżki przychylne; przypadki błędów opisuje `docs/edge-cases.md`.
- Brak frameworka E2E (np. Playwright) i testów renderowania React — w prototypie: testy jednostkowe logiki + curl + scenariusz manualny.
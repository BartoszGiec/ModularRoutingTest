# Przypadki brzegowe: routing modułowy

Zachowanie prototypu przy wyłączonych modułach oraz znane ograniczenia. Podstawa: `tasks/10-disabled.md`; decyzje projektowe: `CLAUDE.md`.

## Zachowanie

| Scenariusz | Zachowanie | Implementacja |
|---|---|---|
| Wejście bezpośrednie pod URL wyłączonego modułu (`/customers`, `/products/1`) | Strona 404 — trasa nie istnieje, trafia na catch-all | `getMergedModuleRoutes` filtruje moduły wg statusów (`core/routing.ts`); trasa `{ path: '*' }` w `App.tsx` |
| Odświeżenie (F5) na trasie wyłączonego modułu | 404 po doczytaniu statusów; dev server Vite serwuje `index.html` dla każdej ścieżki | statusy z `GET /api/modules` pobierane przy mount (`App.tsx`) |
| Pozycja menu wyłączonego modułu | Niewidoczna w sidebarze | `getMergedMenuItems` filtruje wg statusów (`core/menu.ts`) |
| Żądanie do API wyłączonego modułu (`GET`/`POST /api/customers`, `/api/products`) | 403 `{"error":"Module 'X' is disabled"}` | middleware w `Program.cs` (`GetBlockedModuleId` + `IsEnabled`) |
| `/api/health`, `GET /api/modules`, `PATCH /api/modules/{id}` | Działają także przy wyłączonych modułach — panel nadal zarządza stanem | middleware blokuje wyłącznie trasy modułów w katalogu |
| `PATCH /api/modules/{id}` poza `Development` lub przy `Modules:AdminPanelEnabled=false` | 403 `{"error":"Admin panel is disabled"}` przed walidacją i dostępem do DB; odczyty (`GET /api/modules`) zostają publiczne | `AdminAccess.IsAllowed` (gate w `Program.cs`) |
| Osierocony wiersz `Modules` (host nie rejestruje takiego modułu — np. seeded `demo` z migracji 202612230001 albo katalog pluginu usunięty po instalacji) | `GET /api/modules`: wiersz zachowuje status, `isDetected=false`; panel: badge „Nie wykryty", przełącznik zablokowany; do ręcznego usunięcia | `ModuleSummaries.Merge` vs zarejestrowane id; `ModulesAdminPage` |
| Zmiana statusu w Panelu modułów | Trwały zapis do tabeli `Modules` (przetrzymuje restarty backendu) | `PATCH /api/modules/{id}` → `SqlModuleStatusRepository.SetEnabled` |
| Otwarta karta ze starymi statusami po zmianie | Strona nadal działa (statusy pobierane tylko przy mount); żądania danych → 403 → Badge „Błąd: HTTP 403"; brak crashu; po F5 → 404 | `App.tsx` (fetch jednorazowy), strony łapią błędy `fetch` |
| Trasa modułu kolidująca ze ścieżką Core (`/` lub `/modules`) | Aplikacja rzuca `Route conflict` przy scalaniu tras (dev console); moduł z własnym catch-all `*` nie koliduje | `coreRoutePaths` (`core/coreRoutes.ts`) + `collectPaths` (`core/routing.ts`); catch-all Core wyłączony z walidacji |
| Błąd pobierania `/api/modules` (backend niedostępny) | Czerwony banner „Nie udało się pobrać statusów modułów…" + wszystkie moduły nieaktywne; Core (dashboard, `/modules`) działa | catch w `App.tsx` → Mantine `Alert`; `isModuleEnabled` fail-closed |

## Ograniczenia

1. **Zmiana statusu obowiązuje po odświeżeniu aplikacji** — świadoma decyzja prototypu (`CLAUDE.md`); brak powiadomień runtime (polling, websocket).
2. **Fail-closed przy nieznanych statusach** (milestone_02, decyzja 14) — moduł bez znanego statusu (nie doczytany, `null`, nieznane id, brak wiersza w tabeli `Modules`) liczy się jako **wyłączony**. Krótka migawka przy starcie: trasy i menu modułów są ukryte przed pobraniem statusów. Gdy `/api/modules` zawiedzie, pojawia się banner, a moduły zostają wyłączone do skutecznego odświeżenia.
3. **Stale statusy otwartych kart** — otwarta aplikacja nie wie o zmianach do czasu F5.
4. **Brak autoryzacji użytkowników** (prototyp bez auth). Gate admina (`Development` + `Modules:AdminPanelEnabled`, zadanie 08) zamyka `PATCH /api/modules/{id}` poza środowiskiem lokalnym, ale to nie tożsamość — każdy z dostępem do portu hosta w `Development` steruje stanem. **Status modułu nie jest mechanizmem autoryzacji**: filtrowanie tras/menu i blokada 403 to sterowanie funkcjonalne, nie zabezpieczenie dostępu do danych ani do endpointów innych modułów.
5. **SPA fallback** — dev server Vite przekierowuje dowolną ścieżkę na `index.html`; produkcyjne serwowanie statyczne wymaga fallbacku po stronie serwera (poza zakresem prototypu).
6. **Brak testów jednostkowych renderowania 404** — logika filtrowania pokryta testami (`core/routing.test.ts`, `core/menu.test.ts`); zachowanie catch-all react-router weryfikowane manualnie (bez `@testing-library/react`).
7. **Banner błędu statusów renderowany poza `AppShell`** — świadome „as-is" dla prototypu (review zadania 02, finding B odłożone decyzją użytkownika; minimalna złożoność z CLAUDE.md). Banner pojawia się nad layoutem na każdej trasie, bez paddingu shella; pozycja nie była weryfikowana renderem (ograniczenie 6). Przeprowadzka do `AppLayout` (np. przez rozszerzenie `ModuleStatusContext` o flagę błędu) do rozważenia przy zadaniach 06/08.
8. **Skip kolizji plugin↔moduł wbudowany pokryty tylko testami jednostkowymi** (milestone_02, zadanie 07) — `ModuleRegistration.FilterCollisions` ma 5 faktów, ale brak scenariusza integracyjnego sadzącego kolidujący plugin (np. manifest o id `customers`); okablowanie w `Program.cs` (brak mapowania endpointów, pominięcie w `/api/modules` i `WebAssets`, log ostrzeżenia) opiera się na semantyce helpera i `ModuleCatalog`. Podobnie bez testu fail-fast błędu migracji modułu (decyzja 9) — wymagałby assembly pluginu z rzucającą migracją; zachowanie udokumentowane w README i komentarzu w `Program.cs`.

## Instrukcja odtworzenia

1. Uruchom backend i frontend: `dotnet run --project backend/Api` oraz `npm run dev` w `frontend`.
2. Wejdź na „Panel modułów" (`/modules`) i wyłącz np. `customers`.
3. F5 — pozycja „Klienci" znika z menu; wejście na `/customers` daje 404.
4. `curl http://localhost:5080/api/customers` → 403; `curl http://localhost:5080/api/health` → 200.
5. Dwie karty: A otwarta na `/customers`, B wyłącza moduł — w A żądania danych zwracają 403 (Badge), a F5 daje 404.
6. Włącz moduł z powrotem → F5 → menu i trasy wracają.
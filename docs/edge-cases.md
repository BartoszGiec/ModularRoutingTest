# Przypadki brzegowe: routing modułowy

Zachowanie prototypu przy wyłączonych modułach oraz znane ograniczenia. Podstawa: `tasks/10-disabled.md`; decyzje projektowe: `CLAUDE.md`.

## Zachowanie

| Scenariusz | Zachowanie | Implementacja |
|---|---|---|
| Wejście bezpośrednie pod URL wyłączonego modułu (`/customers`, `/products/1`) | Strona 404 — trasa nie istnieje, trafia na catch-all | `getMergedModuleRoutes` filtruje moduły wg statusów (`core/routing.ts`); trasa `{ path: '*' }` w `App.tsx` |
| Odświeżenie (F5) na trasie wyłączonego modułu | 404 po doczytaniu statusów; dev server Vite serwuje `index.html` dla każdej ścieżki | statusy z `GET /api/modules` pobierane przy mount (`App.tsx`) |
| Pozycja menu wyłączonego modułu | Niewidoczna w sidebarze | `getMergedMenuItems` filtruje wg statusów (`core/menu.ts`) |
| Żądanie do API wyłączonego modułu (`GET`/`POST /api/customers`, `/api/products`) | 403 `{"error":"Module 'X' is disabled"}` | middleware w `Program.cs` (`GetBlockedModuleId` + `IsEnabled`) |
| `/api/health`, `GET /api/modules`, `PATCH /api/modules/{id}` | Działają także przy wyłączonych modułach — panel nadal zarządza stanem | middleware blokuje wyłącznie segmenty `customers`/`products` |
| Zmiana statusu w Panelu modułów | Trwały zapis do tabeli `Modules` (przetrzymuje restarty backendu) | `PATCH /api/modules/{id}` → `SqlModuleStatusRepository.SetEnabled` |
| Otwarta karta ze starymi statusami po zmianie | Strona nadal działa (statusy pobierane tylko przy mount); żądania danych → 403 → Badge „Błąd: HTTP 403"; brak crashu; po F5 → 404 | `App.tsx` (fetch jednorazowy), strony łapią błędy `fetch` |

## Ograniczenia

1. **Zmiana statusu obowiązuje po odświeżeniu aplikacji** — świadoma decyzja prototypu (`CLAUDE.md`); brak powiadomień runtime (polling, websocket).
2. **Fail-open przy starcie i przy błędzie pobierania statusów** — dopóki statusy są nieznane (`null`), każdy moduł liczy się jako włączony. Możliwa krótka migawka: trasa wyłączonego modułu renderuje się przed doczytaniem statusów, po czym przechodzi w 404.
3. **Stale statusy otwartych kart** — otwarta aplikacja nie wie o zmianach do czasu F5.
4. **Brak autoryzacji** — `PATCH /api/modules/{id}` jest otwarte (prototyp bez auth).
5. **SPA fallback** — dev server Vite przekierowuje dowolną ścieżkę na `index.html`; produkcyjne serwowanie statyczne wymaga fallbacku po stronie serwera (poza zakresem prototypu).
6. **Brak testów jednostkowych renderowania 404** — logika filtrowania pokryta testami (`core/routing.test.ts`, `core/menu.test.ts`); zachowanie catch-all react-router weryfikowane manualnie (bez `@testing-library/react`).

## Instrukcja odtworzenia

1. Uruchom backend i frontend: `dotnet run --project backend/Api` oraz `npm run dev` w `frontend`.
2. Wejdź na „Panel modułów" (`/modules`) i wyłącz np. `customers`.
3. F5 — pozycja „Klienci" znika z menu; wejście na `/customers` daje 404.
4. `curl http://localhost:5080/api/customers` → 403; `curl http://localhost:5080/api/health` → 200.
5. Dwie karty: A otwarta na `/customers`, B wyłącza moduł — w A żądania danych zwracają 403 (Badge), a F5 daje 404.
6. Włącz moduł z powrotem → F5 → menu i trasy wracają.
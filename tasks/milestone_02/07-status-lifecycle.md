# 07. Cykl życia

Status: done

## Zakres
Rozdziel wykryty, zainstalowany i aktywny. Zdefiniuj instalację, migracje i restart, walidację zależności oraz zachowanie po wyłączeniu. Na prototypie instalacja i aktywacja przy restarcie; bez automatycznego usuwania danych.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki

Wykonane 2026-12-26.

### Implementacja

- **Upsert przy starcie (decyzja 13)**: `IModuleStatusRepository.InsertMissing` + implementacja SQL (`IF NOT EXISTS ... INSERT ... 0`) — wiersz `Modules` powstaje dla każdego rejestrowanego modułu (wbudowane + odkryte bez kolizji); brakujące wiersze jako nieaktywne (fail-closed, decyzja 14); istniejące wiersze nigdy niezmieniane (wybór admina przeżywa restart). Wywoływany po `EnsureDatabaseExists` + `MigrateUp`. Seed 202612230001 celowo nietknięty (D-A; osierocony wiersz `demo` — znane ograniczenie prototypu).
- **Migracje modułów (decyzja 9)**: runner hosta skanuje też assembly odkrytych modułów (`ScanIn` dla modułów podlegających rejestracji) — `SalesItems` (202612260001) przestała być uśpiona; awaria migracji = awaria startu (fail-fast — jeden runner nie izoluje stanu per moduł). D1: Sales czyta well-known klucz connection stringa leniwie z konfiguracji hosta (komentarz w `SalesModule.cs`).
- **Collision-skip**: `ModuleRegistration.FilterCollisions` — czysty helper (porównanie ordinalne, zachowanie kolejności i referencji instancji); `Program.cs` liczy kolizje względem id wbudowanych (katalog jeszcze pusty), loguje wykluczone po referencjach; moduł z kolizją nie jest rejestrowany (brak endpointów, pominięcie w `/api/modules` i `WebAssets`).
- **Dokumentacja (L6)**: README (akapit cyklu życia: detected/installed/active; decyzje 12/13/14/15/9-D1), komentarz w `vite.config.ts`, wpis w `docs/verification.md`, ograniczenie #8 w `docs/edge-cases.md`.

### Post-Implementation Review (5 cykli)

- **Cykl 1**: findings C4 (code — precyzja doc-comment helpera) i T1–T4 (testy — prawdziwy dowód upsertu, determinizm, asercja po restarcie, test braku deduplikacji discovered-vs-discovered); łaty naniesione.
- **Cykl 2**: architecture APPROVED; code CHANGES REQUIRED — nieaktualne liczniki w `docs/verification.md` (naprawione: 82/82, 46/46) i komentarz 404 vs 403 w skrypcie (naprawiony: 404 = brak trasy w katalogu, brak wiersza = 403 fail-closed); nit nieatomowości `InsertMissing` — świadomie przyjęty (single-process start, 3-4 id, minimalna złożoność).
- **Cykl 3**: architecture i code APPROVED; test CHANGES REQUIRED — **M1**: normalizacyjny PATCH przed asercją `/api/modules` po cichu niweczył dowód „utworzony nieaktywny". Łata: flaga `SALES_ROW_RESET` (reset pre-start przez sqlcmd) + capture `/api/modules` przed PATCH-em; `docs/edge-cases.md` #8 (luki kolizji i fail-fast migracji — udokumentowane).
- **Cykl 4**: wszystkie APPROVED — M1 zweryfikowany testem mutacyjnym (`VALUES (@name, 1)` w kopii roboczej → 45 passed + 1 failed, exit 1, pada dokładnie nowa asercja).
- **Cykl 5**: wszystkie APPROVED po trzech poprawkach kosmetycznych (nagłówek sqlcmd-optional, WARN fresh-DB, nazwa checku „(SalesItems table present)"). Dwie opcjonalne Low-notatki przyjęte bez zmian (atrybacja przyczyny w WARN; czułość komentarza restart-403).

### Testy

- Backend jednostkowe: **82/82** (77 → 82: +5 `ModuleRegistrationTests` — wykluczenie kolizji z `Assert.Same`/kolejnością, brak zarejestrowanych id, wszystkie kolizje, brak deduplikacji discovered-vs-discovered, null arguments).
- Frontend: vitest **53/53** (kod FE bez zmian — wyłącznie komentarz w `vite.config.ts`).
- Integracja API (własna instancja :5090): **46/46** (38 → 46; 0 failed, 0 skipped) — reset wiersza `sales` pre-start (sqlcmd) + capture przed PATCH = dowód upsertu i domyślnego nieaktywnego stanu; cykl życia (enable 200, seed = dowód migracji, disable 403); 403 po restarcie (istniejące wiersze nietknięte przez upsert).
- Środowisko: instancja użytkownika na :5080 zatrzymana na czas testów (blokowała `Plugins/Sales/Sales.dll` i `backend/Api/bin` — decyzja użytkownika); :5173 nietknięta. Po wznowieniu :5080 instancja użytkownika zadziała na kodzie zadania 07.

### Odłożenia (do 08/09)

- **09**: integracyjne pokrycie collision-skip (sadzenie kolidującego pluginu) i fail-fast błędu migracji modułu — udokumentowane w `docs/edge-cases.md` #8; opcjonalne szlify skryptu (WARN „commonly a fresh DB"; czułość komentarza restart-403); utwardzenie `wait_ready` (`curl -f` — pre-existing); osierocony wiersz `demo` (D-A) — możliwy wpis do edge-cases; user-side: usunięcie `Plugins/Sales/net10.0` (carry-over z zad. 05).
- **08**: panel admina — natychmiastowe oddziaływanie na stan modułów; PATCH bez wiersza → 404 pozostaje przypadkiem brzegowym (upsert gwarantuje wiersze wszystkich modułów podlegających rejestracji).
- Browser-look runtime modułu Sales: prerekwizyty z zad. 06 spełnione (wiersz `sales` + migracja); pełny rendering po stronie użytkownika (brak toolingu przeglądarkowego w środowisku agenta).

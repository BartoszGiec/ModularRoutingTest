# 02. Statusy i konflikty

Status: done

## Zakres
Zmień brak statusu na nieaktywny, błąd API pokaż w UI, Core pozostaje dostępny. Sprawdzaj konflikty tras z Core (bez catch-all), dodaj testy. Nie traktuj statusu modułu jako autoryzacji.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki (2026-12-26)

Realizacja decyzji 14 i 19 ze spec (`.scratch/milestone-02/spec.md`). Kod:

- **Fail-closed backend**: `SqlModuleStatusRepository.IsEnabled` — `result is true` (brak wiersza = wyłączony; wcześniej `result is null || (bool)result`).
- **Fail-closed frontend**: `isModuleEnabled` — `?? false` (`core/statuses.ts`).
- **Błąd API w UI**: `App.tsx` — stan `statusesError` + Mantine `Alert` przy błędzie fetch; statusy `null` → moduły nieaktywne; trasy Core (`/`, `/modules`) renderują się niezmiennie.
- **Konflikty tras z Core**: nowe `core/coreRoutes.ts` (`coreRoutePaths`: `/`, `/modules` — jedno źródło dla `App.tsx` i walidacji); `routing.ts` rejestruje ścieżki Core pod syntetycznym właścicielem `core`; catch-all `*` wyłączony z walidacji (decyzja 19). Moduł z własnym `*` nie koliduje.
- **Status ≠ autoryzacja**: doprecyzowane w `docs/edge-cases.md` (ograniczenie 4) + nowe wiersze tabeli (konflikt z Core, banner błędu).

Testy (przepisane z utrwalonego fail-open):

- FE vitest: **28/28 pass** (routing 13: +konflikt z `/modules`, +konflikt z `/`, +wildcard dozwolony, null → pusta lista; menu/statuses: fail-closed). `tsc -b` czysty; `vite build` do temp OK.
- Integracja `scripts/api-integration.sh` (:5090): **25/25 pass** — nowe scenariusze E2E: `DELETE FROM Modules WHERE Name='customers'` → `GET /api/customers` = 403 (dowód fail-closed backendu), restore → 200. Scenariusz guardowany `sqlcmd` (cel potwierdzony: `(localdb)\MSSQLLocalDB` / `ModularRoutingTest`).
- `docs/verification.md`: notka update (historyczne sekcje milestone_01 bez zmian).

Ograniczenia: brak testów jednostkowych backendu do czasu zadania 03 (decision 19 — nowy projekt `Api.Tests`); flicker tras moduowych przed resolve fetcha (akceptowalny, odnotowany w edge-cases 2); wyjątek SQL wciąż rzucany (500) — obsługa błędów DB poza zakresem prototypu.

## Review trzech agentów i łaty (2026-12-26)

Review zmian (code-reviewer, architecture-reviewer, test-reviewer — równolegle, read-only). Zbieżne znaleziska: kod produkcyjny bez bugów logiki, zgodny z decyzjami 14/19; ryzyka skupione na scenariuszu sqlcmd i pokryciu bannera. Werdykty: CHANGES REQUIRED (script) / APPROVED z uwagami / ACCEPT (testy faktycznie uruchomione: 28/28, tsc 0, 25/25, stan DB czysty).

Zatwierdzone łaty (decyzja użytkownika: „Napraw A+C+D, potem commit"):

- **A (important, 3/3 agentów)** — scenariusz sqlcmd samonaprawczy: przechwycenie oryginalnego `IsEnabled` przed DELETE, restore dokładnie tą wartością z weryfikacją (`COUNT(*)` + kod wyjścia sqlcmd), jawne FAIL/SKIP przy niepowodzeniu, usunięcie `sqlcmd_quiet` (duplikat `sql()`).
- **C (important)** — licznik `SKIPPED` w summary skryptu (`"N passed, M failed, K skipped"`); nagłówkowy komentarz sqlcmd opisany.
- **D (important)** — testy `fetchModuleStatuses` z mockowanym fetch (mapowanie payloadu + throw na `!response.ok` — ścieżka, na której stoi banner). FE: 28/28 → **30/30**; integracja: 25/25 → **26/26** (scenariusz: 3 asercje), oba zbiegi ponownie zielone.
- **B (banner poza `AppShell`)** — odłożone jako świadome „as-is" dla prototypu (minimalna złożoność, CLAUDE.md); do rozważenia przy zadaniu 06/08 (layout/runtime modułów FE).

Nity niepoprawione (odnotowane): duplikacja helpera `enabled(...)` w testach; Sidebar nie konsumuje `coreRoutePaths`; walidacja konfliktów tylko dla modułów aktywnych; nieutrwale scenariusze graniczne (pathless top-level, `/modules/xyz`); komunikat `claimed by modules "core"`; `normalizePath` bez końcowego ukośnika (pre-existing).

Uwaga sequencyjna do zadań 03/07 (architecture-reviewer): po fail-closed moduł FE bez wiersza w `Modules` jest trwale nieaktywny — upsert z decyzji 13 musi wylądować przed dodaniem nowego modułu (Sales).

Decyzja użytkownika (2026-12-26): zadanie 02 zamknięte bez drugiego cyklu review (cycle 1 + łaty A+C+D uznane za wystarczające). Obowiązkowy sekwencyjny proces Post-Implementation Review z CLAUDE.md obowiązuje od kolejnych zadań.

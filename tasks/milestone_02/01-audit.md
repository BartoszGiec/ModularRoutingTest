# 01. Audyt i decyzje

Status: done

## Zakres
Sprawdź aktualny kod, status milestone_01 i testy. Zweryfikuj fail-open, hardkodowane API, konflikty z Core i rejestrację. Zaproponuj zakres zmian; nie zmieniaj kodu przed akceptacją.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki audytu (2026-12-26)

Decyzje zmian: `.scratch/milestone-02/spec.md` (19 decyzji zatwierdzonych w sesji grillingu). Audyt zweryfikował cztery obszary; kodu nie zmieniano.

1. **Fail-open** (potwierdzony, obie strony):
   - backend: `backend/Api/Modules/SqlModuleStatusRepository.cs:30-32` — `result is null || (bool)result`, brak wiersza w `Modules` = aktywny; wyjątek SQL nieobsługiwany.
   - frontend: `frontend/src/core/statuses.ts:13-15` (`?? true`), `frontend/src/App.tsx:12-19` (błąd fetch → `null` → wszystko aktywne, statusy tylko przy mount).
   - testy utrwalające semantykę fail-open: `statuses.test.ts:15-23`, `routing.test.ts:72-77`, `menu.test.ts:85-89` (do przepisywania w zadaniu 02).
2. **Hardkodowane API** (potwierdzone):
   - `backend/Api/Program.cs:126-135` — literal `segments[1] is "customers" or "products"` w `GetBlockedModuleId`;
   - `Program.cs:36-47` — middleware blokujący (403); `Program.cs:69-105` — endpointy customers/products w hostcu;
   - `backend/Api/Migrations/202612230001_CreateModules.cs:14-17` — sztywny seed `Modules` (demo, customers, products);
   - `frontend/src/layout/Sidebar.tsx:9-10` — Dashboard i „Panel modułów" hardkodowane;
   - `frontend/src/modules/index.ts:1-8` — statyczne importy/registerModule.
3. **Konflikty tras z Core** (potwierdzone): `frontend/src/core/routing.ts:21-48` (`collectPaths`) zna tylko trasy modułów; trasy Core (`/`, `/modules`, catch-all `*` w `App.tsx:21-31`) poza walidacją → kolizje moduł↔Core niewykrywane.
4. **Rejestracja** (potwierdzona): FE — rejestr z throw przy duplikacie id (`core/registry.ts:3-18`), kontrakt `core/module.ts:4-16`; BE — brak kontraktu modułu, DI same singletony repozytoriów (`Program.cs:14-16`), brak katalogu `Plugins/` i projektów class library. Brak backendowego projektu testowego.
5. **Status milestone_01**: wszystkie 11 plików `tasks/milestone_01/*.md` = `Status: done`.

### Testy (wyniki)
- FE vitest (`npm test` w `frontend/`): **25/25 pass** (4 pliki: registry, routing, menu, statuses).
- Integracja `scripts/api-integration.sh` (własna instancja :5090, build do temp): **23/23 pass** — health, endpoints, walidacje 400/404, blokowanie 403, PATCH, trwałość po resecie.
- Ograniczenia: brak testów jednostkowych backendu (powstanie w zadaniu 03 wg spec, decyzja 19); brak E2E/renderingu React (odnotowane wcześniej w `docs/verification.md:50-54`).

### Sprzeczności z decyzjami
Nie wykryto. Zakres zmian = spec (19 decyzji); zadanie 02 jako pierwsze realizuje decyzje 14 (fail-closed) i 19 (konflikty tras z Core).

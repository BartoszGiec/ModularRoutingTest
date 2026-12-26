# Spec: milestone_02 — routing modułowy (backend plugins + frontend runtime)

Status: ready-for-agent

Decyzje zatwierdzone przez użytkownika w sesji grillingu 2026-12-26. Plan per zadanie (tasks/milestone_02/) pozostaje otwarty — decyzje poniżej są punktem wyjścia; re-otwarcie wymaga zgody użytkownika (wyjątek: rzeczywista sprzeczność lub techniczny blocker).

## Kontekst

milestone_01 (statyczna rejestracja modułów FE, tabela `Modules` w DB, fail-open, panel admina) jest ukończony. milestone_02 ma: usunąć hardkodowanie modułów z backendu, wprowadzić współdzielony kontrakt, discovery pluginów z katalogu `Plugins/`, moduł Sales jako niezależną class library, runtime ładowanie modułów JS, semantykę detected/installed/active oraz fail-closed statusy. źródłem prawdy o zakresie zadań jest `tasks/milestone_02/01-audit.md` … `09-verification.md`.

## Decyzje (19)

### Proces
1. Grill obejmuje cały milestone_02 (9 zadań).
2. Plan per zadanie jest otwarty: decyzje poniżej nie są zamknięte na stale — przy zadaniu można je re-otworzyć za zgodą użytkownika.

### Backend
3. **Kontrakt**: nowy projekt `ModularRouting.Contracts` (np. `backend/contracts/`), referencjonowany przez `Api` i każdy moduł. Bez refleksji, bez shared-source.
4. **Wbudowane moduły**: customers/products zostają endpointami hosta `Api`, ale rejestrują się przez ten sam kontrakt co moduły z `Plugins/` (jawista lista rejestracji w hostu). Middleware/pytanie o status idzie przez rejestr, nie przez literały.
5. **Manifest**: `Plugins/<Id>/manifest.json` z polami `id`, `version`, `hostVersionRange`, `entryAssembly`. Walidacja przy starcie: format ID, duplikaty, zgodność wersji hosta. Brak DLL / nieprawidłowy manifest → moduł pominięty z komunikatem (nie crash hosta).
6. **Mapowanie endpoint→moduł** żyje w kontrakcie/DI (rejestracja typu `MapModuleEndpoints(id, ...)`); manifest tylko identyfikuje i waliduje moduł.
7. **Katalog Plugins**: `<repo>/Plugins/<Id>/` — jeden katalog na moduł: assembly entry + `manifest.json` + `web/` (zasoby FE). Ścieżka konfigurowalna przez appsettings (`Modules:PluginsPath`); katalog gitignored (artefakty buildu).
8. **Wersjonowanie**: hostVersion = wersja assembly `Api`; prosty własny matcher zakresów typu `1.x` / `1.2.x` (kilka linii kodu, zero zależności — CLAUDE.md).
9. **Migracje modułów**: runner FluentMigrator hosta wykonuje migracje z assembly wykrytych modułów przy instalacji. Moduł nie zna connection stringa i nie uruchamia własnego runnera.

### Sales (zadania 05/07)
10. Sales = niezależny projekt class library w `modules/Sales`; build do `Plugins/Sales`; bez `ProjectReference` z hosta do Sales.
11. Sales ma własną tabelę (np. `SalesItem`) + migrację FluentMigrator i prosty endpoint — zadanie 07 (instalacja, migracje, restart) ma realny obiekt.

### Statusy i cykl życia (02/06/07)
12. `detected` = manifest zwalidowany; `installed` = detected + zależności + migracje; `active` = installed + włączony. detected/installed wyliczane w runtime; **DB przechowuje tylko `active`**.
13. Sztywny seed `Modules` (migracja `202612230001`) zastąpiony upsertem wykrytych modułów przy starcie — bez ręcznych INSERT-ów.
14. Brak statusu = **nieaktywny** (fail-closed). Kontrakt zmieniany po obu stronach: `SqlModuleStatusRepository.IsEnabled` (`result is null || (bool)result` → false) oraz `isModuleEnabled` (`?? true` → `?? false`). Błąd API statusów widoczny w UI; Core (dashboard, `/modules`) pozostaje dostępny.
15. Instalacja i aktywacja effectywne po restarcie; brak hot reload; brak automatycznego usuwania danych przy wyłączeniu.

### Frontend (06)
16. Istniejące moduły FE (customers/products/demo) zostają zarejestrowane statycznie w `modules/index.ts`; **Sales to pierwszy moduł ładowany runtime** przez ESM.
17. Format modułów JS — spike z górnym kryterium decyzji: (i) bez zmian konfiguracji bundlera hosta, (ii) jedna współdzielona instancja React, (iii) brak importu Sales w centralnym `index.ts`. Przewidywany winner: native ESM ładowane dynamicznie; ostateczność decyzji po spike'u.
18. **Discovery/serwing JS**: `GET /api/modules` zwraca też entry point zasobów FE; backend udostępnia statycznie `Plugins/<Id>/web/` (np. `/modules-static/...`); host ładuje moduł dynamicznym `import()`. Vite proxy kieruje te ścieżki do backendu. Jedno źródło prawdy = discovery backendu; bez statycznego `plugins.json`.
19. Walidacja konfliktów tras obejmuje trasy Core (dashboard `/`, `/modules`) — **bez catch-all `*`**. Dziś `collectPaths` w `routing.ts` zna tylko trasy modułów.

### Testy i bezpieczeństwo (03/08)
- Backend: **xUnit, jeden projekt testowy** `backend/Api.Tests` — kontrakt, discovery (brak DLL, duplikat ID, zła wersja hosta), middleware (rejestr zamiast literałów), statusy. plus istniejący `scripts/api-integration.sh` i vitest FE.
- Testy FE utrwalające obecny fail-open (`statuses.test.ts:15-23`, `routing.test.ts:72-77`, `menu.test.ts:85-89`) są **przepisywane** na semantykę fail-closed.
- Panel admina i `PATCH /api/modules/{id}`: gate po `ASPNETCORE_ENVIRONMENT == Development` + flaga `Modules:AdminPanelEnabled` (appsettings). Dotyczy API, nie tylko UI. Panel pokazuje wykryte moduły i stan instalacji; API respektuje stan.

## Fakty z eksploracji (zweryfikowane 2026-12-26)

- Backend to monolit: jeden projekt `backend/Api/Api.csproj` (net10.0, FluentMigrator.Runner 8.0.1); brak `ProjectReference`, brak katalogu `modules/`.
- Hardkodowanie modułów:
  - `backend/Api/Program.cs:126-135` — `GetBlockedModuleId`: literal `segments[1] is "customers" or "products"`.
  - `backend/Api/Program.cs:36-47` — middleware blokujący (403 + JSON `{error:"Module 'X' is disabled"}`).
  - `backend/Api/Program.cs:69-105` — endpointy customers/products wbudowane w hosta.
  - `backend/Api/Migrations/202612230001_CreateModules.cs:14-17` — sztywny seed `Modules` (demo, customers, products); `IsEnabled` default `true`.
- Fail-open backend: `backend/Api/Modules/SqlModuleStatusRepository.cs:30-32` — `result is null || (bool)result` z komentarzem "Fail-open: an unknown module is treated as enabled". Brak obsługi wyjątku SQL (błąd połączenia rzuci wyjątek).
- Fail-open frontend: `frontend/src/core/statuses.ts:13-15` — `?? true`; `frontend/src/App.tsx:12-19` — błąd fetch → `setStatuses(null)` → wszystko aktywne; statusy pobierane tylko przy mount.
- Rejestracja FE: `frontend/src/modules/index.ts:1-8` — 3 statyczne importy + `registerModule`; kontrakt `frontend/src/core/module.ts:4-16` (`FrontendModule {id, routes, menu}`); rejestr `frontend/src/core/registry.ts:3-18` (throw przy duplikacie id).
- Trasy Core: `frontend/src/App.tsx:21-31` — `/`, `/modules` hardkodowane, catch-all `*` na `App.tsx:29`; `frontend/src/core/routing.ts:21-48` (`collectPaths`) nie dostaje tras Core → kolizje moduł↔Core niewykrywane.
- Menu: `frontend/src/layout/Sidebar.tsx:9-10` — Dashboard i „Panel modułów" hardkodowane.
- API statusów: `GET /api/modules` (`Program.cs:51-52`), `PATCH /api/modules/{id}` (`Program.cs:54-67`, nieautoryzowany — `docs/edge-cases.md:22`).
- Testy: backend — **brak projektu testowego**; FE — vitest, 4 pliki, 25 testów (`registry/routing/menu/statuses.test.ts`); integracja — `scripts/api-integration.sh` (bash+curl, własna instancja na :5090, 23 asercje wg `docs/verification.md`). Brak E2E/renderowania React (odnotowane w `docs/verification.md:50-54`).
- milestone_01: wszystkie 11 plików `tasks/milestone_01/*.md` ma `Status: done`.
- Porty: API :5080 (`launchSettings.json:8`), Vite dev :5173, proxy `/api` → :5080 (`vite.config.ts:7-9`).

## Środowisko weryfikacji

- Nie tykać instancji użytkownika na :5080 (API) i :5173 (Vite dev); własna instancja API na :5090; build FE do katalogu temp.
- SQL Server lokalny; connection string przez user-secrets (`ConnectionStrings:ModularRoutingTest`, projekt `backend/Api`).

## Poza zakresem (CLAUDE.md)

- Bez logowania i uprawnień; bez kart roboczych; bez runtime plugin loading poza katalogiem `Plugins/` (zmiana statusu obowiązuje po odświeżeniu); bez automatycznego usuwania danych.

## Comments

- 2026-12-26: zadanie 01-audit wykonane — wyniki w `tasks/milestone_02/01-audit.md`; testy FE 25/25 pass, integracja :5090 23/23 pass; brak sprzeczności z decyzjami.
- 2026-12-26: zadanie 02-statuses wykonane (decyzje 14, 19) — wyniki w `tasks/milestone_02/02-statuses.md`; FE 28/28, integracja 25/25 (+scenariusz sqlcmd fail-closed).
- 2026-12-26: review 3 agentów zadania 02; łaty A (samoprawczy scenariusz sqlcmd) + C (licznik SKIPPED) + D (testy fetchModuleStatuses) naniesione i zielone: FE 30/30, integracja 26/26; B (banner poza AppShell) odłożone jako świadome as-is.
- 2026-12-26: decyzja użytkownika — zadanie 02 zamknięte bez cyklu 2 review; proces Post-Implementation Review z CLAUDE.md (sekwencyjny, do APPROVED) stosowany od zadania 03 wzwyż.
- 2026-12-26: zadanie 03-backend-contract wykonane (decyzje 3, 4, 6, 19) — kontrakt `ModularRouting.Contracts` (backend/contracts/), rejestr `ModuleCatalog` zamiast literałów w middleware, `Api.Tests` xUnit 24/24; Post-Implementation Review: 2 cykle, wszystkie APPROVED; FE 30/30, integracja 26/26. Odłożone na 04: konwencja `/api/{id}` w deskryptorze, format ID z manifestu, wersja hosta, case-sensitivity ścieżek. Otwarty minor: placeholder `Api.Tests/UnitTest1.cs` (usunięcie zablokowane auto-mode).
- 2026-12-26: zadanie 04-discovery wykonane (decyzje 5, 6, 7, 8) — manifest + skan `Plugins/` przed `Build()`, `IModule` w kontrakcie (wbudowane refactorowane), matcher wersji hosta, `Modules:PluginsPath`, fail-soft ze skip-komunikatami; `Api.Tests` 54/54; review 2 cykle, cykl 2 w całości APPROVED; FE 30/30, integracja 26/26, scenariusz ręczny :5091. Odłożenia minor/nit udokumentowane w `tasks/milestone_02/04-discovery.md` (nazwa katalogu vs manifest.id → 06; pokrycie integracyjne collision-skip → 07/09; enumeration catch, path traversal, dead warunek matcherza — accepted dla prototypu).
- 2026-12-26: zadanie 05-sales wykonane (decyzje 9, 10, 11) — niezależna class library `modules/Sales` z buildem do `Plugins/Sales` (płaski layout; bez referencji hosta), endpoint `/api/sales/items` (D1: connection string leniwie z `IConfiguration` hosta) + migracja `SalesItems` 202612260001 uśpiona do 07; LoadFrom hosta rozwiązuje wspólne zależności z hosta (strip niepotrzebny); `Api.Tests` 62/62, integracja 28/28 (+2 Sales: fail-closed 403, brak 'sales' w /api/modules), FE 30/30, scenariusz ręczny :5091 (pełny cykl endpointu po symulacji instalacji sqlcmd, DB posprzątana); review 2 cykle (cykl 1: test CHANGES REQUIRED — major: brak testu walidacji handlera → fix przez in-test Kestrel na ephemeral porcie, zero nowych zależności; cykl 2: wszystkie APPROVED). Odłożenia w `tasks/milestone_02/05-sales.md`: walidacja długości/precyzji → 09; build testów nadpisuje Plugins/Sales (Debug-identical) → notatka 07/09; napięcie D1 z literą decyzji 9 → rozważyć w 07; stale `Plugins/Sales/net10.0` do ręcznego usunięcia.
- 2026-12-26: zadanie 06-frontend wykonane (decyzje 16, 17, 18; odłożenie zad. 04 domknięte) — spike: global bridge (B); niezależny build Sales web → Plugins/Sales/web (artefakt bez gołych importów, `enforce: 'pre'`); discovery: nazwa katalogu vs manifest.Id (OrdinalIgnoreCase) + webEntryPoint (catch-all, decision 5); /api/modules = merge DB+discovery (plugin bez wiersza = disabled, fail-closed do 07); static serving Plugins/<Id>/web/ pod /modules-static/<Id>/ (sandbox PhysicalFileProvider, status-independent D5); host: installHostBridge + runtimeLoader (fail-soft; seam runtimeCandidates 14/16) + findRouteConflict + proxy /modules-static (MRT_API_PROXY); Api.Tests 77/77, FE 53/53, integracja 38/38 (+10: merge, static serving, sandbox, traversal, mostek react+jsx + limit rozmiaru); review 2 cykle (cykl 1: code CHANGES REQUIRED — blocker fail-soft runtimeLoader + M1/M2/L1-L4 → fix; cykl 2: wszystkie APPROVED). Odłożenia w tasks/milestone_02/06-frontend.md: browser-look + upsert + migracje modułów + collision-skip → 07; typecheck web/R5 pakiet kontraktu FE/R6 walidacja StaticRequestPath → 09.- 2026-12-26: zadanie 08-admin wykonane (decyzja 12 + bullet gate'u z sekcji "Testy i bezpieczeństwo (03/08)"; decyzje użytkownika: flaga true w appsettings, FE bez gate'u, jedno pole isDetected) — gate API PATCH /api/modules/{id} (Development + Modules:AdminPanelEnabled; AdminAccess.IsAllowed; 403 przed walidacją biznesową, odczyty publiczne), isDetected w GET /api/modules (registeredIds = wbudowane + pluginy bez kolizji; wiersz DB spoza zbioru = osierocenie; installed≡detected z fail-fast migracji), panel FE (badge Aktywny/Zainstalowany-nieaktywny/Nie wykryty, switch zablokowany dla osieroconych, describeToggleError dla HTTP 403); Api.Tests 88/88, FE 54/54, integracja 56/56 (+10: isDetected ×2, probe osieroconego wiersza orphanprobe, gate flag-off ×5, gate Production ×2 — connection string jawnie, user-secrets tylko w Development); review 3 cykle (cykl 1: code CHANGES REQUIRED — fałszywe twierdzenia w komentarzach: "PATCH would answer 404" dla osieroconego, "ordinally everywhere" vs collation SQL; cykl 2: code CHANGES REQUIRED — fałszywa historia "katalog pluginu zniknął" jako przyczyna osierocenia demo; cykl 3: wszystkie APPROVED); odłożenia w tasks/milestone_02/08-admin.md: M1 wiring gate'u in-test Kestrel, M2 malformed JSON → 400, M3 PATCH do osieroconego, M4 testy logiki panelu, N1/N2, ujednolicenie odnośnika "decision 45" (numer linii w spec) → 09.

# 06. Frontend modułu

Status: done

## Zakres
Zaprojektuj niezależny build React Sales i manifest zasobów. Sprawdź sposób ładowania modułu JS w runtime, wspólne React i kontrakt hosta, rejestrację tras i menu. Najpierw spike i decyzja o formacie; bez importu Sales w centralnym index.ts.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Spike — decyzja o formacie modułów JS (krok 1)

Wykonany 2026-12-26 w izolowanym katalogu temp (`%TEMP%/mrt-06-spike/host`; vite 8.4.5/rolldown + react 19.3.1 + @vitejs/plugin-react 6.4.0 — dokładnie te wersje co frontend). Instancje użytkownika nietknięte; własny serwer dev na :5093 (zatrzymany po testach).

### Kandydaci i dowody

- **A. Native ESM + import map** w `index.html` hosta; surowe pliki modułu (bez transformacji Vite) z gołymi importami rozwiązywanymi przez mapę na stabilne URL-e shim'ów w `src/host-shared/` (`export * from 'react'` itp.). Dowody (curl do dev servera): (1) import map przechodzi przez transformację HTML nienaruszona; (2) URL-e deps przepisan w shim'ach są **identyczne** z URL-em hosta (`/node_modules/.vite/deps/react.js?v=bd6ed4fa`, `react_jsx-runtime.js?v=bd6ed4fa`) → tożsamość rekordów w rejestrze modułów przeglądarki = jedna instancja React; (3) hash `?v=` jest absorbowany przez pośrednictwo shim'a (map wskazuje stabilną ścieżkę źródła); (4) pułapka: URL deps **bez** hashu też zwraca 200, ale to inny rekord modułu → druga instancja React (ciche złamanie hooków przy pominięciu shim'ów).
- **B. Global bridge** — host wystawia `window.__MRT_HOST__` (namespace `react` + `react/jsx-runtime`) przed pierwszym dynamicznym importem; build modułu (plugin rolldown `enforce: 'pre'` + moduły wirtualne) podmienia gołe importy na odczyty z globalu → artefakt bez gołych importów, ładowalny `import()` z dowolnej ścieżki. Dowody headless (`test-b.mjs`): ręczny fixture + **realny build pluginem** (artefakt 492 B, zero gołych importów, `__MRT_HOST__` obecne) renderują się przez `renderToString` Reacta hosta — `useState` działa (jedna instancja z konstrukcji).
- **C. Kontrola negatywna** (dwie kopie Reacta przez global): `Invalid hook call... more than one copy of React` — potwierdza, że kryterium (ii) jest realnym ograniczeniem, nie ozdobą.

### Wynik: **wybrany B** (global bridge)

Kryteria decyzji 17: (i) bez zmian konfiguracji bundlera hosta — B: spełnione (jedyne zmiany to proxy `/modules-static` autoryzowane decyzją 18 + mostek w kodzie źródłowym); A: technicznie też (shim'y to pliki źródłowe, mapa w HTML), ale wymaga ręcznej obsługi każdego gołego specifiera. (ii) jedna instancja React — B: gwarantowana z konstrukcji, działa w dev i przy buildzie produkcyjnym hosta; A: działa tylko w dev (build produkcyjny inline'uje deps — URL-e shim'ów znikają) i jest kruchy (dowód: pułapka bez-hash + zależność od tożsamości URL-i). (iii) brak importu w centralnym `index.ts` — oba spełniają.

Odrzucone A zapisane jako uzasadniona alternatywa (działa w dev przy poprawnej konfiguracji). Mechanika buildu B zweryfikowana pod Vite 8/rolldown: plugin musi mieć `enforce: 'pre'` (bez tego `vite:resolve` wygrywa z resolveId i React bundle'uje się do artefaktu — zaobserwowane 68 kB vs 492 B po poprawce). Powierzchnia mostka na poziomie zadania 06: `react` + `react/jsx-runtime` (Sales nie używa react-router/Mantine w runtime); rozszerzenie mostka = jawny punkt rozbudowy dla przyszłych modułów.

## Wyniki

Wykonane 2026-12-26.

### Implementacja

- **Backend**: `webEntryPoint` w `PluginManifest`; discovery domyka odłożenie zad. 04 — walidacja nazwy katalogu vs `manifest.Id` (OrdinalIgnoreCase, semantyka FS Windows) oraz `webEntryPoint` (relatywna, wewnątrz `web/`, plik istnieje; catch-all — decision 5: discovery nigdy nie crashuje hosta); `ModuleSummary`/`ModuleSummaries.Merge` scala wiersze `Modules` z discovery (odkryty plugin bez wiersza = `isEnabled: false`, fail-closed do upsertu z zad. 07); `GET /api/modules` zwraca merge z `webEntryPoint`; statyczne serwowanie `Plugins/<Id>/web/` pod `Modules:StaticRequestPath` (domyślnie `/modules-static/<Id>/`), per-moduł `PhysicalFileProvider` (sandbox), niezależnie od statusu (D5 — zasoby nie są wrażliwe; fail-closed dotyczy API i rejestracji tras).
- **Moduł Sales web**: niezależny build Vite (`modules/Sales/web` → `Plugins/Sales/web/index.js`); plugin mostka (`enforce: 'pre'`) zamienia gołe importy `react`/`react/jsx-runtime` na odczyty z `globalThis.__MRT_HOST__`; guard na `react-dom` (rendering należy do hosta); strona na czystym DOM (fetch `/api/sales/items`, stany loading/error/ready); typ `FrontendModule` importowany type-only z hosta (znika w buildzie; decyzja 16 — brak Sales w centralnym `index.ts`).
- **Host FE**: `installHostBridge()` synchronicznie w `main.tsx` przed pierwszym dynamicznym importem; `runtimeLoader` — fail-soft per moduł (skip + reason, nigdy nie rzuca) z seamem `runtimeCandidates` (decyzje 14/16); `findRouteConflict` w routing (konflikty względem Core i wszystkich zarejestrowanych modułów niezależnie od statusu); `fetchModules`/`ModuleInfo` w statuses; `App.tsx` ładuje moduły runtime po statusach (guard faz — błąd loadera nie wymazuje statusów); proxy `/api` + `/modules-static` w `vite.config.ts` (cel: `MRT_API_PROXY`).
- **Integracja**: skrypt buduje też Sales web (`npm install` zawsze — rekonsyliacja z lockfilem); +10 asercji: merge `/api/modules`, static serving w czasie disabled, sandbox (`Sales.dll`/`nope.js` 404), traversal `--path-as-is`, asercje obu połówek mostka + limit rozmiaru artefaktu <20 kB (regresja `enforce: 'pre'`).

### Post-Implementation Review

- **Cykl 1**: architecture APPROVED (rekomendacje: R1/R2 naniesione; R3 false positive — komentarz `claimedIds` zweryfikowany; R4/R5/R6 odłożone); code CHANGES REQUIRED — blocker [1]: `findRouteConflict` poza try/catch łamał kontrakt fail-soft (`routes:[null]` → TypeError spoza loadera → `.catch` banera fetch wymazywał statusy) + [2]-[6]; test APPROVED (M1, M2, L1-L6).
- **Poprawki**: [1] try/catch → skip `invalid route structure` + test replayujący regresję; [2] guard faz w `App.tsx`; [3] catch wokół `ValidateWebEntryPoint` + test patologiczny (`web/\u0000index.js`); [4] `Object.hasOwn` w fakeImporter; [5] `npm install` zawsze; M1 asercje mostka (obie referencje + limit rozmiaru); M2 ekstrakcja `runtimeCandidates` + test; L1-L4 testy (pusty entry, nested children, kontrakt `hostBridge`, no-leak `WebAssets`). Odrzucone: [6] (pre-existing), R3 (false positive). Odłożone: R4/R5/R6, L5, L6, L-a/L-b (defensywne szwy), nit `${#served_body}` (znaki vs bajty — świadome as-is).
- **Cykl 2**: wszystkie trzy APPROVED (architecture: 4 Low odłożeniowe; code: 0 nowych błędów; test: fixy nietrywialne, asercje spójne, determinizm temp-dirów potwierdzony).

### Testy

- Backend jednostkowe: **77/77** (62 → 77: +5 `ModuleSummaryTests`, +11 discovery (2 nazwa katalogu, 9 webEntryPoint), −1 `Scan_DuplicateIdAcrossDirectories` — nieosiągalny na Windows FS).
- Frontend: `tsc -b` czysty; vitest **53/53** (30 → 53, 6 plików: +15 `runtimeLoader`, +5 `findRouteConflict`, +2 `fetchModules`, +1 `hostBridge`).
- Integracja API (własna instancja :5090): **38/38** (28 → 38; 0 failed, 0 skipped).
- Manualnie (własne instancje :5091 API + :5092 Vite z `MRT_API_PROXY` i `--bypass-lock`): proxy `/api/modules` (sales disabled + entry URL) i `/modules-static/sales/index.js` (200, text/javascript, obie referencje mostka). Instancje użytkownika (:5080/:5173) nietknięte.
- Ograniczenie: pełny browser-look modułu runtime niewykonany (brak toolingu przeglądarkowego; wymaga wiersza `sales` w DB — instalacja, zadanie 07). Dowody zamiast niego: spike headless, smoke `renderToString`, integracja, curl przez proxy.

### Odłożenia (do 07/09)

- **07**: startup upsert `Modules` (decyzja 13) przed aktywacją sales; runner hosta wykonuje migracje modułów (decyzja 9 — dziś skanuje assembly Api); browser-look runtime; coverage integracyjna collision-skip; PATCH bez wiersza → 404 (tymczasowe zachowanie panelu admin); napięcie D1 z decyzją 9; spójność proxy `/modules-static` z konfigurowalnym `StaticRequestPath` (L6).
- **09**: walidacja długości/precyzji Sales (Name ≤200, Price); notatka o nadpisaniu `Plugins/Sales` buildem testów; R4 typecheck modułu web (+ L-4: `react-router` w devDependencies rozstrzygnąć przy typecheck); R5 współdzielony pakiet kontraktu FE (type-only import poza granicą pakietu); R6 walidacja `StaticRequestPath`.
- **User-side**: ręczne usunięcie stale `Plugins/Sales/net10.0` (carry-over z zad. 05).

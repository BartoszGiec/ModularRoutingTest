# 08. Panel modułów

Status: done

## Zakres
Rozszerz panel o wykryte moduły i stan instalacji. Dodaj kontrolowane włączanie/wyłączanie, informację o wymaganym restarcie. API respektuje stan. Nie udostępniaj panelu poza środowiskiem lokalnym bez autoryzacji.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki

Wykonane 2026-12-26. Decyzje użytkownika: flaga `Modules:AdminPanelEnabled` = true w `appsettings.json` (głem głównym jest gate środowiskowy); FE bez gate'u (panel widoczny zawsze, kontrola po stronie API); odpowiedź `/api/modules` z jednym polem `isDetected`.

### Implementacja

- **Gate API (spec, sekcja "Testy i bezpieczeństwo (03/08)", bullet gate'u)**: `AdminAccess.IsAllowed(isDevelopment, adminPanelEnabled)` — czysty helper; `PATCH /api/modules/{id}` odpowiada 403 `{"error":"Admin panel is disabled"}` przed walidacją biznesową i dostępem do DB, gdy brak `Development` lub flagi. Odczyty (`GET /api/modules`, `/api/health`) publiczne — Core FE filtruje nimi trasy/menu. Flaga w `appsettings.json` (`AdminPanelEnabled: true`); fallback `GetValue<bool>` = false przy braku klucza (fail-closed). Binding minimal API wykonuje się przed handlerem — ciało nieparsowalne jako JSON nadal dostaje 400 (udokumentowane w komentarzu; gate odmawia poprawnie sformułowanych żądań).
- **`isDetected` (decyzja 12)**: `ModuleSummary` + czwarte pole; `ModuleSummaries.Merge` przyjmuje `registeredIds` (wbudowane + pluginy bez kolizji — jedno źródło z upsertem zad. 07); wiersz DB spoza zbioru = osierocenie (status zachowany, flaga false). `installed` celowo niepersystowane: fail-fast migracji (decyzja 9/zad. 07) gwarantuje installed≡detected — udokumentowane w doc-comment i README.
- **Panel FE**: `ModuleInfo.isDetected` (mapowanie `?? false` — fail-closed dla starszego payloadu); `ModulesAdminPage` — badge stanu (Aktywny / Zainstalowany, nieaktywny / Nie wykryty), switch zablokowany dla osieroconych (uzasadnienie: API przyjmie PATCH 200, ale stan jest martwy — moduł nie jest rejestrowany), `describeToggleError` tłumaczy `HTTP 403` na komunikat o fladze/środowisku, tekst o odświeżeniu aplikacji i restarcie hosta przy instalacji. `ModuleEntry = Pick<ModuleInfo, …>`.
- **Skrypt integracyjny**: `start_instance` parametryzowany (środowisko + dodatkowe env), uruchamiany z cwd=katolog buildu — ContentRoot musi wskazywać na `appsettings.json` z flagą (pierwszy bieg: 15 failures gate'u domkniętego domyślnym false); +10 checków: `isDetected` sales/customers, probe osieroconego wiersza `orphanprobe` (sqlcmd, samonaprawczy INSERT/UPDATE + cleanup), gate flag-off (×5, w tym "stan bez zmian" i 403 przed walidacją), gate Production (×2 — connection string jawnie, user-secrets ładują się tylko w Development, zweryfikowane empirycznie).

### Post-Implementation Review (3 cykle)

- **Cykl 1**: architecture APPROVED (F1 precyzja komentarza 403/400, F2 newline, F3 `ModuleEntry` → `Pick<>`, F4 future-risk `runtimeCandidates` bez `isDetected` — odnotowane); code CHANGES REQUIRED — F1 fałszywe "PATCH would answer 404" dla osieroconego (wiersz istnieje → 200), F2 "Ids compare ordinally everywhere" (SQL-side = collation bazy); łaty naniesione.
- **Cykl 2**: architecture APPROVED (wszystkie findings zamknięte); code CHANGES REQUIRED — Medium: fałszywa historia "katalog pluginu zniknął" jako przyczyna osierocenia `demo` (demo to statyczny moduł FE; wiersz seedzi migracją 202612230001, host nigdy nie rejestruje `demo`) w 4 komentarzach + edge-cases; Low: niejednoznaczny cross-reference "finding F3". Poprawki comment-only naniesione.
- **Cykl 3**: architecture APPROVED (Low informacyjny: odnośnik "decision 45" to numer linii w spec — ujednolicie odłożone do zad. 09); code APPROVED (oba findings zamknięte, brak nowych fałszywych twierdzeń); test APPROVED (M1–M4 luki pokrycia → odłożone; N1/N2 nity).

### Testy

- Backend jednostkowe: **88/88** (82 → 88: +4 `AdminAccessTests` — pełna tabela 2×2 gate'u; +2 `ModuleSummaryTests` — osierocenie, ordinalna case-sensitivity vs collation SQL).
- Frontend: vitest **54/54** (53 → 54: +1 payload bez `isDetected` → false); `tsc -b` czysty.
- Integracja API (własna instancja :5090): **56/56** (46 → 56, 0 failed, 0 skipped) — bieg odświeżony po wszystkich poprawkach.
- Środowisko: instancja użytkownika Vite (:5173) nietknięta; API :5080 nie działało w czasie testów (brak blokad `Plugins/Sales`).

### Odłożenia (do 09)

- **M1**: szybki test wiringu gate'u w handlerze (in-test Kestrel na ephemeral porcie — precedens zad. 05, lub `WebApplicationFactory`): flaga off → 403 z ciałem; brak `isEnabled` → 403 (nie 400); gate closed → `GET /api/modules` 200. Dziś jedynym pokryciem jest skrypt integracyjny.
- **M2**: test "malformed JSON przy zamkniętym gate'ie → 400" (twierdzenie o bindingu przed handlerem nieprzetestowane w obu warstwach).
- **M3**: utrwalenie odpowiedzi API na PATCH do osieroconego wiersza (komentarz FE deklaruje 200; probe `orphanprobe` nigdy nie dostaje PATCH-a).
- **M4**: `describeToggleError` jako czysta funkcja z unit testem; docelowo render test badge/disabled (ograniczenie edge-cases #6).
- **N1**: konsolidacja zduplikowanych needle-checków w skrypcie (prefiksy `isDetected`); **N2**: (opcjonalnie) test fallbacku `GetValue<bool>` = false.
- Ujednolicenie odnośnika "decision 45" (numer linii w spec) — np. na "spec §Testy i bezpieczeństwo (03/08)".
- `runtimeCandidates` bez filtru `isDetected` — future risk (dziś nieosiągalne: assety discovery ⊆ zarejestrowane id); odnotowane w review arch. cykl 1/3.
- Browser-look panelu z wykrytym Sales (badge Aktywny/Nie wykryty, toggle) — pełny rendering po stronie użytkownika (brak toolingu przeglądarkowego w środowisku agenta); restart instancji :5080 wciąga kod zadania 08.

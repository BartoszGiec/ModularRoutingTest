# 04. Odkrywanie modułów

Status: done

## Zakres
Zaprojektuj manifest i skanowanie katalogu Plugins przy starcie, walidację ID i zgodności wersji, ładowanie assembly i rejestrację przed budową hosta. Test brakującej DLL i duplikatów. Bez hot reload.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki

Implementacja (decyzje 5, 6, 7, 8):
- **Kontrakt**: nowe `IModule` (`Descriptor` + `MapEndpoints`; XML doc wymusza konwencję `/api/{id}/...` — odłożenie z zad. 03 domknięte); `ModuleDescriptor.IsValidId` — współdzielona walidacja ID (używa jej `ModuleCatalog.Register` i discovery).
- **Refactor wbudowanych**: `CustomersModule`/`ProductsModule` → `sealed class : IModule` (endpointy 1:1, zweryfikowane przez code-reviewera gegenüber HEAD).
- **Discovery** (`backend/Api/Modules/Discovery/`): `PluginManifest` (DTO, deserializacja case-insensitive — poprawka wychwycona przez testy), `HostVersionMatcher` (własny matcher segmentów z wildcard `x`/`X`/`*`, zero zależności), `PluginDiscovery` (skan katalogów ordinalnie — deterministyczny first-wins przy duplikatach ID; walidacja: kompletność manifestu, format ID, zgodność wersji hosta, istnienie DLL, zgodność ID modułu z manifestem; `Assembly.LoadFrom` + skan `IModule` (dokładnie jeden); fail-soft: każdy błąd → komunikat skip + zwolnienie claimu (`FailAfterClaim`), catch-all przy ładowaniu/instacji z komentarzem o izolacji pluginu, osobny catch IO przy odczycie manifestu).
- **Host** (`Program.cs`): skan przed `builder.Build()` (ścieżka `Modules:PluginsPath` z config, fallback `../../Plugins` względem ContentRoot; hostVersion = wersja assembly Api, domyślnie 1.0.0); logi skipów (`LogWarning`) po Build; mapowanie wbudowanych (pętla po `IModule[]`) przed pluginami; kolizja ID pluginu z wbudowanym → skip z logiem (bez crashu).
- **Konfiguracja**: `appsettings.json` (+`Modules:PluginsPath`), `.gitignore` (+`/Plugins/`), README (akapit o Plugins + konfiguracji).

Review (Post-Implementation Review — drugi task po zad. 03):
- Cykl 1: architecture APPROVED; naniesione poprawki: poszerzenie filtrów wyjątków discovery (catch-all przy ładowaniu/instacji + IO przy odczycie manifestu), trailing newline we wszystkich plikach zadania.
- Cykl 2 (pełny, finalny stan): architecture / code / test — wszystkie APPROVED. Test-reviewer niezależnie powtórzył: Api.Tests 54/54 (determinizm 3×), integracja 26/26, FE 30/30, sprzątanie temp-katalogów (IDisposable) zweryfikowane.
- Liczba cykli: 2.

Odłożone ustalenia minor/nit (świadome, z uzasadnieniem — do rozważenia w zad. 06/07/09):
- Nazwa katalogu pluginu nie jest weryfikowana względem `manifest.Id` (konwencja `Plugins/<Id>/`) — funkcjonalnie nieszkodliwe (ID bierze się z manifestu); rozważyć walidację/dokumentację przy static servingu (zad. 06).
- Wiring hosta (collision-skip plugin↔wbudowany, skan przed Build) bez automatycznego pokrycia — scenariusz ręczny :5091 potwierdził fail-soft dla brakującej DLL; naturalne pokrycie integracyjne da zad. 07 (realny plugin Sales) / 09.
- `Directory.GetDirectories` bez catch (błąd enumeracji przerwałby start; ryzyko niskie — zaufany katalog lokalny; decyzja 5 dotyczy awarii manifestu/DLL, które są pokryte).
- Path traversal w `entryAssembly` (`..\` możliwe) — akceptowalne dla prototypu z zaufanymi manifestami; docelowo `Path.GetFullPath` + prefiks katalogu.
- Martwy warunek `rangeSegments.Length == 0` w matcherze (Split nigdy nie zwraca pustej tabeli) — nieszkodliwy; edge case'y i tak poprawne (`""`, `"1.x."` → false).
- Brak testu bezpośrednio na `FailAfterClaim` po nieudanym ładowaniu — logika zweryfikowana inspekcją + pośrednio przez test mismatch ID (ta sama ścieżka).
- `LoadModules` public jako seam testowy — akceptowalne w prototypie; ew. `InternalsVisibleTo`.
- Dubler fallbacku `"../../Plugins"` (Program.cs + appsettings) — defensive; jedno źródło = appsettings.
- `PluginManifest.Version` bez konsumenta w zad. 04; wersja hosta domyślna 1.0.0 bez `<Version>` w csproj — odnotować przy pierwszym releaseie (manifiesty `1.x` muszą się zgadzać).

Testy: build solutions 0 błędów; `Api.Tests` **54/54** (24 kontrakt + 17 matcher + 13 discovery); FE vitest 30/30; `scripts/api-integration.sh` :5090 — 26/26 (0 skipped). Scenariusz ręczny: instancja :5091 z `Modules__PluginsPath` na katalog z manifestem wskazującym nieistniejącą DLL → host wystartował (health 200, customers 200), w logu `Plugin discovery: 'aaa-broken': entry assembly 'Missing.dll' not found - module skipped.` Instancje użytkownika (:5080/:5173) nietknięte.

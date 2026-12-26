# 05. Moduł Sales

Status: done

## Zakres
Utwórz niezależny projekt class library w modules/Sales. Skonfiguruj build do katalogu wdrożeniowego Plugins/Sales, manifest i zależności. Nie dodawaj ProjectReference z hosta do Sales. Dodaj prosty endpoint i test.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki

### Implementacja
- `modules/Sales` — niezależna class library (net10.0) implementująca `IModule` (deskryptor `sales`/`1.0.0`); `OutputPath` → `Plugins/Sales/` z płaskim layoutem (`AppendTargetFrameworkToOutputPath=false`, decyzja 7/10); `manifest.json` jako Content (`id: sales`, `version: 1.0.0`, `hostVersionRange: 1.x`, `entryAssembly: Sales.dll`).
- Brak `ProjectReference` z hosta do Sales (decyzja 10); Sales referencjuje wyłącznie `ModularRouting.Contracts` + pakiety spójne z rezolucją hosta: FluentMigrator 8.0.1 (atrybut migracji, decyzje 9/11), Microsoft.Data.SqlClient 6.0.1 (własna tabela, decyzja 11), System.Security.Cryptography.Pkcs przypięty do wersji hosta (transitive 9.0.0 ma znane luki NU1902/NU1903).
- Endpointy `GET/POST /api/sales/items`: walidacja (name wymagane, cena musi być dodatnia — semantyka ujednolicona z `ProductsModule` w review; 201 Created; 400 z komunikatem). `SalesItemStore` — parametryzowany SQL, wzorzec 1:1 z `SqlProductRepository`; connection string leniwie z hostowego `IConfiguration` przez `endpoints.ServiceProvider` (zatwierdzony wariant D1; moduł nie uruchamia runnera — decyzja 9).
- Migracja `Sales.Migrations.CreateSalesItems` (id `202612260001`, tabela `SalesItems`: Id/Name(200)/Price(18,2) + seed 2 wierszy; Down symetryczny). Uśpiona do zadania 07 — runner hosta skanuje tylko assembly Api.
- Solution `backend/ModularRoutingTest.slnx` + `Api.Tests` mają referencję do Sales (projekt testowy ≠ host; spec: jeden projekt testowy).
- Ładowanie assembly (zweryfikowane live na :5091): `Assembly.LoadFrom` hosta rozwiązuje wspólne zależności (FluentMigrator, SqlClient) z assemblies hosta — katalog pluginu zawiera pliki modułu + `ModularRouting.Contracts.dll`; fallback "strip" z planu D2 nie był potrzebny.
- `scripts/api-integration.sh`: build Sales (exit code jako pierwsze sprawdzenie — artefakty przeżywają nieudany build; artefakty jako guard drugorzędny, Analogicznie dla buildu Api), `Modules__PluginsPath` absolutną ścieżką (deterministyczne discovery niezależnie od cwd), read-only guard sqlcmd (stale wiersz `sales` w `Modules`), 2 asercje: `GET /api/sales/items` → 403 (fail-closed; 404 oznaczałoby brak discovery) + brak `sales` w `/api/modules` (decyzja 12: DB przechowuje tylko active).
- README: build pluginu (`dotnet build modules/Sales`) i układ katalogu pluginu.

### Post-Implementation Review (2 cykle)
- Cykl 1: architecture **APPROVED** (5 nitów); code **APPROVED** (3 minor + 2 nit); test **CHANGES REQUIRED** (1 major: brak automatycznego testu walidacji handlera — jedynym pokryciem był scenariusz ręczny; 4 minor).
- Fixy (zweryfikowane przed nanesieniem; m.in. fałszywy claim reviewera, że TestHost jest we wspólnym frameworku — sprawdzone: brak w ref pack, więc harness bez nowych zależności): testy walidacji przez realny minimalny host na `http://127.0.0.1:0` + HttpClient (4 theory cases → 400: pusta nazwa, cena 0, cena −1, `{}`); walidacja wykonuje się przed dostępem do DB (leniwa fabryka); exit-code check buildów w skrypcie (Api + Sales); asercja zakresu wersji przez `HostVersionMatcher.IsCompatible` z realną wersją assembly Api (mirror `Program.cs:34`); test assembly przez produkcyjny seam `PluginDiscovery.LoadModules`; read-only guard sqlcmd; unifikacja semantyki ceny (`Price <= 0`, pinowana testami).
- Cykl 2 (final state): architecture **APPROVED** (2 nity), code **APPROVED** (1 nit), test **APPROVED** (2 nity) — wszystkie trzy na identycznym stanie.

### Testy
- `Api.Tests`: **62/62** (58 z zadań 03/04 + 4 Sales: deskryptor, seam discovery, manifest + kompatybilność zakresu, unikalność ID migracji; + 4 theory cases walidacji handlera).
- Integracja `scripts/api-integration.sh`: **28/28, 0 skipped** (26 + 2 Sales; guard przeszedł — brak stale row).
- FE vitest: **30/30** (warstwa FE nietknięta przez zadanie).
- Scenariusz ręczny (własna instancja :5091, zatrzymana): discovery wczytał Sales bez komunikatów skip; 403 fail-closed; po symulacji instalacji sqlcmd (wiersz `Modules` + tabela `SalesItems` z seedem, odwzorowanie migracji 202612260001): GET 200 (seed), POST 201, niepoprawny payload 400; DB posprzątana (wiersz usunięty, tabela zrzutona, powrót do 403).

### Odłożenia (udokumentowane — bez cyklu 3)
- Brak walidacji długości Name (≤200) i precyzji Price (18,2) → SqlException/500 przy przekroczeniu; wzorzec zgodny z hostem (`CustomersModule`/`ProductsModule` też bez walidacji) — kandydat na zadanie 09.
- Build `Api.Tests` (i Release w ogóle) nadpisuje artefakty `Plugins/Sales`; w Debug treści tożsame — notatka dla zadań 07/09.
- Napięcie D1 z literą decyzji 9 ("moduł nie zna connection stringa" vs odczyt well-known klucza z `IConfiguration`) — w zadaniu 07 pojawią się dwie ścieżki dostępu do DB (runner hosta + własny `SqlConnection` modułu); rozważyć ujednolicenie, jeśli użytkownik uzna to za istotne.
- Skrypt: guard sqlcmd cicho przechodzi przy błędzie samego zapytania (diagnostycznie; fałszywy pass wymagałby jednoczesnego błędu sqlcmd i stale row z `IsEnabled=0`); theory nie pokrywa nazwy z samymi białymi znakami (ten sam branch co pusty string); puste body `/api/modules` liczone jako pass (mitigowane poprzednim checkiem 200).
- Stary katalog `Plugins/Sales/net10.0` (poprzedni layout OutputPath) — discovery go ignoruje (nie jest bezpośrednim podkatalogiem `Plugins/`); usunięcie zablokowane polityką auto-mode — do ręcznego usunięcia przez użytkownika.
- Interim state do zadania 07: brak wiersza `sales` w `Modules` (403 fail-closed), migracja niewykonana (brak tabeli `SalesItems`), ścieżka danych endpointu (GET 200 / POST 201 z DB) pokryta wyłącznie ręcznie.

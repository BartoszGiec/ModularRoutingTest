# ModularRoutingTest

Prototyp routingu modułowego dla Modular CRM. ASP.NET Core (.NET 10), SQL Server, React + TypeScript + Vite, React Router, Mantine, FluentMigrator. Moduły frontendu rejestrują trasy i menu przez wspólny kontrakt — wbudowane statycznie przy buildzie, moduł Sales runtime (dynamiczny import ESM); baza steruje ich aktywnością, nie dostarcza kodu JS.

## Start
Wymagania: .NET SDK 10, Node.js 24 LTS (lub zgodna wersja), npm, Git, SQL Server (wystarczy LocalDB, np. instancja `MSSQLLocalDB`). Nie wpisuj haseł do repozytorium.

### Backend

```bash
dotnet user-secrets set "ConnectionStrings:ModularRoutingTest" "Server=(localdb)\MSSQLLocalDB;Database=ModularRoutingTest;Trusted_Connection=True;TrustServerCertificate=True" --project backend/Api
dotnet run --project backend/Api
```

Przy starcie FluentMigrator uruchamia migracje i tworzy bazę `ModularRoutingTest`, jeśli nie istnieje. Zamiast user-secrets można użyć zmiennej środowiskowej `ConnectionStrings__ModularRoutingTest`. API nasłuchuje na `http://localhost:5080`. Health check: `GET /api/health` → `{"status":"ok"}`. Stany modułów: `GET /api/modules` — odpowied scala wiersze `Modules` z odkrytymi pluginami (wykryty plugin bez wiersza jest nieaktywny, fail-closed) i zawiera entry point zasobów frontendu (`webEntryPoint`); API wyłączonych modułów zwraca 403.

Testy backendu: jednostkowe (kontrakt modułów, rejestr, discovery) — `dotnet test backend/Api.Tests`; integracyjne API (izolowana instancja na porcie 5090) — `bash scripts/api-integration.sh` (skrypt buduje też moduł web Sales — wymaga npm).

Moduły pluginów: katalog `Plugins/<Id>/` w rootcie repo (`manifest.json` + assembly wejścia + `web/`); katalog gitignorowany (artefakty buildu). Ścieżka konfigurowana przez `Modules:PluginsPath` (domyślnie `../../Plugins` względem ContentRoot; override zmienną środowiskową `Modules__PluginsPath`). Odkrywanie działa przy starcie (bez hot reloadu): manifesty są walidowane (format ID, nazwa katalogu zgodna z ID z manifestu — bez znaczenia wielkości liter, duplikaty, zgodność zakresu `hostVersionRange` z wersją hosta), a nieprawidłowe moduły pomijane z komunikatem w logach. Przykład pluginu: `modules/Sales` (niezależna class library implementująca `IModule`; host nie ma do niej `ProjectReference`) — `dotnet build modules/Sales` produkuje wdrożeniowy układ w `Plugins/Sales/`. Katalog pluginu zawiera pliki modułu (`Sales.dll`, `manifest.json`, `ModularRouting.Contracts.dll`); zależności od wspólnych pakietów (FluentMigrator, Microsoft.Data.SqlClient) host rozwiązuje przy ładowaniu assembly pluginu — nie copy'ujemy ich do `Plugins/`. Frontend modułu buduje `npm run build` w `modules/Sales/web` (niezależny build Vite → `Plugins/Sales/web/index.js`). Katalog `web/` jest serwowany statycznie pod `Modules:StaticRequestPath` (domyślnie `/modules-static/<Id>/`) dla modułów z polem `webEntryPoint` w `manifest.json` (ścieżka względna wewnątrz `web/`, weryfikowana przy discovery); zasoby działają niezależnie od statusu modułu (nie są wrażliwe — fail-closed dotyczą API i rejestracji tras). Artefakt modułu nie zawiera gołych importów: współdzielony React hosta udostępnia global bridge (`frontend/src/core/hostBridge.ts`).

### Frontend

```bash
cd frontend
npm install
npm run dev
```

Serwer deweloperski Vite: `http://localhost:5173`. Żądania `/api` oraz `/modules-static` (zasoby modułów runtime) są proxyowane na `http://localhost:5080` (cel konfigurowalny zmienną `MRT_API_PROXY`) — żeby strona główna pobrała health, backend musi działać. Moduły runtime (Sales) host ładuje dynamicznie po pobraniu statusów z `/api/modules`; ich trasy i menu trafiają do tego samego rejestru co moduły statyczne.

## Zachowanie i ograniczenia

Przypadki brzegowe routingu modułowego (wyłączony moduł, wejście bezpośrednie, odświeżenie, otwarta karta po zmianie statusu) wraz z instrukcją odtworzenia opisuje `docs/edge-cases.md`. Wyniki weryfikacji architektury (testy jednostkowe, integracyjne API, scenariusz trzeciego modułu) oraz wnioski opisuje `docs/verification.md`.

## Praca z Claude Code
Uruchom `claude` w katalogu repozytorium. Przeczytaj `CLAUDE.md` i `tasks/`. Realizuj jedno zadanie naraz: plan, akceptacja, implementacja, weryfikacja. Zadania pogrupowane są w kamienie milowe (`tasks/milestone_*/`); wewnątrz katalogu zachodzą w kolejności zależności.

Opcjonalnie zainstaluj skills: `claude plugin install mattpocock-skills@claude-plugins-official`, następnie w sesji `/setup-matt-pocock-skills`. Wybierz lokalne pliki jako tracker. Nie instaluj dwóch kopii skills. Źródło: https://github.com/mattpocock/skills
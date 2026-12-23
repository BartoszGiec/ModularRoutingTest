# ModularRoutingTest

Prototyp routingu modułowego dla Modular CRM. ASP.NET Core (.NET 10), SQL Server, React + TypeScript + Vite, React Router, Mantine, FluentMigrator. Moduły frontendu są rejestrowane w kodzie przy buildzie; baza steruje ich aktywnością, nie dostarcza kodu JS.

## Start
Wymagania: .NET SDK 10, Node.js 24 LTS (lub zgodna wersja), npm, Git. Lokalny SQL Server będzie potrzebny od zadania 08. Nie wpisuj haseł do repozytorium.

### Backend

```bash
dotnet run --project backend/Api
```

API nasłuchuje na `http://localhost:5080`. Health check: `GET /api/health` → `{"status":"ok"}`.

### Frontend

```bash
cd frontend
npm install
npm run dev
```

Serwer deweloperski Vite: `http://localhost:5173`. Żądania `/api` są proxyowane na `http://localhost:5080` — żeby strona główna pobrała health, backend musi działać.

## Praca z Claude Code
Uruchom `claude` w katalogu repozytorium. Przeczytaj `CLAUDE.md` i `tasks/`. Realizuj jedno zadanie naraz: plan, akceptacja, implementacja, weryfikacja. Zadania są w kolejności zależności.

Opcjonalnie zainstaluj skills: `claude plugin install mattpocock-skills@claude-plugins-official`, następnie w sesji `/setup-mattpocock-skills`. Wybierz lokalne pliki jako tracker. Nie instaluj dwóch kopii skills. Źródło: https://github.com/mattpocock/skills

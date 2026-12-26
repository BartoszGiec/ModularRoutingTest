# 03. Kontrakt backendu

Status: done

## Zakres
Wydziel współdzielony kontrakt modułu: identyfikator, rejestracja DI i mapowanie endpointów. Usuń hardkodowanie modułów w middleware, powiąż status z grupą endpointów. Testy regresji.

## Workflow
1. Przeanalizuj kod i przedstaw plan, pliki, ryzyka oraz testy.
2. Poczekaj na akceptację użytkownika.
3. Wykonaj wyłącznie zaakceptowany zakres.
4. Uruchom testy, przedstaw wyniki i zaktualizuj status.
5. Nie przechodź do kolejnego zadania bez zgody.

## Wyniki

Implementacja (decyzje 3, 4, 6, 19):
- Nowy projekt `ModularRouting.Contracts` (`backend/contracts/`, classlib net10.0, bez pakietów NuGet): `ModuleDescriptor(Id, Version)`, `ModuleCatalog` (`Register` z walidacją id — puste/slash/białe znaki/duplikat — oraz `GetModuleIdForPath`: ordinalne dopasowanie segmentów `/api/{id}`, równoważne z usuniętymi literałami), ekstensja `MapModuleEndpoints` (mapowanie endpoint→moduł w kontrakcie, decyzja 6).
- Wyciągnięcie endpointów 1:1 z `Program.cs`: `backend/Api/Customers/CustomersModule.cs`, `backend/Api/Products/ProductsModule.cs` (wraz z rekordami requestów).
- `Program.cs`: jawista lista rejestracji wbudowanych modułów (decyzja 4); middleware pyta `moduleCatalog.GetModuleIdForPath` — hardkodowane `GetBlockedModuleId` usunięte. `AddSingleton(moduleCatalog)` — przygotowanie pod DI w zadaniu 04.
- Pierwszy projekt testowy backendu `backend/Api.Tests` (xUnit, 24 testy: katalog, walidacje id, case-sensitivity, ścieżki niezarejestrowane, fail-fast mapowania). Zaktualizowane `Api.csproj` (ProjectReference) i `ModularRoutingTest.slnx`.

Odłożone świadomie (zadanie 04): konwencja `/api/{id}/...` udokumentowana w XML doc `ModuleCatalog` (w zadaniu 04 jawnie wymusić lub przenieść do deskryptora); pełny format ID z manifestu (decyzja 5); źródło prawdy o wersji hosta (decyzja 8); case-sensitive dopasowanie ścieżek przeniesione 1:1 z literałów (luka vs case-insensitive routing ASP.NET — odnotować w 04/05).

Review (obowiązkowy Post-Implementation Review, CLAUDE.md — pierwszy stosowany):
- Cykl 1: architecture / code / test — wszystkie APPROVED. Naniesione poprawki: `ArgumentNullException.ThrowIfNull` + odrzucanie id ze znakiem białym w `Register`; testy (null, spacja/tab w id); `Assert.False(mapped)` w teście duplikatu (fail-fast przed mapowaniem); trailing newline (`ModularRoutingTest.slnx`, `Program.cs` — ten drugi istniał już w HEAD).
- Cykl 2: architecture / code / test — wszystkie APPROVED; test-reviewer powtórnie uruchomił integrację (26/26).
- Liczba cykli: 2. Otwarty finding (minor): `backend/Api.Tests/UnitTest1.cs` — placeholder-scaffold po `dotnet new xunit`; usunięcie zablokowane regułami auto-mode (`rm` denied), zgłoszone użytkownikowi.

Testy: build solutions 0 błędów; `Api.Tests` 24/24; FE vitest 30/30 (kontrola regresji); `scripts/api-integration.sh` :5090 — 26 passed / 0 failed / 0 skipped. Instancje użytkownika (:5080/:5173) nietknięte; buildy zablokowanego `bin\Api.exe` obchodzone outputem do temp.

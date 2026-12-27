# Spec: panel modułu Sales — parity z customers/products

Status: done (2026-12-27) — review zamknięty (2 cykle, wszystkie APPROVED); commit awaituje potwierdzenia przeglądarkowego użytkownika.

## Zgłoszenie (użytkownik, 2026-12-26)

> panel sales nie ma ikony w menu, dane nie są wyświetlane w tabeli jak produkty czy klienci,
> brak strony ze szczegółami sprzedaży jak dla klienta /customers/3, brak możliwości dodawania
> sprzedaży. dodaj te rzeczy

## Diagnoza

| Zgłoszenie | Przyczyna |
|---|---|
| Brak ikony w menu | rejestracja `menu` w `modules/Sales/web/src/index.tsx` bez pola `icon` |
| Dane nie w tabeli jak u klientów | `SalesPage` = goły HTML `<table>`; moduł runtime nie miał dostępu do Mantine (mostek = react + jsx-runtime) |
| Brak strony szczegółów | brak trasy `/sales/:itemId`; backend nie miał `GET /api/sales/items/{id}` |
| Brak dodawania | `POST /api/sales/items` istniał w backendzie, brak formularza w module |

Strona szczegółów wymaga runtime'owych hooków `react-router` — i brak ich w mostku, więc każdy wariant naprawy wymagał rozszerzenia kontraktu mostka.

## Decyzje (zatwierdzone przez użytkownika 2026-12-26)

1. **Wariant A: rozszerzenie global bridge** (re-otwarcie decyzji 17 spec milestone_02 — dozwolone za zgodą użytkownika): `HostBridge` += `router: { useNavigate, useParams }` + `ui:` — kontrolowany podzbiór `@mantine/core` (Badge, Button, Group, Paper, Stack, Table, Text, TextInput, Title). Plugin vite w `modules/Sales/web` interceptuje `'@mantine/core'` i `'react-router'` → odczyty z mostka (mechanizm jak `react`); devDeps modułu: typy only. Artefakt nadal bez gołych importów (limit 20 kB w integracji; build: ~8.2 kB, zaokrąglone — rozmiar zależy od buildu).
2. **Pełen zakres**: backend `SalesItemStore.Get(id)` + `GET /api/sales/items/{id:int}` (200/404 — kształt jak `CustomersModule`); strony modułu: lista (Mantine Table, klik → szczegóły, „Nowa sprzedaż"), formularz (`/sales/new`, wzorzec `ProductFormPage`: string price + walidacja + POST + navigate na szczegóły), szczegóły (`/sales/:itemId`, wzorzec `CustomersDetailPage`); ikona menu = inline SVG (`IconSales`, `MenuItem.icon` to generyczny `ComponentType` — bez @tabler).
3. **Testy**: `hostBridge.test.ts` (kontrakt podzbiórów router/ui); integracja +4 checki (GET by id 200 + pola, 999999 → 404, POST 201 — ścieżka formularza; cleanup `Script Sale` przez sqlcmd). GET-by-id: ścieżka constraintu `{id:int}` (nie-numeryczny id → 404, matching przed dotknięciem DB) ma test jednostkowy w `SalesModuleTests`; ścieżki wymagające DB (200 istniejący / 404 brakujący) — pokrycie integracyjne. (Dopełnione w review — patrz Comments.)
4. **Poza zakresem**: edycja/usuwanie sprzedaży (PUT/DELETE), filtry, paginacja.

## Ryzyka

- Rozszerzenie mostka = zmiana kontraktu dla wszystkich modułów runtime (wersje Mantine/react-router held host = devDeps modułu, typy-only).
- Stara sesja przeglądarki (mostek przed zmianą) + nowy artefakt Sales → import modułu się wywróci; runtimeLoader fail-soft (skip + console.error); hard refresh naprawia.
- Brak testów renderu stron (ograniczenie edge-cases #6) — logika prosta, wzorce istniejących stron.

## Wyniki

- **Implementacja (zatwierdzony zakres)**: mostek `router`+`ui` (decyzja 17 re-otwarta za zgodą użytkownika); strony modułu lista / szczegóły (`/sales/:itemId`) / formularz (`/sales/new`) w lookcie wbudowanych customers/products; ikona menu `IconSales` (inline SVG, zgodna z generycznym `MenuItem.icon`); backend `SalesItemStore.Get` + `GET /api/sales/items/{id:int}` (200 JSON / 404, kształt jak `CustomersModule`).
- **Testy**: backend **90/90** (+2: teoria `Get_NonNumericId_Returns404` — constraint `{id:int}`, bez DB), FE **54/54** (+asercje tożsamości instancji router/ui w `hostBridge.test.ts`), `tsc -b` czysty, integracja **63/63** (+7 łącznie: GET by id 200 + pola, 999999 → 404, POST 201, cleanup `Script Sale`; needle'y router/ui dla artefaktu; 403 na `/sales/items/{id}` przy wyłączonym module). Artefakt ~8.2 kB (< limit 20 kB), zero gołych importów, cztery odczyty `globalThis.__MRT_HOST__`.
- **Review**: 2 cykle. Cykl 1: architecture APPROVED (1 minor + 3 nit), code CHANGES REQUIRED (1 major + 2 minor + 2 nit), test APPROVED (M1–M3 minor + N1–N3 nit). Po korektach cykl 2: architecture APPROVED, code APPROVED, test APPROVED — wszystkie findingi blokujące rozwiązane.
- **Świadomie odłożone (nieblokujące, prototyp — uzasadnienie w Comments)**: typecheck modułu Sales; flaga `cancelled` w detail page; retry/clear badge'a błędu w SalesPage; ścieżka `/sales/abc` (NaN → 404 graceful); dryum lockfile'ów typów `@mantine/core`.

## Comments

- 2026-12-26: plan zaakceptowany (wariant A + pełen zakres); implementacja w toku. Blokada środowiskowa: instancja użytkownika :5080 (PID 33300) blokuje `Plugins/Sales/Sales.dll` — `dotnet test` i skrypt integracyjny czekały na jej zatrzymanie (precedens: zadanie 07, decyzja użytkownika).
- 2026-12-27: review cykl 1. architecture APPROVED (minor: dryum wersji typów `@mantine/core` 9.9.2 vs 9.9.1 hosta → reguła synchronizacji w `docs/verification.md`; nit: typecheck modułu odłożone — minimalna złożoność, vite+test łapią dryum subsetu; nit: trailing newline `package.json` poprawiony). code CHANGES REQUIRED (major: fałszywy komentarz w `SalesItemFormPage` — badge pokazuje tylko status HTTP, nie ciało 400 → poprawiony; minor: komentarz `hostBridge` "full namespaces… never requires a type change" sprzeczny z podzbiorami → zawężony do react/jsx; minor: guard "BOTH bridge halves" w integracji → +2 needle'y router/ui + komentarz; nit: komentarz `IconSales` o "zero-bare-imports rule" nieprecyzyjny → poprawiony; nit: znak "亦" w spec → "i"). test APPROVED z zaleceniami (M1 = guard router/ui → naprawione; M2 = test constraintu `{id:int}` → `Get_NonNumericId_Returns404`; M3 = tożsamość instancji router/ui → asercje `toBe` w `hostBridge.test.ts`; N3 = brak flagi `cancelled` w detail page = zgodny ze wzorcem `CustomersDetailPage`, świadomie bez zmian). Poprawki → pełny ponowny cykl review.
- 2026-12-27: review cykl 2 (po korektach) — wszystkie trzy APPROVED. architecture: finding Low (dokładna liczba bajtów artefaktu kryła dryum build-to-build 8246 vs 8269 B) → zaokrąglona do ~8.2 kB w `docs/verification.md` i decision 1; dryum lockfile'ów typów zaakceptowane regułą synchronizacji. code: wszystkie 5 findingów cyklu 1 rozwiązane i zweryfikowane; nit doprecyzowany ("+kontrakt" → asercje dodane do istniejącego testu, licznik bez zmian); nit trailing newline w plikach TS/TSX = zgodny z konwencją repo (bez zmian). test: M1/M2/M3 rozwiązane, N2 dodane (403 by-id, bramka przed routingiem), N1/N3 akceptacja uzasadniona (React 19 bez ostrzeżenia setState-after-unmount); 63 checki spójne (60 + 3). 
- Odłożone świadomie (nieblokujące): (a) typecheck modułu Sales — brak infrastruktury testowej w `modules/Sales/web`, dryum subsetu łapią vite build + `hostBridge.test.ts`, dodanie `typescript` = nowa zależność; (b) flaga `cancelled` w `SalesItemDetailPage` — zgodność ze wzorcem hosta `CustomersDetailPage` > mikroskok; (c) retry/clear badge'a błędu w `SalesPage` i ścieżka `/sales/abc` (NaN → 404 graceful) — degradacja akceptowalna w prototypie, bez harnessa FE dla artefaktu modułu; (d) dryum lockfile'ów `@mantine/core` (9.9.2 vs 9.9.1) — typy-only, runtime = instancja hosta, reguła synchronizacji udokumentowana.
- Porządek: `.scratch/tmp-review-build/` (temp build weryfikacyjny test-reviewera) nie został usunięty — `rm` zablokowany w auto-mode; nie wchodzi w skład change'usa (commit selektywny), do usunięcia ręcznie.
# Instructions

Odpowiadaj po polsku, krótko i technicznie. Kod i nazwy identyfikatorów po angielsku.

## Workflow

1. Przeczytaj README i wskazany plik zadań (`tasks/milestone_NN/NN-*.md`) oraz aktualny kod. Zadania pogrupowane są w katalogach kamieni milowych (`tasks/milestone_*/`); wewnątrz katalogu kolejność plików wyznacza kolejność zależności.
2. Przed każdą implementacją zaproponuj plan: zakres, pliki, decyzje, testy i ryzyka. W razie niejasności zapytaj. Zatrzymaj się i czekaj na akceptację użytkownika.
3. Po akceptacji wykonaj tylko jedno zadanie. Nie przechodź samodzielnie do następnego.
4. Uruchom odpowiednie testy/build; podaj wyniki i ograniczenia. Zaktualizuj status zadania i README, jeśli zmieniły się instrukcje.
5. Nie commituj bez zgody. Nie nadpisuj zmian użytkownika. Nie zapisuj sekretów.

## Architecture

- Prototyp, nie pełny CRM. Minimalna złożoność.
- Core nie zależy od logiki Customers ani Products.
- Moduły frontendu rejestrują trasy i menu przez wspólny kontrakt. Centralna lista importów jest dopuszczalna; nie edytuj routera przy dodaniu modułu.
- Backend udostępnia stan modułów; frontend filtruje trasy i menu. Backend również blokuje API wyłączonego modułu.
- Początkowo zmiana statusu obowiązuje po odświeżeniu aplikacji. Brak runtime plugin loading.
- SQL Server lokalny, migracje FluentMigrator, connection string przez user-secrets lub zmienne środowiskowe.
- Bez logowania, uprawnień, kart roboczych, DLL pluginów i rozbudowanego UI w tym prototypie.
- Nie dodawaj zależności bez uzasadnienia. Preferuj małe, testowalne kontrakty.

## Agent skills

### Issue tracker

Zgłoszenia i specyfikacje jako lokalne pliki markdown w `.scratch/<feature-slug>/`. Szczegóły: `docs/agents/issue-tracker.md`.

### Triage labels

Domyślne etykiety: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. Szczegóły: `docs/agents/triage-labels.md`.

### Domain docs

Single-context: jeden `GLOSSARY.md` i `docs/adr/` w katalogu głównym. Szczegóły: `docs/agents/domain.md`.

## Mandatory Post-Implementation Review

After completing every implementation task, you MUST run the following review workflow before considering the task complete.

### Review process

1. Run agents sequentially, never in parallel:
   - `architecture-reviewer`
   - `code-reviewer`
   - `test-reviewer`
2. Each agent independently reviews the actual changes and returns `APPROVED` or `CHANGES REQUIRED`.
3. Collect and analyze all reports. Verify findings before acting on them.
4. Fix confirmed issues yourself. Reviewers must never modify files.
5. After corrections, rerun ALL three reviewers in the same order.
6. Repeat until all three agents return `APPROVED`.

### Rules

- Never ignore unresolved findings or blindly apply incorrect suggestions.
- Any subsequent code changes require another complete review cycle.
- If a genuine blocker prevents approval, stop and report it.
- Do not start the next task until the current task passes all reviews.

### Final report

Summarize review results, identified issues, implemented fixes, test results and the number of review cycles.

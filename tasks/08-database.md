# 08. SQL Server i aktywność modułów

Status: pending

## Zakres
Dodaj FluentMigrator, bazę lokalną, migracje Modules, Customers, Products i dane startowe. Zastąp repozytoria pamięciowe trwałym zapisem. GET /api/modules zwraca statusy. Backend blokuje API wyłączonych modułów; frontend filtruje trasy i menu po pobraniu statusów.

## Kryteria akceptacji
Dane przetrwają restart; wyłączony moduł nie ma tras, menu ani dostępu do API.

## Proces
Najpierw przedstaw plan i czekaj na akceptację. Po implementacji zweryfikuj kryteria i zaktualizuj status.

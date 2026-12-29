# Phase 11.37 — Customer Ledger Source Trace & Opening Balance Report

## 1. Source Trace for `Sundry Debtor A`
- **MySQL `ledgers` query (`WHERE name = 'Sundry Debtor A'`):** `[]` (**0 rows**).
- **MySQL `export_queue`:** No pending `MASTER` for `Sundry Debtor A`.
- **TallyPrime (`Balaji Softwaren Limited`):** `HAS_SUNDRY_DEBTOR_A=False`.
- **Classification of Voucher `#14`:** **`NEEDS_SOURCE_DATA`** (it was a disposable Phase 11.34 `voucher_entries` fixture string; no ledger master was invented).

## 2. Opening Balance Sign Analysis (`Master #12`: `100` -> `-100.00`)
- `Master #12` (`P11_32_1_LEDGER_1797413514241`) has `parentGroup: Sundry Debtors` and `openingBalance: 100` (debit balance).
- In Tally XML, **debit** amounts are negative (`<OPENINGBALANCE>-100.00</OPENINGBALANCE>`) and **credit** amounts are positive.

## 3. Regression & Safety
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.
- **Safety:** Read-only only; TallyPrime and MySQL `export_queue` remain unchanged (`AutoSyncEnabled=false`).

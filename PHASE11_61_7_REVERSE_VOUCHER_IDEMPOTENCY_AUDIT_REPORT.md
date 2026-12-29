# Phase 11.61.7 — Reverse Voucher Idempotency and Orchestrator Audit Report

## 1. Stage 1 — C# Orchestrator Paths (`SyncOrchestrator.cs`)
- Both `PushMastersAsync` (`SyncOrchestrator.cs:113-117`) and `PushVouchersAsync` (`SyncOrchestrator.cs:130-134`) resolve `companyGuid` from `_connectionManager.DiscoverLoadedCompaniesAsync(cancellationToken)` (`TallyCompanyInfo.Identifier`) matching `companyName`, and pass `new { companyName, companyGuid, ... }` to `CustomerDataApiClient`.
- `CustomerDataApiClient.ValidateReverseSyncPayload` rejects missing/whitespace `companyName` or `companyGuid` locally before any HTTP request.

---

## 2. Stage 2 — PHP Voucher Persistence & Unique Key (`index.php:79-114`)
- **Unique Key**: `uk_vouchers_company_guid` on `(company_id, tally_guid)`.
- **Idempotency**: `INSERT INTO vouchers (...) VALUES (...) ON DUPLICATE KEY UPDATE ...` inside a PDO transaction (`beginTransaction` / `commit` / `rollBack`).
- **Concurrency & Rollback**: `uk_vouchers_company_guid` prevents concurrent duplicate rows for the same `(company_id, tally_guid)`, and `rollBack()` protects against partial writes on failure or `UNBALANCED_VOUCHER`.

---

## 3. Stage 3 — Existing Test Voucher (`vouchers.id=3`)
- **Hostinger `vouchers.id=3`**: `company_id=1`, `tally_guid="13565d80-9e31-4059-acaf-291893059f95"`, `voucher_number="FSS_BIDI_VCH_20261217_P1"`, `voucher_type="Payment"`, `total_amount=100.0000`, `source_system="tally-web"`.
- **Classification**: Website-originated voucher imported into TallyPrime in Phase 11.59.2.

---

## 4. Stage 4 — Tests & Safety Confirmation
- **`.NET Release` (`dotnet test -c Release --verbosity minimal`, Phase 11.61.6)**: **66 passed, 0 failed, 10 skipped, 76 total**.
- **Safety**: Strictly read-only; no live reverse-sync calls; no Hostinger writes; `export_queue` `#1` & `#2` remain `PENDING`; `AutoSyncEnabled=False`.

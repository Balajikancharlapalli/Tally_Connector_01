# Phase 11.61.10 — Reverse Voucher Live-Test Preflight Report

## Final Verdict: `READY_FOR_ONE_CONTROLLED_TEST`

---

## 1. Stage 1 — Hostinger TEST Database Verification (`u588459601_tally`)
- **`tally_companies.id=1`**: `company_guid="c3dd2df8-0d65-4446-891b-f7cb248f13a9"`, `company_name="Balaji Softwaren Limited"`.
- **`vouchers.id=3`**: `company_id=1`, `voucher_number="FSS_BIDI_VCH_20261217_P1"`, `source_system="tally-web"` (unchanged).
- **`ledgers.id=6`**: `company_id=1`, `name="FSS_TALLY_TO_WEB_20261217_P1"`, `source_system="TALLY"` (unchanged).
- **`export_queue`**: `id=1` (`PENDING`, `ledger-5`) and `id=2` (`PENDING`, `voucher-3`) (unchanged).

---

## 2. Stage 2 & 3 — API & Connector Verification
- **PHP API (`src/Cloud/FSS.CustomerData.PHP/index.php`)**: `resolveCanonicalCompanyId` + `FOR UPDATE` source protection + `409 VOUCHER_SOURCE_CONFLICT` + `inserted`/`updated`/`rejected` counts active.
- **C# Connector (`SyncOrchestrator.cs` & `CustomerDataApiClient.cs`)**: Resolves `TallyCompanyInfo.Identifier` (`companyGuid`) and validates both `companyName` and `companyGuid` locally before `PushVouchersAsync`.
- **`AutoSyncEnabled`**: `False`.

---

## 3. Stage 4 — MySQL Engine & Locking Assessment
- **`vouchers` Storage Engine**: **`InnoDB`**.
- **Locking**: `SELECT ... FOR UPDATE` inside `beginTransaction()` acquires row-level locks on existing `(company_id, tally_guid)` rows, and `uk_vouchers_company_guid` prevents concurrent duplicate inserts.

---

## 4. Safety Confirmation
- Strictly read-only; no voucher creation, no reverse-sync API calls, no database writes, and no queue acknowledgements. Awaiting explicit authorization for one controlled Tally-to-Hostinger voucher test.

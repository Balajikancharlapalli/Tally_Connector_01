# Phase 11.61 — Reverse Voucher Sync Contract and Company Mapping Audit Report

## Verdicts
- **Company Mapping Audit**: **`PASSED`** (explained)
- **Reverse Voucher Contract Audit**: **`PASSED`** (compatible)

---

## 1. Stage 1 — Company Identity Audit (`tally_companies` in `u588459601_tally`)
- `id=1`: `company_guid="bf70a872-c53a-45a1-9a55-7d9b7b487fa7"`, `company_name="Default Company"`, `tally_version="TallyPrime"` (used by `tally-web`).
- `id=2`: `company_guid="Balaji Softwaren Limited"`, `company_name="Balaji Softwaren Limited"`, `tally_version="TallyPrime"` (created by `index.php` `INSERT ... ON DUPLICATE KEY UPDATE` when `companyName="Balaji Softwaren Limited"` was sent without `companyGuid="bf70a872-c53a-45a1-9a55-7d9b7b487fa7"`).

---

## 2. Stage 2 — Voucher Source Verification
- `FSS_BIDI_VCH_20261217_P1` (`Payment`, `2026-12-31`, Dr `100` `FSS_BIDI_LEDGER_20261217_P2` / Cr `100` `AA`) was verified in `Balaji Softwaren Limited` in Phase 11.59.2 (`CREATED=1`, `LASTVCHID=23`, `<VOUCHER>1</VOUCHER>`).

---

## 3. Stage 3 — PHP & C# Voucher Push Contract Audit
- **C# Caller (`SyncOrchestrator.cs:129`)**:
  `_customerDataApi.PushVouchersAsync(customerCfg, new { companyName, vouchers = vRes.Vouchers }, cancellationToken)`
- **PHP Endpoint (`src/Cloud/FSS.CustomerData.PHP/index.php:79-114`)**:
  - Validates non-empty `companyName` and array `vouchers`.
  - Validates Dr == Cr (`UNBALANCED_VOUCHER` if `abs($dr - $cr) > 0.01`).
  - Upserts `vouchers` with `source_system='TALLY'` inside a transaction and returns `200 {"status":"OK","persisted":N}`.
- **Result**: Contract is compatible.

---

## 4. Stage 4 — Tests & Safety
- **`.NET Release` (`dotnet test -c Release --no-build --verbosity minimal`)**: **63 passed, 0 failed, 10 skipped, 73 total**.
- **Safety**: No live voucher push executed; no Hostinger writes; `export_queue` `#1` & `#2` remain `PENDING`; `AutoSyncEnabled=False`.

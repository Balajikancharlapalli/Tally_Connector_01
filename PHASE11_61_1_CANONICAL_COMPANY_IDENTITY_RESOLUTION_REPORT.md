# Phase 11.61.1 — Canonical Company Identity and Duplicate Mapping Resolution Audit

## Verdict: `READY_FOR_CONTROLLED_RECONCILIATION`

---

## 1. Stage 1 — Complete Dependency Audit (`u588459601_tally`)
- **`company_id=1`** (`company_guid="bf70a872-c53a-45a1-9a55-7d9b7b487fa7"`, `company_name="Default Company"`):
  - `ledgers`: `5` rows (including website ledger `id=5` `FSS_BIDI_LEDGER_20261217_P2`).
  - `vouchers`: `3` rows (including website voucher `id=3` `FSS_BIDI_VCH_20261217_P1`).
  - `export_queue`: `3` rows (including `#1` `ledger-5` and `#2` `voucher-3`).
- **`company_id=2`** (`company_guid="Balaji Softwaren Limited"`, `company_name="Balaji Softwaren Limited"`):
  - `ledgers`: `1` row (reverse-pushed ledger `id=6` `FSS_TALLY_TO_WEB_20261217_P1`).
  - `vouchers`: `0` rows.
  - `export_queue`: `0` rows.
- **Root Cause**: `tally-web` (`getDefaultCompanyId`) uses `company_id=1`, whereas `index.php` (`POST /v1/sync/push/masters` & `/v1/sync/push/vouchers`) upserts `tally_companies` by `$body['companyGuid'] ?? $companyName`, creating `company_id=2` when `companyGuid` is omitted.

---

## 2. Stage 2 — Canonical Mapping Design
- **Canonical Record**: `company_id=1` (`company_guid="bf70a872-c53a-45a1-9a55-7d9b7b487fa7"`), with `company_name` updated to `"Balaji Softwaren Limited"`.
- **PHP Resolution Fix**: In `index.php`, resolve `company_id` from `X-Company-Id` / `companyId` when provided (verifying it exists in `tally_companies`) before falling back to `company_guid` upsert.

---

## 3. Stage 3 — Proposed Non-Destructive SQL Migration (Not Executed)
```sql
START TRANSACTION;
UPDATE ledgers SET company_id = 1 WHERE id = 6 AND company_id = 2;
UPDATE tally_companies SET company_name = 'Balaji Softwaren Limited' WHERE id = 1;
DELETE FROM tally_companies WHERE id = 2;
COMMIT;
```
- **Rollback**: Restore `tally_companies` `id=2` (`company_guid='Balaji Softwaren Limited'`, `company_name='Balaji Softwaren Limited'`), revert `ledgers.id=6` to `company_id=2`, and revert `tally_companies.id=1` `company_name` to `'Default Company'`.
- **Impact**: Website ledger `id=5` and voucher `id=3` remain on `company_id=1`; reverse ledger `id=6` moves to `company_id=1` alongside them.

---

## 4. Safety Confirmation
- No Hostinger writes or migrations executed; `export_queue` `#1` & `#2` remain `PENDING`; `AutoSyncEnabled=False`.

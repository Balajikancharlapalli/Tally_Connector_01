# Phase 11.61.2 — Verify Canonical Company Identity Before Reconciliation Report

## Verdict: `CANONICAL_IDENTITY_NOT_CONFIRMED`

Neither `tally_companies.id=1` nor `tally_companies.id=2` currently holds the true TallyPrime company GUID.

---

## 1. Stage 1 & 2 — TallyPrime Company Identity vs Hostinger `tally_companies`
- **Actual TallyPrime (`127.0.0.1:9000`, `CompGuidCheck`)**:
  - `NAME`: `Balaji Softwaren Limited`
  - `GUID`: **`c3dd2df8-0d65-4446-891b-f7cb248f13a9`**
- **Hostinger `id=1`**: `company_guid="bf70a872-c53a-45a1-9a55-7d9b7b487fa7"`, `company_name="Default Company"` (**website placeholder**).
- **Hostinger `id=2`**: `company_guid="Balaji Softwaren Limited"`, `company_name="Balaji Softwaren Limited"` (**company-name fallback**).

---

## 2. Stage 3 — Complete Dependency & Schema Audit (`u588459601_tally`)
- **Foreign Keys referencing `tally_companies`**: `cost_centres`, `godowns`, `groups`, `ledgers`, `stock_groups`, `stock_items`, `sync_jobs`, `units`, `vouchers`, `voucher_types` (10 FKs).
- **All tables with `company_id`**: `cost_centres`, `error_logs`, `export_queue`, `godowns`, `groups`, `import_queue`, `ledgers`, `stock_groups`, `stock_items`, `sync_conflicts`, `sync_jobs`, `sync_records`, `units`, `vouchers`, `voucher_types` (15 tables).

---

## 3. Stage 4 & 5 — Recommended Reconciliation Plan (Not Executed)
```sql
START TRANSACTION;
UPDATE ledgers SET company_id = 1 WHERE id = 6 AND company_id = 2;
UPDATE tally_companies
   SET company_guid = 'c3dd2df8-0d65-4446-891b-f7cb248f13a9',
       company_name = 'Balaji Softwaren Limited'
 WHERE id = 1;
DELETE FROM tally_companies WHERE id = 2;
COMMIT;
```
- **Rollback**: Restore `tally_companies.id=2` (`'Balaji Softwaren Limited'`), revert `ledgers.id=6` to `company_id=2`, and revert `tally_companies.id=1` to `company_guid='bf70a872-c53a-45a1-9a55-7d9b7b487fa7'`, `company_name='Default Company'`.
- **Safety**: No Hostinger writes or migrations executed; `AutoSyncEnabled=False`.

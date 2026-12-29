# Phase 11.61.3 — Canonical Company Reconciliation Dry Run Report

## Verdict: `READY_FOR_AUTHORIZED_MIGRATION`

---

## 1. Stage 1 & 2 — Complete Row Inventory & Constraint Analysis (`u588459601_tally`)
- **Tables with rows (`company_id IN (1, 2)`)**:
  - `export_queue`: `company_id=1` -> `3` rows; `company_id=2` -> `0` rows.
  - `ledgers`: `company_id=1` -> `5` rows (`id=1..5`); `company_id=2` -> `1` row (`id=6` `FSS_TALLY_TO_WEB_20261217_P1`).
  - `vouchers`: `company_id=1` -> `3` rows (`id=1..3`); `company_id=2` -> `0` rows.
- **All other 12 `company_id` tables** (`cost_centres`, `error_logs`, `godowns`, `groups`, `import_queue`, `stock_groups`, `stock_items`, `sync_conflicts`, `sync_jobs`, `sync_records`, `units`, `voucher_types`): `0` rows for both `company_id=1` and `company_id=2`.
- **Collision Check**: `COLLISION_IN_COMPANY_1=0` (no name or `tally_guid` collision for `FSS_TALLY_TO_WEB_20261217_P1` in `company_id=1`).
- **FK Conclusion**: No other tables reference `company_id=2`; `tally_companies.id=2` can be safely deleted after reassigning `ledgers.id=6` to `company_id=1`.

---

## 2. Stage 3 — PHP Code Correction Plan (`src/Cloud/FSS.CustomerData.PHP/index.php`)
- Resolve `company_id` from `X-Company-Id` / `companyId` when provided (verifying it exists in `tally_companies`), and reject conflicting `companyGuid` vs `companyId` with `400`.
- Require `companyGuid` (from TallyPrime `c3dd2df8-0d65-4446-891b-f7cb248f13a9`) rather than substituting `companyName` as `company_guid`.
- Apply the same resolution helper to both `POST /v1/sync/push/masters` and `POST /v1/sync/push/vouchers`.

---

## 3. Stage 4 & 5 — Prepared Migration, Rollback & Verification SQL (Not Executed)

### Migration SQL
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

### Rollback SQL
```sql
START TRANSACTION;
INSERT INTO tally_companies (id, company_guid, company_name, tally_version)
VALUES (2, 'Balaji Softwaren Limited', 'Balaji Softwaren Limited', 'TallyPrime');
UPDATE ledgers SET company_id = 2 WHERE id = 6 AND company_id = 1;
UPDATE tally_companies
   SET company_guid = 'bf70a872-c53a-45a1-9a55-7d9b7b487fa7',
       company_name = 'Default Company'
 WHERE id = 1;
COMMIT;
```

### Post-Migration Verification SQL
```sql
SELECT id, company_guid, company_name FROM tally_companies ORDER BY id;
SELECT id, company_id, name, source_system FROM ledgers WHERE id IN (5, 6) ORDER BY id;
SELECT id, company_id, voucher_number FROM vouchers WHERE id = 3;
SELECT id, company_id, record_type, status, integration_id FROM export_queue WHERE id IN (1, 2) ORDER BY id;
```

---

## 4. Safety Confirmation
- No Hostinger writes or migrations executed; `AutoSyncEnabled=False`.

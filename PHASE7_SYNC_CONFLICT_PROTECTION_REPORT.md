# Phase 7 — Bidirectional Sync Conflict Protection & Data Safety Report

## 1. Versioning & Conflict Policy
- **Same-Source Ordering (`source_system = 'TALLY'`):** Ordered by Tally `alter_id` per `(company_id, tally_guid)`.
  - `incomingAlterId > existingAlterId` (or `existingAlterId == 0`): accepted and updated.
  - `incomingAlterId <= existingAlterId` (when both `> 0`): rejected as stale/duplicate (`staleSkipped`), leaving the newer record intact.
- **Cross-Source Concurrent Modification (`source_system != 'TALLY'`):**
  - When an incoming Tally update targets a record whose `source_system` is `'WEB'` or `'CLOUD'`, the update is **not** applied.
  - Both payloads are preserved in `sync_conflicts` (`resolution_status = 'OPEN'`) for manual review/resolution.
- **Accounting Data Protection:**
  - `POST /v1/sync/push/vouchers` validates that `SUM(debit) == SUM(credit)` (within `0.01`) before writing; unbalanced vouchers return `400 UNBALANCED_VOUCHER` and roll back the transaction.

## 2. Schema & Files Changed
- **Schema Changes:** None required — `sync_conflicts`, `ledgers`, and `vouchers` already contain `alter_id`, `source_system`, `tally_guid`, `tally_payload_json`, `cloud_payload_json`, and `resolution_status`.
- **Modified:** `src/Cloud/FSS.CustomerData.API/src/app.js`
- **Backup:** `src/Cloud/FSS.CustomerData.API/src/app.js.bak.phase7`

## 3. Live Test Evidence (`127.0.0.1:4100` & `127.0.0.1:33062`)
1. **Newer (`alterId=10`) -> Stale (`alterId=5`) -> Duplicate (`alterId=10`):**
   - `r1`: `persisted: 1`, `r2`: `staleSkipped: 1`, `r3`: `staleSkipped: 1`.
   - MySQL `ledgers`: `opening_balance = 1000.0000`, `alter_id = 10` (preserved).
2. **Concurrent Cross-Source (`source_system = 'WEB'`):**
   - `r4`: `persisted: 0, conflicts: 1`.
   - MySQL `ledgers`: `opening_balance = 500.0000, source_system = 'WEB'` (preserved).
   - MySQL `sync_conflicts`: `record_type = 'LEDGER', resolution_status = 'OPEN'`.
3. **Unbalanced Voucher Rollback:**
   - Debit `500` vs Credit `300` -> HTTP `400`, MySQL `vouchers` count = `0`.

## 4. Regression Results
- **Customer Data API (`npm test`):** **5 passed, 0 failed**.
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.
- **FSS Platform API (`npm test`):** **31 passed, 0 failed**.

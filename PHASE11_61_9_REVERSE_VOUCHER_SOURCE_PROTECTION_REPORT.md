# Phase 11.61.9 — Reverse Voucher Source Protection and PHP Test Suite Report

## 1. Source Ownership Protection (`src/Cloud/FSS.CustomerData.PHP/index.php`)
- `POST /v1/sync/push/vouchers` now locks `(company_id, tally_guid)` inside the transaction using `SELECT id, source_system FROM vouchers WHERE company_id = ? AND tally_guid = ? FOR UPDATE`:
  - **`source_system === 'tally-web'`**: Rolls back and returns **HTTP `409`** `{"error":"VOUCHER_SOURCE_CONFLICT","inserted":0,"updated":0,"rejected":1}` without modifying the website voucher.
  - **Existing `TALLY`-owned row**: Updates and increments `updated`.
  - **New voucher**: Inserts with `source_system='TALLY'` and increments `inserted`.
- **Response**: `{"status":"OK","persisted":N,"inserted":I,"updated":U,"rejected":0}`.

---

## 2. Isolated PHP Test Suite (`src/Cloud/FSS.CustomerData.PHP/tests/VoucherPushTest.php`)
- Executed inside `fss-php-test` against isolated in-memory SQLite PDO (`php -d zend.assertions=1 /app/tests/VoucherPushTest.php`):
  - **7/7 assertions passed** (`PHP_VOUCHER_TESTS_PASSED=7`): missing/unknown/mismatched `companyGuid`/`companyId` (`400`), first Tally insert (`inserted=1`), repeated/changed Tally update (`updated=1`), `tally-web` conflict (`409 VOUCHER_SOURCE_CONFLICT`), and unbalanced voucher rollback (`400 UNBALANCED_VOUCHER`).

---

## 3. Regression Verification
- **`php -l /app/index.php`**: `No syntax errors detected in /app/index.php`.
- **`.NET Release` (`dotnet test -c Release --no-build --verbosity minimal`)**: **Passed: 66, Failed: 0, Skipped: 10, Total: 76**.

---

## 4. Safety Confirmation
- No live reverse-sync API calls; no Hostinger writes; `vouchers.id=3` and `export_queue` `#1` & `#2` untouched; `AutoSyncEnabled=False`.

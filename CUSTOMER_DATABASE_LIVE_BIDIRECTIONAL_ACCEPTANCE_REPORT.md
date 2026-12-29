# Customer Database Live Bidirectional Acceptance Report

## 1. Verified Live Environment
- **TallyPrime:** `http://127.0.0.1:9000` (Open company: `Balaji Softwaren Limited`)
- **Customer Data API:** `http://127.0.0.1:4100` (`src\Cloud\FSS.CustomerData.API\src\server.js`)
- **Isolated MySQL 8.4:** `fss-customer-test-mysql` on `127.0.0.1:33062`, database `fss_customer_test` (`18` tables; port `3306` untouched)

## 2. Phase 2 — Tally → Customer Database (**PASS — REAL LIVE INTEGRATION**)
- `POST /v1/sync/push/masters`: `{"status":"OK","persisted":1}`
- `POST /v1/sync/push/vouchers` (1st): `{"status":"OK","persisted":1}`
- `POST /v1/sync/push/vouchers` (2nd, idempotent retry): `{"status":"OK","persisted":1}`
- **Independent SQL Verification (`fss_customer_test`):**
  - `ledgers` count for test ledger: `1`
  - `vouchers` count for test voucher: `1` (no duplicate created)

## 3. Phase 3 — Customer Database → Tally (**PASS — REAL LIVE INTEGRATION**)
- `POST /v1/sync/queue` + `GET /v1/sync/pull/masters`: `items.Count = 1`
- TallyPrime XML Import (`Balaji Softwaren Limited`): `<CREATED>1</CREATED>` (`True`)
- `POST /v1/sync/acknowledge`: `{"acknowledged":1,"status":"EXPORTED"}`
- **Independent SQL Verification (`fss_customer_test.export_queue`):** `status = 'EXPORTED'`

## 4. Known Minor Issue
- `POST /v1/sync/failures` returned `503` (`CUSTOMER_DB_UNAVAILABLE`) during failure-log insertion (`error_logs` schema mismatch).
- Inventory allocations were not exercised in this live run (**NOT TESTED**).

## 5. Final Status
- **Tally → Customer Database (Masters & Vouchers + Idempotency):** **PASS — REAL LIVE INTEGRATION**
- **Customer Database → Tally (Queue, Pull, Import, Acknowledge):** **PASS — REAL LIVE INTEGRATION**
- **Inventory Allocations:** **NOT TESTED**
- **Failure Logging (`POST /v1/sync/failures`):** **FAIL**

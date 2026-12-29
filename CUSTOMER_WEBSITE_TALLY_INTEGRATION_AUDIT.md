# Customer Website Tally Integration Audit

## 1. Existing Website & `https://ionox.in/Tally/test.js` Findings
- **`https://ionox.in/Tally/test.js`:** Confirmed to serve static JavaScript (`Content-Type: application/x-javascript`), not a running REST API, which is why `CustomerDataApiClient.ValidateUrl()` reports `Invalid API`.
- **Customer Website (`localhost:3000`):** The external website source code and its MySQL schema (where ledgers `AA`, `AB` and vouchers are stored) are **not** located in `C:\Users\Balu\.gemini\antigravity\scratch\FSS-Tally-Connector`.

## 2. FSS Customer Data API (`src\Cloud\FSS.CustomerData.API`)
- **Expected Endpoints (`CustomerDataApiClient.cs`):**
  - `GET /health` → `200 OK` JSON
  - `GET /v1/sync/status` → `200 OK` JSON
  - `POST /v1/sync/push/{masters,vouchers,reports}`
  - `GET /v1/sync/pull/{masters,vouchers}`
  - `POST /v1/sync/acknowledge`, `POST /v1/sync/failures`
- **Authentication:** `Authorization: Bearer <key>` or `X-API-Key: <key>` (`CUSTOMER_API_KEY`) + optional `X-Tenant-Id` / `X-Company-Id`.

## 3. Missing Information Required Before Implementation
1. Local path to the customer website project (running on `localhost:3000`).
2. Exact MySQL table & column definitions for the website's `ledgers` and `vouchers` tables.
3. Whether the website's MySQL database should be exposed via `FSS.CustomerData.API` or an adapter route added directly to the website's backend.

## 4. Recommended Next Step
Once the website project path and schema are provided, map its `ledgers` and `vouchers` tables to the `FSS.CustomerData.API` contract (`/health`, `/v1/sync/status`, `/v1/sync/push/*`, `/v1/sync/pull/*`, `/v1/sync/acknowledge`) and test locally on `http://127.0.0.1:<port>` before hosting.

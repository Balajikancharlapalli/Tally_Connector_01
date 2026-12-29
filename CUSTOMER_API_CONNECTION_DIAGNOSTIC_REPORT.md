# Customer Data API Connection Diagnostic Report

## 1. Root Cause
1. **`/health` is intentionally protected** by `requireCustomerAuth` in `src/Cloud/FSS.CustomerData.API/src/app.js:48`, so unauthenticated `GET http://127.0.0.1:4100/health` returns `401 Unauthorized` (`{"error":"UNAUTHORIZED","message":"Invalid or missing Customer API key."}`).
2. **Loopback HTTP (`http://127.0.0.1:4100`) is permitted** by `CustomerDataApiClient.ValidateUrl` (`uri.IsLoopback` check at `src/Infrastructure/API/CustomerDataApiClient.cs:86`).
3. **Why Desktop shows `Invalid API`:** Before clicking **TEST CONNECTION** (or when `Authentication Type` is `None` / `Credential` is empty / initial load before saving), the UI status is not yet validated against `/health` + `/v1/sync/status`.

## 2. Verified Authentication Contract
- **Endpoint 1:** `GET http://127.0.0.1:4100/health` -> `200 {"status":"healthy","database":"connected","version":"1.0.0"}`
- **Endpoint 2:** `GET http://127.0.0.1:4100/v1/sync/status` -> `200 {"status":"IDLE","version":"1.0.0"}`
- **Required Headers (`ApiKeyHeader`):**
  - `X-API-Key`: `CUSTOMER_API_KEY` from `src\Cloud\FSS.CustomerData.API\.env`
  - `X-Tenant-Id`: `tenant-test-1`
  - `X-Company-Id`: `1`

## 3. Corrective Action
In the Desktop **Settings** screen:
1. Set **Authentication Type** to `ApiKeyHeader`.
2. Enter the `CUSTOMER_API_KEY` value in **API Key / Credential**.
3. Set **Tenant ID** to `tenant-test-1` and **Company Identifier** to `1`.
4. Click **TEST CONNECTION** (should transition to `Connected`), then **SAVE CONFIGURATION**.

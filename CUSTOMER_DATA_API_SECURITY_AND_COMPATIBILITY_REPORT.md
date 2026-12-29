# Customer Data API — Security & Compatibility Report

## 1. Authentication & Separation
- Uses standalone timing-safe `CUSTOMER_API_KEY` (`Authorization: Bearer` or `X-API-Key`).
- Does **not** use FSS Platform `authenticate` middleware or accept FSS Platform JWTs.
- Missing or invalid keys return `HTTP 401`.

## 2. Tenant & Company Isolation
- `X-Tenant-Id` is validated against `ALLOWED_TENANT_ID` (`403 FORBIDDEN_TENANT`).
- `X-Company-Id` is validated against `ALLOWED_COMPANY_ID` (`403 FORBIDDEN_COMPANY`).

## 3. Endpoint Compatibility (`CustomerDataApiClient.cs`)
- All 9 desktop-required endpoints (`GET /health`, `GET /v1/sync/status`, `POST /v1/sync/push/{masters,vouchers,reports}`, `GET /v1/sync/pull/{masters,vouchers}`, `POST /v1/sync/acknowledge`, `POST /v1/sync/failures`) plus `POST /v1/sync/queue` are implemented and verified.

## 4. Test Results
- `npm.cmd test` (`src\Cloud\FSS.CustomerData.API`): **5 passed, 0 failed, 0 skipped**.

## 5. Verdict
**READY FOR DEPLOYMENT REVIEW**

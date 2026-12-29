# Customer API Source-to-Client Compatibility Report

## 1. Source Inspection (`https://ionox.in/Tally/test.js`)
- `test.js` exports `createTwoWaySyncRouter()` (an Express `Router`, **not** a standalone runnable `express()` application with `app.listen()`).
- It imports `./middleware/auth.js` (`authenticate`) and `./db/pool.js` (`getCustomerPool`, `validateCustomerId`).

## 2. Endpoint Compatibility Matrix

| Method | Route | In `test.js` | Expected by `CustomerDataApiClient` | Notes |
|---|---|---|---|---|
| `GET` | `/health` | **NO** | **YES** | Required for `ValidateConnectionAsync` |
| `GET` | `/v1/sync/status` | **NO** | **YES** | Required for `ValidateConnectionAsync` |
| `POST` | `/v1/sync/push/masters` | **YES** (`/sync/push/masters`) | **YES** | Must be mounted under `/v1` |
| `POST` | `/v1/sync/push/vouchers` | **YES** (`/sync/push/vouchers`) | **YES** | Must be mounted under `/v1` |
| `POST` | `/v1/sync/push/reports` | **NO** | **YES** | Missing in `test.js` |
| `POST` | `/v1/sync/queue` | **YES** (`/sync/queue`) | Optional (DB→Tally) | Mounted under `/v1` |
| `GET` | `/v1/sync/pull/masters` | **YES** (`/sync/pull/masters`) | **YES** | Mounted under `/v1` |
| `GET` | `/v1/sync/pull/vouchers` | **YES** (`/sync/pull/vouchers`) | **YES** | Mounted under `/v1` |
| `POST` | `/v1/sync/acknowledge` | **YES** (`/sync/acknowledge`) | **YES** | Mounted under `/v1` |
| `POST` | `/v1/sync/failures` | **NO** | **YES** | Missing in `test.js` |

## 3. Security Audit
- **SQL Parameterization:** All queries in `test.js` use `?` placeholders and `ON DUPLICATE KEY UPDATE` for idempotency.
- **Auth & Isolation:** `test.js` currently uses FSS `authenticate` middleware (`req.user.customerId`) instead of standalone customer API-key/Bearer validation + `X-Tenant-Id` / `X-Company-Id` headers.
- **FSS JWT Separation:** `CustomerDataApiClient.cs` never sends FSS Platform JWTs; it uses the customer's own DPAPI-encrypted credential.

## 4. Verdict
**NOT READY — API CONTRACT MISMATCH**
*(Requires a runnable Express entrypoint with `GET /health`, `GET /v1/sync/status`, `POST /v1/sync/push/reports`, `POST /v1/sync/failures`, and standalone customer API-key authentication.)*

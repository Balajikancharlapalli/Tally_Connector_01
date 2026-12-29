# Phase 11.82 — Cloud API 401 Authentication Dependency Audit Report

## Final Verdict: `REAUTHENTICATION_REQUIRED`

---

## 1. Exact Origin of HTTP 401 (`API_UNAUTHORIZED`)
- **Source**: `src/Infrastructure/API/CloudApiClient.cs` (lines `53` and `84`):
  `"Cloud API authentication failed (HTTP {(int)resp.StatusCode}). Please sign in again."`
  mapped to `ErrorCodes.ApiUnauthorized` (`"API_UNAUTHORIZED"`, `TallyEnums.cs:56`).
- **Distinction**: The HTTP 401 came from **FSS Platform/Cloud API** (`CloudApiClient`), **not** from the PHP Customer Data API (`CustomerDataApiClient` at `http://127.0.0.1:4200`, which succeeded in `DRY_RUN` with `API=Connected`).

---

## 2. Authentication Responsibilities
- **`CloudApiClient` (Platform/Cloud API)**: Uses Platform JWT authentication for account/licensing/entitlements and fallback cloud sync.
- **`CustomerDataApiClient` (Customer Data API)**: Uses `X-API-Key` + `X-Tenant-Id` + `X-Company-Id` for `http://127.0.0.1:4200` master/voucher sync.
- **Finding**: The installed service's persisted Cloud/Platform JWT session is expired or missing, causing `CloudApiClient` to return HTTP 401 when `SyncOrchestrator` invokes it during `SYNC_NOW`.

---

## 3. Recommended Smallest Safe Correction
1. Sign in again in the Desktop UI to refresh the persisted Platform/Cloud JWT session, **or**
2. If Customer Data API sync should proceed when `CustomerApiConfig` is configured and valid, ensure `SyncOrchestrator` does not fail on an expired Platform JWT when `CustomerDataApiClient` is active (while preserving licensing enforcement).

---

## 4. Safety Confirmation
- Strictly read-only; no `SYNC_NOW` or `DRY_RUN` invoked; no tokens refreshed; no configuration or source code modified; `AutoSyncEnabled=False`.

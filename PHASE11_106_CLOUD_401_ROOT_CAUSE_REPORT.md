# Phase 11.106 — Cloud API 401 Root-Cause Audit

**Verdict:** `TOKEN_EXPIRED`

## 1. Stage 1 — Client Authentication Construction

- **Client implementation (`src/Infrastructure/API/CloudApiClient.cs`):**
  - `CloudApiClient.SetBearerToken(string token)` attaches the token via `_httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token)`.
  - `PullMastersAsync` sends a `GET` request to `sync/pull/masters?company={companyName}&page={page}&pageSize={pageSize}` and throws `TallyAdapterException(ErrorCodes.ApiUnauthorized, ...)` on HTTP `401` or `403`.
- **Persisted token source:**
  - The token tested in Phase 11.105 was decrypted directly in-memory from `C:\ProgramData\FSS\TallyConnector\connector_config.json` (`EncryptedAccessToken`) using DPAPI `LocalMachine` (`ProtectedData.Unprotect`), matching the exact store used by `FSSTallyConnectorService`.

## 2. Stage 2 — Sanitized JWT Metadata

Decoded header and payload in-memory only (no raw token, segments, signature, email, or user ID exposed):

| Field | Value / Check |
| :--- | :--- |
| **Segment Count** | `3` (valid JWT structure) |
| **Algorithm (`alg`)** | `HS256` |
| **Type (`typ`)** | `JWT` |
| **Issued At (`iat`)** | `2026-12-19 08:05:01Z` |
| **Not Before (`nbf`)** | Not present |
| **Expires At (`exp`)** | `2026-12-19 08:20:01Z` (15-minute lifetime) |
| **Current Time (UTC)** | `2026-12-19 11:44:49Z` |
| **Expired (`exp < now`)** | `True` (expired ~3 hours 24 minutes prior to audit) |
| **Issuer (`iss`) / Audience (`aud`)** | Not present (`HasIss=False`, `HasAud=False`) |
| **Claim Keys** | `sub, customerId, email, role, tokenType, iat, exp` |

## 3. Stage 3 — Cloud API Server-Side Authentication Audit

- **Limitation:** The deployed Cloud API (`https://fssconnector.friendssoftwaresolutions.in`) source code and server-side logs are not present in the local workspace (`C:\Users\Balu\.gemini\antigravity\scratch` contains only `FSS-Tally-Connector` and `tally-web`). Server-side signing-key, issuer/audience configuration, and server logs could not be inspected directly.

## 4. Stage 4 — Issuer vs. Verifier Comparison

| Check | Status | Notes |
| :--- | :--- | :--- |
| **Authorization header format (`Bearer`)** | `PASS` | `CloudApiClient.SetBearerToken` and Phase 11.105 test both use `Authorization: Bearer <token>`. |
| **JWT structure (`3` segments, `HS256`)** | `PASS` | Valid 3-segment `HS256` JWT. |
| **Token expiry (`exp` vs current UTC)** | `FAIL` | `exp` is `2026-12-19 08:20:01Z`; token is expired. |
| **Required claims (`sub`, `customerId`, `role`, `tokenType`)** | `PASS` | All expected identity/role claims are present. |
| **Server signing key / `iss` / `aud` config** | `UNKNOWN` | Cloud API server source/logs unavailable locally. |

## 5. Root Cause

The persisted Platform access token in `C:\ProgramData\FSS\TallyConnector\connector_config.json` has a **15-minute lifetime** (`iat: 2026-12-19 08:05:01Z` to `exp: 2026-12-19 08:20:01Z`). Because no background token refresh occurred before Phase 11.105, the Cloud API rejected the expired JWT with **HTTP 401**.

## 6. Stage 5 — Final Integrity & No-Write Confirmation

- **`FSSTallyConnectorService`:** `Running`, `Auto`, `LocalSystem`
- **`FSS.Connector.Service.dll` SHA-256:** `22A691AE7DF616F562483A3A5DDD93A8AEE89013D7B63564CE4ADD130AA17218`
- **`C:\ProgramData\FSS\TallyConnector\connector_config.json` SHA-256:** `0482EA971E859E00CEA84BF27A51EC17B8F8C400B7B18CB89EF1069397EDFA95`
- **`AutoSyncEnabled`:** `False`
- **No-write confirmation:** No source files, configuration, credentials, services, databases, or Tally records were modified.

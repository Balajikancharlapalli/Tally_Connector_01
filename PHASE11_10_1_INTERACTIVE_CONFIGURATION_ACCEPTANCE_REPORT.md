# Phase 11.10.1 — Interactive Configuration & Service Access Verification Report

## 1. Verified Findings
- **DPAPI Scope (`src/Infrastructure/Security/DpapiSecretProtector.cs`):** Uses `DataProtectionScope.LocalMachine`, so `FSSTallyConnectorService` (`LocalSystem`) **can** decrypt credentials saved by the interactive desktop user in `C:\ProgramData\FSS\TallyConnector\connector_config.json`.
- **Directory ACLs (`C:\ProgramData\FSS\TallyConnector`):**
  - `NT AUTHORITY\SYSTEM:(I)(OI)(CI)(F)`
  - `BUILTIN\Administrators:(I)(OI)(CI)(F)`
  - `BUILTIN\Users:(OI)(CI)(M)`
  - *Security Note:* `LocalMachine` DPAPI + `BUILTIN\Users:(M)` allows any local user on the same Windows host to access the shared config; on multi-user machines, restrict modify/read to the specific desktop user, `SYSTEM`, and `Administrators`.
- **Current Config File:** `C:\ProgramData\FSS\TallyConnector\connector_config.json` -> **NOT FOUND** (`False`, pending user save).

## 2. Required Desktop Settings (Disposable Local Test Environment)
- **Customer API Base URL:** `http://127.0.0.1:4100`
- **Authentication Type:** `ApiKeyHeader` (sends `X-API-Key`)
- **API Key / Credential:** `CUSTOMER_API_KEY` from `src\Cloud\FSS.CustomerData.API\.env` (not printed)
- **Tenant ID:** `tenant-test-1`
- **Company Identifier:** `1`
- **AutoSyncEnabled:** `false`

## 3. Pending User Actions
1. Enter the values above in the Desktop **Settings** screen.
2. Click **TEST CONNECTION** (expected: `Connected`).
3. Click **SAVE CONFIGURATION** to create `C:\ProgramData\FSS\TallyConnector\connector_config.json`.

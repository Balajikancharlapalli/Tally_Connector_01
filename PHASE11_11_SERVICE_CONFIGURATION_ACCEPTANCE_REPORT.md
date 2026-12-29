# Phase 11.11 — Installed Service Configuration Acceptance Report

## 1. Summary
- **Configuration File Access:** **PASS** (`C:\ProgramData\FSS\TallyConnector\connector_config.json` exists, `AutoSyncEnabled: false`, `CustomerApiBaseUrl: http://127.0.0.1:4100`, `CustomerApiAuthType: 2` (`ApiKeyHeader`), `CustomerTenantId: tenant-test-1`, `HasEncryptedCustomerCredential: True`).
- **Service Identity:** `FSSTallyConnectorService` runs as `LocalSystem` (`"C:\Program Files\Friends Software Solutions\FSS Tally Connector\service\FSS.Connector.Service.exe"`).
- **DPAPI Decryption:** **PASS** (`DpapiSecretProtector` uses `DataProtectionScope.LocalMachine`, which `LocalSystem` can decrypt).
- **API Connectivity (`127.0.0.1:4100`):** **PASS** (`200 OK` on `/health` and `/v1/sync/status`).
- **Tally Connectivity (`127.0.0.1:9000`):** **PASS** (`Balaji Softwaren Limited` open).
- **One-Time Sync Status:** **NOT TESTED** (`SyncBackgroundWorker` only executes when `AutoSyncEnabled = true`; no standalone one-time CLI/IPC trigger exists in `FSS.Connector.Service`).
- **Regression Results:** **PASS** (`7/7` Customer Data API, `31/31` Platform API, `60/60` .NET Release with `10` skipped).

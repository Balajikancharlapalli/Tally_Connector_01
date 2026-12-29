# Phase 11.22 — Dry-Run Configuration Diagnosis & Read-Only Preview Report

## 1. Root Cause of `DRY_RUN|NOT_CONFIGURED|WRITES=0`
- `C:\ProgramData\FSS\TallyConnector\connector_config.json` exists and has `CustomerApiBaseUrl: http://127.0.0.1:4100`, `AutoSyncEnabled: false`, and `HasEncryptedCustomerCredential: true`.
- However, `SelectedCompany` is empty (`''`) and `SelectedProduct` is `0` (`Unknown`) because no Tally company has been selected and saved from the Desktop **Dashboard** yet.
- `SyncBackgroundWorker.RunDryRunAsync` checks `string.IsNullOrWhiteSpace(cfg.SelectedCompany)` and returns `DRY_RUN|NOT_CONFIGURED|WRITES=0` without modifying configuration.

## 2. Read-Only Connectivity & Regression Status
- **Customer Data API (`127.0.0.1:4100`):** `200 OK` on `/health` and `/v1/sync/status`.
- **TallyPrime (`127.0.0.1:9000`):** `Balaji Softwaren Limited` open.
- **Regression Suites:** `.NET Release` **60 passed, 0 failed, 10 skipped**; `Customer Data API` **7 passed, 0 failed**; `FSS Platform API` **31 passed, 0 failed**.
- **Next User Action:** In the Desktop **Dashboard**, connect to TallyPrime and select `Balaji Softwaren Limited` so `SelectedCompany` is saved to `connector_config.json`.

# Phase 11.28.1 — Acknowledgement & Read-Only Preview Acceptance Report

## 1. Verdict
**PASS** — C# `CustomerDataApiClient.AcknowledgeAsync` and read-only `PullMastersJsonAsync` preview are verified against `src/Cloud/FSS.CustomerData.PHP/index.php` (`http://127.0.0.1:4200` -> `127.0.0.1:33062` `tallyweb_fss_integration_test`).

## 2. Actual C# `AcknowledgeAsync` & Preview Results
- **Read-Only Preview (`PullMastersJsonAsync`):** `PULL_PREVIEW_HAS_ID=True` (returned `id=11` in `PENDING` state without mutating `export_queue`).
- **Unauthorized `AcknowledgeAsync` (invalid `X-API-Key`):** `ACK_UNAUTH=False`.
- **Authorized `AcknowledgeAsync` (`ids: [11], status: "EXPORTED"`):** `ACK_OK=True`.
- **Unknown ID `AcknowledgeAsync` (`ids: [999999999]`):** `ACK_UNKNOWN=True` (`acknowledged: 0`, no error).
- **MySQL `export_queue` After `AcknowledgeAsync`:** `{"id":11,"status":"EXPORTED"}`.

## 3. Regression & Safety
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.
- **PHP 8.3.37 9-Endpoint & Security Suite:** **PASS**.
- **Safety:** No Tally writes, no `SYNC_NOW`, `AutoSyncEnabled=false` preserved, installed Desktop/service config untouched, no production/staging changes.

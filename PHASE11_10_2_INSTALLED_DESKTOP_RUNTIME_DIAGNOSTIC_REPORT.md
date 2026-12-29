# Phase 11.10.2 — Installed Desktop Runtime Diagnostic Report

## 1. Binary Verification
- **Installed `FSS.Connector.Desktop.exe`:** `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE`
- **Release Publish `FSS.Connector.Desktop.exe`:** `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE` (**Exact match**)

## 2. Running API Process (Port 4100)
- **PID:** `2824` (`C:\Program Files\nodejs\node.exe`, `FSS.CustomerData.API`)

## 3. Exact Request Reproduction (`ApiKeyHeader`, `X-Tenant-Id: tenant-test-1`, `X-Company-Id: 1`)
- **`GET http://127.0.0.1:4100/health`:** `200 {"status":"healthy","database":"connected","version":"1.0.0"}`
- **`GET http://127.0.0.1:4100/v1/sync/status`:** `200 {"status":"IDLE","version":"1.0.0"}`

## 4. Save Behavior & Next Check
- `SaveCustomerApi_Click` only writes `C:\ProgramData\FSS\TallyConnector\connector_config.json` when `ValidateConnectionAsync` returns `IsValid = true`.
- Check the **Logs** tab in the installed Desktop app for `"Customer API test: ..."` or `"Customer API not saved: ..."` to see the exact validation message if the UI still displays `Invalid API`.

## 5. Regression Results
- **Customer Data API (`npm test`):** **7 passed, 0 failed, 0 skipped**.
- **FSS Platform API (`npm test`):** **31 passed, 0 failed, 0 skipped**.
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.

# Customer Data API Desktop Connection & Save Fix Report

## 1. Investigation Summary
- **Handler Trace (`src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`):**
  - `TestCustomerApi_Click` (lines 764–770) builds `CustomerApiConfig` via `BuildCustomerApiConfigFromInputs()` (`RequireHttps: !isLoopback`) and calls `CustomerDataApiClient.ValidateConnectionAsync(cfg)`.
  - `SaveCustomerApi_Click` (lines 772–790) validates `ValidateConnectionAsync(cfg)` and, when `result.IsValid` is `true`, calls `_configStore.SaveCustomerApiSettings(...)` (which persists `C:\ProgramData\FSS\TallyConnector\connector_config.json` using `DataProtectionScope.LocalMachine` and keeps `AutoSyncEnabled=false`).
- **Client Contract (`src/Infrastructure/API/CustomerDataApiClient.cs`):**
  - `ValidateConnectionAsync` (lines 98–138) sends `GET {baseUri}/health` and `GET {baseUri}/v1/sync/status` with `X-API-Key`, `X-Tenant-Id`, and `X-Company-Id`.
  - Verified live against `http://127.0.0.1:4100` (`200 OK` on both endpoints).

## 2. Regression Test Results
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.
- **Customer Data API (`npm test`):** **7 passed, 0 failed, 0 skipped**.
- **FSS Platform API (`npm test`):** **31 passed, 0 failed, 0 skipped**.

## 3. Installer Rebuild Requirement
- No code changes were required; `FSS-Tally-Connector-Setup.exe` (`SHA-256: E705FFE793E80BF10A9452F352B76004A27C317CCE3FDAC47EA183F986B943AD`) already packages the current Release Desktop and Service binaries with `{commonappdata}\FSS\TallyConnector` (`users-modify`).

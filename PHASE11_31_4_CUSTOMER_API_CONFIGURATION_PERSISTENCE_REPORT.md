# Phase 11.31.4 — Customer API Configuration Persistence Report

## 1. Exact Root Cause
- `test_connector_config.json` **did** persist `CustomerApiBaseUrl: 'http://127.0.0.1:4200'`, `AuthType: 2`, `Tenant: tenant-test-1`, `AutoSync: False`, and `HasCred: True`.
- However, `MainWindow_Loaded` in `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs` only called `LoadSavedApiUrl()` (for the Platform URL) and **never** populated `TxtCustomerApiUrl.Text` from `_configStore.Load().CustomerApiBaseUrl` on startup.

## 2. Fix & Files Changed
- **Modified:** `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs` (backup: `MainWindow.xaml.cs.bak.phase11_31_4`)
  - `MainWindow_Loaded` now sets `TxtCustomerApiUrl.Text = savedCfg.CustomerApiBaseUrl` when non-empty.
- **Regression:** `.NET Release` (`dotnet test FSS-Tally-Connector.sln -c Release`): **60 passed, 0 failed, 10 skipped**.
- **Interactive Restart Acceptance:** Test Desktop relaunched with `FSS_TEST_CONFIG_PATH`; pending user confirmation that `http://127.0.0.1:4200` is pre-populated and **TEST CONNECTION** displays `Connected`.

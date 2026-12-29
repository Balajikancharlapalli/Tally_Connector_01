# Phase 11.31.3 — GUI Authentication Diagnosis Report

## 1. Exact Root Cause
In `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`, `BuildCustomerApiConfigFromInputs()` read `CmbCustomerAuthType.SelectedItem` (which defaults to `SelectedIndex="0"` = `"None"` when collapsed in Phase 11.29), causing `CustomerDataApiClient` to omit `X-API-Key` and receive `401  Unauthorized` (`Authentication Failed`) even though `CustomerApiAuthType = ApiKeyHeader` and the DPAPI credential were saved in `test_connector_config.json`.

## 2. Fix & Files Changed
- **Modified:** `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs` (backup: `MainWindow.xaml.cs.bak.phase11_31_3`)
  - When `authType == CustomerApiAuthType.None` and a DPAPI credential is present, `BuildCustomerApiConfigFromInputs()` now falls back to `saved.CustomerApiAuthType` (or `CustomerApiAuthType.ApiKeyHeader`).
- **Regression:** `.NET Release` (`dotnet test FSS-Tally-Connector.sln -c Release`): **60 passed, 0 failed, 10 skipped**.
- **Interactive Retest:** Test Desktop relaunched with `FSS_TEST_CONFIG_PATH`; pending user click of **TEST CONNECTION** and **SAVE CONFIGURATION**.

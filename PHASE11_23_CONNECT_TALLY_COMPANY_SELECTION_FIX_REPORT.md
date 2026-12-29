# Phase 11.23 — Connect Tally & Company Selection Fix Report

## 1. Proven Root Cause
In `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`, `ConnectTally_Click` connected to `127.0.0.1:9000` via `_connectionManager.ConnectAsync`, but **never** called `GetCompaniesAsync()` and **never** saved `SelectedCompany` or `SelectedProduct` to `ConnectorConfigStore`. As a result, `Selected Company` remained `None` and `connector_config.json` retained `SelectedCompany: ''` and `SelectedProduct: 0`.

## 2. Fix & Files Changed
- **Modified:** `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs` (backup: `MainWindow.xaml.cs.bak.phase11_23`)
  - `ConnectTally_Click` now calls `_connectionManager.ActiveAdapter.GetCompaniesAsync()`, selects the discovered company, updates `TxtDashCompany.Text`, and persists `SelectedCompany` and `SelectedProduct` (`status.DetectedProduct`) via `_configStore.Save(...)` while preserving existing API settings, encrypted credentials, and `AutoSyncEnabled=false`.
- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):** `SHA-256: 0268E9ED195172448DBE0EB55F70C6C5045C0815B791B903457A62DB56623D85`.

## 3. Regression & Next Step
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release`):** **60 passed, 0 failed, 10 skipped**.
- **Interactive Desktop Acceptance:** Launch **FSS Tally Connector**, click **Connect Tally**, and verify `Balaji Softwaren Limited` is displayed and saved in `C:\ProgramData\FSS\TallyConnector\connector_config.json`.

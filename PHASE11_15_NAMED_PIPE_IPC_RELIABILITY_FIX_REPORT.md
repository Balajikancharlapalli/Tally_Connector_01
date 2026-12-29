# Phase 11.15 — Named-Pipe IPC Reliability Fix & Desktop Integration Report

## 1. Verdict
**PASS WITH LIMITATIONS** (Code, build, installer, and `.NET Release` tests passed; live PowerShell `Send-Ipc` hung after `INSTALL_EXIT_CODE: 0`, so live IPC response verification remains **NOT VERIFIED**).

## 2. Files Changed & Backups
- **`src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs`** (backup: `SyncBackgroundWorker.cs.bak.phase11_15`):
  - Restricted `PipeSecurity` to `LocalSystemSid`, `BuiltinAdministratorsSid`, and `InteractiveSid` (replacing `AuthenticatedUserSid`).
  - Added 5-second per-request `CancellationTokenSource`, 256-char command length cap, `FlushAsync`, and `WaitForPipeDrain()`.
- **`src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`** (backup: `MainWindow.xaml.cs.bak.phase11_15`):
  - Replaced in-process `SyncOrchestrator` execution in `SyncNow_Click` with `FSSTallyConnectorService_IPC` (`SYNC_NOW`).

## 3. Build, Installer & Regression Results
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release`):** **60 passed, 0 failed, 10 skipped**.
- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):** `SHA-256: 078DF1B3F06785B88EFAF325331EF17BDD50DBE95774221B7A6230EB35F6F0A2`, `INSTALL_EXIT_CODE: 0`.
- **Live PowerShell `Send-Ipc`:** Hung after `INSTALL_EXIT_CODE: 0` (killed).

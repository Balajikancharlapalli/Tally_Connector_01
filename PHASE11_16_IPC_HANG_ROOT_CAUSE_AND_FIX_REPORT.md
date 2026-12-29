# Phase 11.16 — Named-Pipe IPC Hang Root-Cause & Fix Report

## 1. Changes & Build
- **Modified:** `src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs` (backup: `SyncBackgroundWorker.cs.bak.phase11_16`) — removed `WaitForPipeDrain()`.
- **.NET Release Tests (`dotnet test FSS-Tally-Connector.sln -c Release`):** **60 passed, 0 failed, 10 skipped**.
- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):** `SHA-256: D705DB6B99151CCA336E0E417EAD84D4222850656379D31DFEF6D41F7A2AE9D1`, `INSTALL_EXIT_CODE: 0`.

## 2. Live IPC Status
- PowerShell `Send-Ipc` still hung after `INSTALL_EXIT_CODE: 0` and was cancelled, so live `FSSTallyConnectorService_IPC` (`STATUS`, `HISTORY`, `BAD_CMD`) remains **NOT VERIFIED**.

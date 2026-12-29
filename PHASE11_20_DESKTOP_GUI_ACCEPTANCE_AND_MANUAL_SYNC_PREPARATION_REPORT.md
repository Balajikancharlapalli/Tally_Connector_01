# Phase 11.20 — Desktop GUI Acceptance & Manual Sync Preparation Report

## 1. Installed Desktop Verification
- **Installed `FSS.Connector.Desktop.exe` SHA-256:** `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE`
- **Release Publish `FSS.Connector.Desktop.exe` SHA-256:** `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE` (**Exact match**)
- **`SyncNow_Click` (`src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`):** Uses `NamedPipeClientStream` (`FSSTallyConnectorService_IPC`, `SYNC_NOW`) and does not invoke `SyncOrchestrator` directly.
- **Interactive Desktop GUI Acceptance:** **NOT TESTED** (non-interactive session; requires interactive Windows user session).

## 2. Complete `SYNC_NOW` Execution Path & Dry-Run Status
- **Path:** Desktop `SyncNow_Click` -> `FSSTallyConnectorService_IPC` (`SYNC_NOW`) -> `SyncBackgroundWorker.RunManualOnceAsync` (`_syncLock` overlap guard) -> `SyncOrchestrator.ExecuteAsync` -> `CustomerDataApiClient` (`127.0.0.1:4100`) <-> `TallyPrime` (`127.0.0.1:9000`, `Balaji Softwaren Limited`).
- **Dry-Run Limitation:** `SyncOrchestrator` does not have a non-writing dry-run mode, so `SYNC_NOW` was **NOT EXECUTED** (`AutoSyncEnabled=false` preserved).

## 3. Regression Results
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.
- **Customer Data API (`npm test`):** **7 passed, 0 failed, 0 skipped**.
- **FSS Platform API (`npm test`):** **31 passed, 0 failed, 0 skipped**.

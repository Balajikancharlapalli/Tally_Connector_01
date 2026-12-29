# Phase 11.123 — Read-Only Installed Reverse Sync Readiness Audit

**Verdict:** `INSTALLED_REVERSE_SYNC_READY`

## 1. Installed Service & Configuration Verification

- **`FSSTallyConnectorService`:** `Running`, `Auto`, `LocalSystem`
- **Installed `FSS.Connector.Service.dll` SHA-256:** `D5A2216D187E676ABF6E9853CF21595B35C5647BAC021CF9890FBE37FEEE5F44`
- **`C:\ProgramData\FSS\TallyConnector\connector_config.json` SHA-256:** `0482EA971E859E00CEA84BF27A51EC17B8F8C400B7B18CB89EF1069397EDFA95`
  - `AutoSyncEnabled`: `False`
  - `SelectedProduct`: `1` (`TallyPrime`)
  - `SelectedCompany`: `Balaji Softwaren Limited`
  - `CustomerApiBaseUrl`: `http://127.0.0.1:4200`
- **`reverse_sync_checkpoint.json`:** Absent (`False`)

## 2. Execution Path & Bootstrap Behavior

- **`ExecuteAsync` -> `RunOnceAsync` (`SyncBackgroundWorker.cs`):**
  - Guarded by `if (!cfg.AutoSyncEnabled) return false;`.
  - When `AutoSyncEnabled == true`, `RunOnceAsync` invokes `_reverseSyncCoordinator.RunIncrementalCycleAsync(...)` **before** `ExecuteSyncCoreAsync(cfg, cancellationToken)`. Therefore, a forward Platform API `401` does **not** block automatic reverse sync.
  - `SYNC_NOW` (`RunManualOnceAsync`) invokes `ExecuteSyncCoreAsync` directly and does not run `_reverseSyncCoordinator`.
- **First-run bootstrap:**
  - Queries `GetMaxLedgerAlterIdAsync` and `GetMaxVoucherAlterIdAsync` from TallyPrime, saves `IsInitialized = true` atomically, and returns `BOOTSTRAPPED` with `0` pushes (no Customer API push calls, no Tally/DB writes).
- **Independent `BOOTSTRAP_ONLY` IPC command:** Not strictly required because the first `AutoSyncEnabled=true` cycle already bootstraps safely with `0` pushes, but if desired, a 5-line `BOOTSTRAP_ONLY` branch in `RunIpcServerAsync` could invoke `_reverseSyncCoordinator.RunIncrementalCycleAsync` while `AutoSyncEnabled=false`.

## 3. Safety Confirmation

- Strictly read-only audit. No IPC commands, `AutoSyncEnabled` changes, checkpoint creations, or data writes occurred.

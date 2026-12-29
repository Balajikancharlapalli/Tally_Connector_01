# Phase 11.123 — Prepare Controlled Automatic Reverse-Sync Test

**Verdict:** `BOOTSTRAP_ONLY_IMPLEMENTATION_REQUIRED`

## 1. Installed Service & Configuration Verification

- **`FSSTallyConnectorService`:** `Running`, `Auto`, `LocalSystem`
- **Installed `FSS.Connector.Service.dll` SHA-256:** `D5A2216D187E676ABF6E9853CF21595B35C5647BAC021CF9890FBE37FEEE5F44`
- **`ProgramData` (`C:\ProgramData\FSS\TallyConnector\connector_config.json`):**
  - `SelectedCompany`: `Balaji Softwaren Limited`
  - `SelectedProduct`: `1` (`TallyPrime`)
  - `CustomerApiBaseUrl`: `http://127.0.0.1:4200`
  - `AutoSyncEnabled`: `False`

## 2. `BOOTSTRAP_ONLY` IPC Command Check

- Inspected `SyncBackgroundWorker.cs` (`RunIpcServerAsync`): no `BOOTSTRAP_ONLY` IPC command exists (only `STATUS`, `HISTORY`, `DRY_RUN`, `SYNC_NOW`, and `AUTH_CHECK` are implemented).
- **Smallest required source change:** Add a `BOOTSTRAP_ONLY` branch in `RunIpcServerAsync` that calls `_reverseSyncCoordinator.RunIncrementalCycleAsync(...)` only when `!cp.IsInitialized` (or a dedicated `BootstrapOnlyAsync` method on `AutomaticReverseSyncCoordinator`) and returns `BOOTSTRAP_ONLY|BOOTSTRAPPED|WRITES=0` without running forward sync or pushing records.

## 3. Safety Confirmation

- Strictly read-only. No `AutoSyncEnabled` changes, IPC commands, source edits, or data writes occurred.

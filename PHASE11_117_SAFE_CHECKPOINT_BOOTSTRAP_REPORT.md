# Phase 11.117 — Implement Safe First-Run Reverse Sync Checkpoint Bootstrap

**Verdict:** `SAFE_FIRST_RUN_BOOTSTRAP_PASSED`

## 1. Implementation Details

- **`ReverseSyncCheckpointStore.cs`:** Added `IsInitialized` (`bool`) to `CompanyReverseCheckpoint` so an empty company with `0` maxima is distinguished from an uninitialized checkpoint.
- **`ITallyReverseSource` & `TallyXmlReverseSource.cs`:** Added `GetMaxLedgerAlterIdAsync` and `GetMaxVoucherAlterIdAsync` using read-only Tally XML collection queries fetching `ALTERID` for `SVCURRENTCOMPANY`.
- **`AutomaticReverseSyncCoordinator.cs`:**
  - Added `SemaphoreSlim _cycleLock` to serialize bootstrap and incremental cycles.
  - When `!cp.IsInitialized`, queries `GetMaxLedgerAlterIdAsync` and `GetMaxVoucherAlterIdAsync`, persists `IsInitialized = true` atomically, and returns `BOOTSTRAPPED` with `0` records pushed.
  - Subsequent cycles query only `AlterId > LastLedgerAlterId` and `AlterId > LastVoucherAlterId`.

## 2. Build & Test Results

- **`FSS.Connector.Service.csproj` Release Build:** `0 Error(s)`.
- **Full `.NET` Release Test Suite (`FSS.Connector.Tests.dll`):** `81` passed, `0` failed, `10` skipped (pre-existing live Tally tests), `91` total.

## 3. Safety Confirmation

- `AutoSyncEnabled` remains `False`.
- No `ProgramData` configuration, `reverse_sync_checkpoint.json`, installed service binaries, Tally records, or databases were modified.

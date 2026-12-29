# Phase 11.119 — Fix Legacy Checkpoint Compatibility and Fail-Closed Corruption Handling

**Verdict:** `LEGACY_CHECKPOINT_SAFETY_FIX_PASSED`

## 1. Changes Made

- **`src/Synchronization/FSS.Sync.Engine/ReverseSyncCheckpointStore.cs`:**
  - **Legacy compatibility:** In `GetCheckpoint(string companyKey)`, any company entry already present in the checkpoint dictionary is treated as initialized (even when `IsInitialized` is absent and both AlterIDs are `0`), preserving all existing AlterIDs and timestamps and atomically persisting `IsInitialized = true` via `SaveAllUnsafe`.
  - **Fail-closed corruption handling:** Removed the catch-all `try/catch` in `LoadAllUnsafe()`. Missing files return an empty dictionary; malformed JSON (`JsonException`), null deserialization (`InvalidDataException`), and I/O errors propagate without modifying or overwriting the corrupt file.
- **`tests/Unit/AutomaticReverseSyncTests.cs`:**
  - Added `LegacyCheckpoint_WithoutIsInitialized_PreservesNonZeroAndZeroEntries`, `CorruptCheckpointJson_FailsClosedAndPreservesFile`, and `ValidEmptyJsonDictionary_BootstrapsSafely`.

## 2. Build & Test Results

- **`FSS.Connector.Service.csproj` Release Build:** `0 Warning(s)`, `0 Error(s)`.
- **Full `.NET` Release Test Suite (`FSS.Connector.Tests.dll`):** `84` passed, `0` failed, `10` skipped (pre-existing live Tally tests), `94` total.

## 3. Safety Confirmation

- `AutoSyncEnabled` remains `False`.
- `C:\ProgramData\FSS\TallyConnector\connector_config.json`, `reverse_sync_checkpoint.json`, the installed `FSSTallyConnectorService`, Tally records, and databases were not modified.

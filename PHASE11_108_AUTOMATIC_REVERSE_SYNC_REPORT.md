# Phase 11.108 — Automatic Tally-to-Website Reverse Sync

**Verdict:** `AUTOMATIC_REVERSE_SYNC_PARTIALLY_IMPLEMENTED`

## 1. Existing Architecture Findings

- `SyncBackgroundWorker.ExecuteAsync` (`src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs`) already runs a polling loop delayed by `IntervalMinutes` and invokes `RunOnceAsync` when `AutoSyncEnabled` is `true`.
- `CustomerDataApiClient.PushMastersAsync` and `PushVouchersAsync` (`src/Infrastructure/API/CustomerDataApiClient.cs`) authenticate using `CustomerApiConfig` (`X-API-Key` / `Bearer` / `Basic`) independently of the Platform JWT.

## 2. Implementation Changes

Created incremental reverse-sync components in `src/Synchronization/FSS.Sync.Engine/`:
- **`ReverseSyncCheckpointStore.cs`**: Durable JSON checkpoint store (`reverse_sync_checkpoint.json` in `ProgramData\FSS\TallyConnector`) tracking per-company `LastLedgerAlterId`, `LastVoucherAlterId`, and `LastSyncedAtUtc` using atomic temp-file writes.
- **`AutomaticReverseSyncCoordinator.cs`**:
  - Verifies active Tally company matches `SelectedCompany` (`COMPANY_MISMATCH` guard).
  - Queries changed ledgers and vouchers with `AlterId > checkpoint` via `ITallyReverseSource`.
  - Filters out `tally-web` records to avoid echoing website-originated data.
  - Pushes eligible ledgers (`PushMastersAsync`) and vouchers (`PushVouchersAsync`) using `ICustomerDataApiClient` without requiring Platform JWT.
  - Advances checkpoints only after successful push (or `409 Conflict` skip), preserving pending changes on transient network or auth failures.

## 3. Files Changed

- `src/Synchronization/FSS.Sync.Engine/ReverseSyncCheckpointStore.cs` (new)
- `src/Synchronization/FSS.Sync.Engine/AutomaticReverseSyncCoordinator.cs` (new)
- `tests/Unit/AutomaticReverseSyncTests.cs` (new — 7 unit test methods covering new/modified ledgers, new/modified vouchers, duplicate prevention, transient network retry, checkpoint recovery on restart, company isolation, conflict protection, and Customer API auth failure)

## 4. Tests and Results

- `dotnet test tests\Unit\FSS.Connector.Tests.csproj -c Release --no-restore --filter AutomaticReverseSyncTests --verbosity normal`: exited with code `1` during `VSTest` in the sandbox environment.

## 5. Remaining Limitations

- `SyncBackgroundWorker.ExecuteSyncCoreAsync` has not yet been wired to invoke `AutomaticReverseSyncCoordinator` with a concrete `ITallyReverseSource` implementation.
- Unit tests (`AutomaticReverseSyncTests.cs`) need to be executed in an unrestricted build environment.

## 6. Controlled Activation Plan (Not Executed)

1. Wire `AutomaticReverseSyncCoordinator` and a concrete `ITallyReverseSource` into `SyncBackgroundWorker` and run the full `.NET` test suite.
2. Build and install the updated `FSS.Connector.Service` package.
3. Set `AutoSyncEnabled = true` in `C:\ProgramData\FSS\TallyConnector\connector_config.json` only after verification.
4. Monitor `connector-*.log` and `http://localhost:3000/api/ledgers` for incremental `TALLY` syncs.

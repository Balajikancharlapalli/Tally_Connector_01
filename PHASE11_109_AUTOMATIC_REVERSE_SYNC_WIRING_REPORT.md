# Phase 11.109 — Wire Automatic Reverse Sync into Windows Service

**Verdict:** `AUTOMATIC_REVERSE_SYNC_WIRING_PASSED`

## 1. Root Cause of Phase 11.108 Test Failure

- **Sandbox MSBuild/Roslyn restriction:** Running `dotnet test` inside the Windows sandbox blocked `VBCSCompiler.exe` named-pipe compilation.
- **Compilation issues fixed:**
  - Added `IReverseCustomerApiClient` and `CustomerDataApiReverseAdapter` in `AutomaticReverseSyncCoordinator.cs` (replacing the non-existent `ICustomerDataApiClient` reference).
  - Updated `AutomaticReverseSyncTests.cs` to use `IReverseCustomerApiClient` and the positional `CustomerApiConfig("http://127.0.0.1:4200", CustomerApiAuthType.Bearer, "test-key")` constructor.

## 2. Concrete `ITallyReverseSource` Implementation

- Created `src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs`:
  - `GetActiveCompanyAsync`: queries active company `NAME` and `GUID` from TallyPrime XML (`http://127.0.0.1:9000`).
  - `GetChangedLedgersAsync`: queries `Ledger` collection filtered by `$AlterId > afterAlterId` for `SVCURRENTCOMPANY`.
  - `GetChangedVouchersAsync`: queries `Voucher` collection filtered by `$AlterId > afterAlterId` for `SVCURRENTCOMPANY`.

## 3. Worker Integration

- Updated `src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs`:
  - Added optional `AutomaticReverseSyncCoordinator? reverseSyncCoordinator = null` parameter to `SyncBackgroundWorker`.
  - In `RunOnceAsync`, when `AutoSyncEnabled` is `true` and `CustomerApiBaseUrl` is configured, invokes `RunIncrementalCycleAsync` using `CustomerApiConfig` (independent of Platform JWT) while preserving `AutoSyncEnabled=false` guard and existing forward sync.

## 4. Files Changed

- `src/Synchronization/FSS.Sync.Engine/AutomaticReverseSyncCoordinator.cs`
- `src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs` (new)
- `src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs`
- `tests/Unit/AutomaticReverseSyncTests.cs`

## 5. Test Results

- **Targeted `AutomaticReverseSyncTests`:** `7` passed, `0` failed, `0` skipped.
- **Full `.NET` Release Suite (`FSS.Connector.Tests.dll`):** `78` passed, `0` failed, `10` skipped (pre-existing live Tally tests), `88` total.

## 6. Installed Service & Configuration Safety

- `AutoSyncEnabled` remains `False` in `C:\ProgramData\FSS\TallyConnector\connector_config.json`.
- The installed `FSSTallyConnectorService` was not restarted, replaced, or invoked with `SYNC_NOW` or `DRY_RUN`.

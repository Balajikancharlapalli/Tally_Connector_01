# Phase 11.110 — Automatic Reverse Sync Runtime Integration Audit

**Verdict:** `AUTOMATIC_REVERSE_SYNC_RUNTIME_PARTIAL`

## 1. Dependency Injection Audit (`src/Services/FSS.Connector.Service/Program.cs`)

Inspected `Program.cs` (lines 1–15):
- Only `builder.Services.AddHostedService<SyncBackgroundWorker>();` is registered.
- **Missing DI registrations:**
  - `ITallyReverseSource` -> `TallyXmlReverseSource` is **not** registered.
  - `IReverseCustomerApiClient` -> `CustomerDataApiReverseAdapter` is **not** registered.
  - `ReverseSyncCheckpointStore` is **not** registered.
  - `AutomaticReverseSyncCoordinator` is **not** registered.
- **Silent null-fallback defect:** `SyncBackgroundWorker` (`SyncBackgroundWorker.cs`, lines 21–24) declares `AutomaticReverseSyncCoordinator? reverseSyncCoordinator = null` as an optional parameter. Because no coordinator is registered in `Program.cs`, the DI container passes `null` at runtime, silently leaving automatic reverse sync inactive even if `AutoSyncEnabled` is set to `true`.

## 2. Runtime Execution Path

- `Service startup (Program.cs:12) → SyncBackgroundWorker.ExecuteAsync (SyncBackgroundWorker.cs:135) → RunOnceAsync (SyncBackgroundWorker.cs:31)`:
  - `AutoSyncEnabled == false` guard is intact (`SyncBackgroundWorker.cs:34`).
  - `if (_reverseSyncCoordinator is not null && !string.IsNullOrWhiteSpace(cfg.CustomerApiBaseUrl))` (`SyncBackgroundWorker.cs:40`) is skipped at runtime because `_reverseSyncCoordinator` is `null`.
  - Forward sync (`ExecuteSyncCoreAsync`) remains intact.

## 3. Tally XML Queries (`src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs`)

- `GetActiveCompanyAsync` (lines 18–31): queries `Company` collection (`NAME, GUID`).
- `GetChangedLedgersAsync` (lines 33–65): queries `Ledger` collection scoped to `SVCURRENTCOMPANY` with `$AlterId > afterAlterId`.
- `GetChangedVouchersAsync` (lines 67–98): queries `Voucher` collection scoped to `SVCURRENTCOMPANY` with `$AlterId > afterAlterId`.
  - **Note:** `GetChangedVouchersAsync` currently passes `0m` for `totalAmount` and `Array.Empty<object>()` for `entries` (`TallyXmlReverseSource.cs:94`), which would need full ledger-entry extraction for voucher payloads.

## 4. Checkpoint Safety (`ReverseSyncCheckpointStore.cs` & `AutomaticReverseSyncCoordinator.cs`)

- Checkpoints are keyed per company (`activeGuid` / `activeName`) and persisted atomically via `.tmp` + `File.Move(..., overwrite: true)`.
- Checkpoints advance only after `PushMastersAsync` / `PushVouchersAsync` succeeds or throws `HttpStatusCode.Conflict` (`409`).
- Network failures and `401`/`403` auth failures return early without advancing checkpoints.

## 5. Safety Confirmation

- Read-only audit only. No files, `ProgramData` configuration, installed service binaries, Tally records, or databases were modified.

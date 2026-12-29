# Phase 11.120 — Read-Only Reverse Sync Checkpoint Reliability Audit

**Verdict:** `CHECKPOINT_RELIABILITY_AUDIT_PASSED`

## 1. Legacy Checkpoint Verification (`ReverseSyncCheckpointStore.cs`)

- `GetCheckpoint(string companyKey)` (`lines 24–40`):
  - Existing company entries (even with `LastLedgerAlterId = 0`, `LastVoucherAlterId = 0`, `LastSyncedAtUtc = null`) are treated as initialized, preserving all fields and atomically migrating `IsInitialized = true`.
  - Missing checkpoint files or valid `{}` return `IsInitialized = false` for first-run bootstrap.
  - `LoadAllUnsafe()` (`lines 64–72`) fails closed on malformed JSON (`JsonException`), null deserialization (`InvalidDataException`), or I/O errors without overwriting the corrupt file.

## 2. Atomic Persistence & Concurrency (`ReverseSyncCheckpointStore.cs` & `AutomaticReverseSyncCoordinator.cs`)

- `ReverseSyncCheckpointStore` serializes all reads and writes with `lock (_gate)` and writes atomically via `_filePath + ".tmp"` + `File.Move(tmp, _filePath, overwrite: true)`.
- `AutomaticReverseSyncCoordinator` serializes all cycles with `SemaphoreSlim _cycleLock` (`lines 51, 61`).
- **Architectural note:** In `Program.cs`, both `ReverseSyncCheckpointStore` and `AutomaticReverseSyncCoordinator` are registered as `Singleton` in the single `FSSTallyConnectorService` process, so `_gate` and `_cycleLock` prevent concurrent races. (Separate independent instances or processes would not share `_gate`/`_cycleLock`.)

## 3. Partial Failure, Recovery & Bootstrap Boundaries

- Ledger and voucher checkpoints advance independently: if `PushMastersAsync` succeeds (`LastLedgerAlterId` saved) and `PushVouchersAsync` fails, `LastLedgerAlterId` is preserved and only vouchers retry on the next cycle.
- Failed API calls (`401`/`403` or `HttpRequestException`) return early without advancing checkpoints.
- `GetMaxLedgerAlterIdAsync` and `GetMaxVoucherAlterIdAsync` both complete before `IsInitialized = true` is persisted.

## 4. Safety Confirmation

- Strictly read-only audit. No source files, tests, `ProgramData` configuration, `reverse_sync_checkpoint.json`, installed service binaries, Tally records, or databases were modified.

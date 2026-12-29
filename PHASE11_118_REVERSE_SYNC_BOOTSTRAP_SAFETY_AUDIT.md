# Phase 11.118 — Read-Only Reverse Sync Bootstrap Safety Audit

**Verdict:** `BOOTSTRAP_SAFETY_AUDIT_GAPS_FOUND`

## 1. Checkpoint Backward Compatibility (`ReverseSyncCheckpointStore.cs`)

- **Finding (Gap):** `CompanyReverseCheckpoint.IsInitialized` defaults to `false` when deserializing legacy JSON that lacks the `IsInitialized` property. If an existing checkpoint has `LastLedgerAlterId > 0`, `LastVoucherAlterId > 0`, or `LastSyncedAtUtc != null` without `IsInitialized`, `AutomaticReverseSyncCoordinator` (`!cp.IsInitialized`) would treat it as uninitialized and overwrite existing progress with current Tally maxima.
- **Recommended Fix:** Treat `cp.IsInitialized || cp.LastLedgerAlterId > 0 || cp.LastVoucherAlterId > 0 || cp.LastSyncedAtUtc.HasValue` as already initialized.
- **Corrupt JSON:** `LoadAllUnsafe()` currently catches all `JsonException` / IO errors and returns an empty dictionary, which would silently trigger re-bootstrap on a corrupt file.

## 2. Bootstrap & Concurrency (`AutomaticReverseSyncCoordinator.cs`)

- `_cycleLock` (`SemaphoreSlim(1, 1)`) serializes bootstrap and incremental cycles within the Singleton `AutomaticReverseSyncCoordinator` instance, and `ReverseSyncCheckpointStore` uses `.tmp` + `File.Move(..., overwrite: true)` for atomic writes.
- **Limitation:** `_cycleLock` is per-instance (sufficient for the Singleton in `Program.cs`, but not across multiple coordinator instances or processes).
- Failed `GetMaxLedgerAlterIdAsync`, `GetMaxVoucherAlterIdAsync`, or `SaveCheckpoint` calls throw before `IsInitialized = true` is persisted.

## 3. Tally XML Queries (`TallyXmlReverseSource.cs`)

- `GetMaxLedgerAlterIdAsync` (`lines 33–50`) and `GetMaxVoucherAlterIdAsync` (`lines 52–69`) are read-only, scoped to `SVCURRENTCOMPANY`, return `0` for empty collections, and propagate HTTP/XML errors via `PostXmlAsync`.

## 4. Missing Test Cases Identified

- Legacy checkpoint with non-zero `LastLedgerAlterId`/`LastVoucherAlterId` and no `IsInitialized` field.
- Corrupt checkpoint JSON handling.
- Concurrent coordinator instances.

## 5. Safety Confirmation

- Strictly read-only audit. No source files, tests, `ProgramData` configuration, `reverse_sync_checkpoint.json`, installed service binaries, Tally records, or databases were modified.

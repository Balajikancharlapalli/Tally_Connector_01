# Phase 11.116 — Reverse Sync First-Run Bootstrap and Safe Activation Audit

**Verdict:** `FIRST_RUN_BOOTSTRAP_REQUIRES_FIX`

## 1. Checkpoint Initialization Behavior

- `ReverseSyncCheckpointStore.GetCheckpoint(companyKey)` returns `new CompanyReverseCheckpoint { CompanyGuid = companyKey }` with `LastLedgerAlterId = 0` and `LastVoucherAlterId = 0` when `reverse_sync_checkpoint.json` does not exist.
- `AutomaticReverseSyncCoordinator.RunIncrementalCycleAsync` queries `GetChangedLedgersAsync(activeName, 0)` and `GetChangedVouchersAsync(activeName, 0)`, selecting **all historical records** with `AlterId > 0`.

## 2. Existing Tally Data Impact (`Balaji Softwaren Limited`, Read-Only)

- **Ledgers:** `35` ledgers, max `ALTERID = 248`. All `35` would be selected on an unbootstrapped first run.
- **Vouchers:** `24` vouchers, max `ALTERID = 24`. All `24` would be selected on an unbootstrapped first run.
- **Website-owned records:** Protected on the PHP Customer Data API side (`HTTP 409` for `tally-web` voucher conflict), but pushing all historical Tally-originated records is unnecessary and undesirable on initial activation.

## 3. Safe Bootstrap Recommendation

Before enabling `AutoSyncEnabled = true`:
- Add a first-run baseline initialization step when no checkpoint exists for `companyKey`: query current max `AlterId` for ledgers (`248`) and vouchers (`24`), persist `reverse_sync_checkpoint.json` atomically without pushing historical records, and only push records with `AlterId > baseline` on subsequent polling cycles.

## 4. Controlled Test Plan (Future Phase)

1. Initialize/verify baseline checkpoint (`LastLedgerAlterId = 248`, `LastVoucherAlterId = 24`).
2. Enable `AutoSyncEnabled = true` in `connector_config.json`.
3. Create 1 new test ledger in TallyPrime; wait 1 polling interval; verify 1 corresponding record in `http://localhost:3000/api/ledgers` (`source_system = TALLY`).
4. Wait 1 more polling interval; verify no duplicate.
5. Modify the test ledger; verify update.
6. Set `AutoSyncEnabled = false` and verify.

## 5. Safety Confirmation

- Strictly read-only audit. No checkpoint files were created, `AutoSyncEnabled` remains `False`, and no Tally, `ProgramData`, service, or database changes were made.

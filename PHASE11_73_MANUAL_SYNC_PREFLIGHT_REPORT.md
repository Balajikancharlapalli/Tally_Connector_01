# Phase 11.73 — Installed Service Manual `SYNC_NOW` Preflight Report

## Verdict: `READY_FOR_ONE_CONTROLLED_MANUAL_SYNC`

---

## 1. Stage 1 — Service & Configuration
- **`FSSTallyConnectorService`**: `Running` (`Auto`, `LocalSystem`).
- **`C:\ProgramData\FSS\TallyConnector\connector_config.json`**:
  - `SelectedCompany`: `Balaji Softwaren Limited`
  - `CustomerApiBaseUrl`: `http://127.0.0.1:4200`
  - `AutoSyncEnabled`: `False`

---

## 2. Stage 2 & 3 — Pending Queue & Reverse-Sync State
- **`export_queue` (`u588459601_tally`)**:
  - `#1` (`MASTER`, `PENDING`, `ledger-5`, `company_id=1`): `FSS_BIDI_LEDGER_20261217_P2` already exists in TallyPrime.
  - `#2` (`VOUCHER`, `PENDING`, `voucher-3`, `company_id=1`): `FSS_BIDI_VCH_20261217_P1` (Tally `#23`) already exists in TallyPrime.
- **Tally-Originated Records in Hostinger**:
  - `ledgers.id=6` (`FSS_TALLY_TO_WEB_20261217_P1`, `source_system='TALLY'`).
  - `vouchers.id=4` (`24`, `c3dd2df8-0d65-4446-891b-f7cb248f13a9-00000018`, `source_system='TALLY'`).

---

## 3. Stage 4 & 5 — `SyncOrchestrator` Execution Path & Risk Assessment
- `SYNC_NOW` invokes `SyncBackgroundWorker.RunManualOnceAsync` -> `SyncOrchestrator` (protected by `SemaphoreSlim` company lock; `AutoSyncEnabled` remains `False`).
- **Scope**: Processes both Tally → Hostinger (`PushMastersAsync`, `PushVouchersAsync`) and Hostinger → Tally (`PullMastersJsonAsync`, `PullVouchersJsonAsync`, `AcknowledgeAsync`).
- **Protections**:
  - Website-owned `vouchers.id=3` (`source_system='tally-web'`) is protected by `409 VOUCHER_SOURCE_CONFLICT` in `index.php`.
  - Tally-owned `vouchers.id=4` is idempotent on `(company_id, tally_guid)`.
  - `#1` and `#2` already exist in TallyPrime (duplicate-skip expected before acknowledgement).

---

## 4. Safety Confirmation
- Strictly read-only; no `SYNC_NOW` or `DRY_RUN` invoked; no queue acknowledgements; `AutoSyncEnabled=False`. Awaiting explicit user authorization before running `SYNC_NOW`.

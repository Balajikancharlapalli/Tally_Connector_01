# Phase 11.74 — One Controlled Installed-Service `SYNC_NOW` Execution Report

## Final Verdict: `INSTALLED_MANUAL_SYNC_FAILED` (`SYNC_NOW_RESPONSE=SYNC_FAILED`, `549 ms`)

---

## 1. Stage 1 & 2 — Preflight & Baseline
- **`FSSTallyConnectorService`**: `Running` (`SelectedCompany="Balaji Softwaren Limited"`, `AutoSyncEnabled=False`).
- **Hostinger `u588459601_tally` Baseline**: `ledgers=6`, `vouchers=4`, `export_queue` `#1` (`PENDING`, `ledger-5`), `#2` (`PENDING`, `voucher-3`).

---

## 2. Stage 3 — `SYNC_NOW` Execution (`\\.\pipe\FSSTallyConnectorService_IPC`)
- Sent `SYNC_NOW` once.
- **Response**: **`SYNC_FAILED`** (`549 ms`).
- No retry was attempted.

---

## 3. Stage 4 — Post-Execution Verification
- **Hostinger `u588459601_tally`**: Unchanged (`ledgers=6`, `vouchers=4`, `vouchers.id=3` remains `source_system="tally-web"`, `total_amount="100.0000"`).
- **`export_queue`**: `#1` (`ledger-5`) and `#2` (`voucher-3`) remain `PENDING`.
- **Service Safety**: `FSSTallyConnectorService` remains `Running`; `AutoSyncEnabled=False`.

# Phase 11.80 — One Controlled Installed-Service `SYNC_NOW` After Configuration Fix Report

## Final Verdict: `INSTALLED_MANUAL_SYNC_FAILED`

---

## 1. Stage 1 & 2 — Preflight & Baseline
- **`FSSTallyConnectorService`**: `Running` (`SelectedProduct=1`, `SelectedCompany="Balaji Softwaren Limited"`, `AutoSyncEnabled=False`).
- **Hostinger `u588459601_tally` Baseline**: `ledgers=6`, `vouchers=4`, `export_queue` `#1` (`PENDING`, `ledger-5`), `#2` (`PENDING`, `voucher-3`).

---

## 2. Stage 3 — `SYNC_NOW` Execution (`\\.\pipe\FSSTallyConnectorService_IPC`)
- Sent `SYNC_NOW` once.
- **Duration**: `25,937 ms` (`11:43:42.775` → `11:44:08.667 +05:30`).
- **Service Log (`connector-20261219.log`)**:
  `2026-12-19 11:44:08.667 +05:30 [INF] Sync sync-96d98583b21e40d8bdc678f37341f70f finished with status "Failed".`
- No retry was attempted.

---

## 3. Stage 4 — Post-Execution Verification
- **Hostinger `u588459601_tally`**: Unchanged (`ledgers=6`, `vouchers=4`, `v3` `source_system="tally-web"` `100.0000`, `v4` `source_system="TALLY"` `137.0000`).
- **`export_queue`**: `#1` (`ledger-5`) and `#2` (`voucher-3`) remain `PENDING`.
- **Service Safety**: `FSSTallyConnectorService` remains `Running`; `AutoSyncEnabled=False`.

# Phase 11.75 — Installed-Service `SYNC_FAILED` Read-Only Root-Cause Diagnosis Report

## Root-Cause Classification: `CONFIGURATION_OR_DPAPI_FAILURE` (Confidence: High)

---

## 1. Exact Failure Point & Log Evidence
From `C:\ProgramData\FSS\TallyConnector\logs\connector-20261219.log`:
```
2026-12-19 11:03:29.624 +05:30 [INF] IPC[46bb9bb8] client connected.
2026-12-19 11:03:29.634 +05:30 [INF] IPC[46bb9bb8] command=SYNC_NOW
2026-12-19 11:03:30.095 +05:30 [INF] Sync skipped: company or Tally product not configured.
2026-12-19 11:03:30.095 +05:30 [INF] IPC[46bb9bb8] response written and flushed.
```
- `SyncBackgroundWorker.RunManualOnceAsync` (`src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs:38-48`) returned `(true, false, "SYNC_FAILED")` because `SelectedProduct` in `C:\ProgramData\FSS\TallyConnector\connector_config.json` is `0` (not configured), even though `SelectedCompany` is `"Balaji Softwaren Limited"`.
- No Tally or Hostinger sync stage was reached, and no partial changes occurred.

---

## 2. Proposed Minimal Correction
Set `SelectedProduct` in `C:\ProgramData\FSS\TallyConnector\connector_config.json` to `TallyPrime` (or connect/select TallyPrime in the Desktop UI) before re-running `SYNC_NOW`.

---

## 3. Safety Confirmation
- Strictly read-only; no `SYNC_NOW` or `DRY_RUN` invoked; no configuration modified; `AutoSyncEnabled=False`; `FSSTallyConnectorService` remains `Running`.

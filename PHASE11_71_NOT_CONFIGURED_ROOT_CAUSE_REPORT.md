# Phase 11.71 — Installed Service `NOT_CONFIGURED` Root Cause Diagnosis Report

## Verdict: `CONFIGURATION_ROOT_CAUSE_IDENTIFIED`

---

## 1. Exact Code Condition (`src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs`, lines 130–134)
```csharp
var cfg = _configStore.Load();
if (string.IsNullOrWhiteSpace(cfg.SelectedCompany))
{
    return "DRY_RUN|NOT_CONFIGURED|WRITES=0";
}
```
- `RunDryRunAsync` returns `DRY_RUN|NOT_CONFIGURED|WRITES=0` specifically when `cfg.SelectedCompany` is null, empty, or whitespace.

---

## 2. Configuration Comparison (Redacted)
- **`C:\ProgramData\FSS\TallyConnector\connector_config.json`**:
  - `SelectedCompany`: `''` (empty)
  - `CustomerApiBaseUrl`: `'http://127.0.0.1:4200'`
  - `CustomerApiAuthType`: `2` (`ApiKeyHeader`)
  - `AutoSyncEnabled`: `False`
- **`test_connector_config.json`**:
  - `SelectedCompany`: `''` (empty)
  - `CustomerApiBaseUrl`: `'http://127.0.0.1:4200'`
  - `CustomerApiAuthType`: `2` (`ApiKeyHeader`)
  - `AutoSyncEnabled`: `False`

---

## 3. Recommended Minimal Correction
Select `Balaji Softwaren Limited` in the Desktop UI (so `SelectedCompany` is saved to `C:\ProgramData\FSS\TallyConnector\connector_config.json`) before re-running `DRY_RUN`.

---

## 4. Safety Confirmation
- Strictly read-only; no `SYNC_NOW` or `DRY_RUN` invoked; no configuration modified; `AutoSyncEnabled=False`.

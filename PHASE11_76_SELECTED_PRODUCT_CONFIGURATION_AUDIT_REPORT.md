# Phase 11.76 — `SelectedProduct` Enum and Configuration Persistence Audit Report

## 1. Stage 1 — `SelectedProduct` Enum (`src/Core/FSS.Connector.Core/Models/TallyEnums.cs`, lines 3–8)
```csharp
public enum TallyVersion
{
    Unknown = 0,
    TallyPrime = 1,
    TallyERP9 = 2
}
```
- `0` = `Unknown` (unconfigured)
- `1` = `TallyPrime`
- `2` = `TallyERP9`
- Serialized as numeric integer in `connector_config.json` (`SelectedProduct: 0` currently).

---

## 2. Stage 2 & 3 — Desktop Persistence & Service Loading
- Both Desktop and `FSSTallyConnectorService` (`LocalSystem`) share `C:\ProgramData\FSS\TallyConnector\connector_config.json` via `ConnectorConfigStore`.
- `SyncBackgroundWorker.RunManualOnceAsync` calls `_configStore.Load()` directly from disk on each invocation (no stale in-memory cache), so updating `SelectedProduct` in `connector_config.json` takes effect immediately without restarting the service.

---

## 3. Stage 4 — Recommended Safe Correction
- **Preferred Method**: Back up `C:\ProgramData\FSS\TallyConnector\connector_config.json`, then update **only** `SelectedProduct` from `0` to `1` (`TallyVersion.TallyPrime`), preserving all other fields (`SelectedCompany`, `AutoSyncEnabled=false`, credentials, URLs, ACLs).
- **Safety Confirmation**: Strictly read-only; no configuration was modified, no IPC commands were invoked, and `AutoSyncEnabled=False`.

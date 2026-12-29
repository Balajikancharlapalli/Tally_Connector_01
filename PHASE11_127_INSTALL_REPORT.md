# Phase 11.127 — Install BOOTSTRAP_ONLY Service Update

**Verdict:** `SERVICE_UPDATE_INSTALLED`

## 1. Backup & Installation

- **Backup:** `C:\Users\Balu\.gemini\antigravity\scratch\service_backup_phase11_127` (`246` files)
- **Package (`installer\output\service_only_update_phase11_126`):** `FSS.Connector.Service.dll` SHA-256 `646E4E7D0F9B04E3B186D0B3D449876AA20D40C21D313B1259F11FC092A32955`
- **Robocopy:** Exit code `1`
- **Installed `FSS.Connector.Service.dll` SHA-256:** `646E4E7D0F9B04E3B186D0B3D449876AA20D40C21D313B1259F11FC092A32955`

## 2. Service & Configuration Verification

- **`FSSTallyConnectorService`:** `Running`, `Auto`, `LocalSystem`
- **`C:\ProgramData\FSS\TallyConnector\connector_config.json` SHA-256:** `0482EA971E859E00CEA84BF27A51EC17B8F8C400B7B18CB89EF1069397EDFA95` (byte-for-byte unchanged)
- **`AutoSyncEnabled`:** `False`
- **Safety:** No `BOOTSTRAP_ONLY`, `DRY_RUN`, `SYNC_NOW`, or other sync commands were executed, and no Tally or database records were modified.

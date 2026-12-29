# Phase 11.94 — Controlled Desktop Login and Shared Session Persistence Verification Report

## Verdict: `DESKTOP_SESSION_PERSISTENCE_VERIFIED`

---

## 1. Stage 1 — Pre-Login Baseline (`C:\ProgramData\FSS\TallyConnector\connector_config.json`)
- **Timestamp**: `12/19/2026 11:27:14`
- **SHA-256**: `A2F5FCF95F98C504A560A9E86296EB1D0372E0018EC89B339693D3976592B043`
- **`HasEncryptedAccessToken`**: `False`

---

## 2. Stage 2 & 3 — Post-Login Persistence Verification
- **Timestamp**: `12/19/2026 13:35:02` (updated immediately upon Desktop sign-in)
- **SHA-256**: `0482EA971E859E00CEA84BF27A51EC17B8F8C400B7B18CB89EF1069397EDFA95`
- **`HasEncryptedAccessToken`**: **`True`**
- **Preserved Settings**:
  - `SelectedProduct`: `1`
  - `SelectedCompany`: `Balaji Softwaren Limited`
  - `AutoSyncEnabled`: `False`
  - `CustomerApiBaseUrl`: `http://127.0.0.1:4200`

---

## 3. Stage 4 — Service & Safety Verification
- **`FSSTallyConnectorService`**: `State=Running`, `StartMode=Auto` (no restart).
- **`FSS.Connector.Service.exe` SHA-256**: `4C4F20445AC799E5958365D84D3851517B508C563CD7E7950A846A88F0B34D8E` (unchanged).
- No `SYNC_NOW` or `DRY_RUN` invoked; `AutoSyncEnabled=False`; no plaintext or encrypted tokens exposed.

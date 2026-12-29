# Phase 11.85 — Desktop and Windows Service Authentication Storage Trace Report

## Verdict: `SHARED_AUTH_STORE_CONFIRMED`

---

## 1. Stage 1 & 2 — Desktop & Service Authentication Storage
- **DPAPI Scope (`src/Infrastructure/Security/DpapiSecretProtector.cs`, lines 13 & 20)**:
  - Both Desktop and `FSSTallyConnectorService` use `ProtectedData.Protect` / `Unprotect` with **`DataProtectionScope.LocalMachine`**, allowing `LocalSystem` to decrypt secrets protected by the interactive Desktop user.
- **Configuration Store (`C:\ProgramData\FSS\TallyConnector\connector_config.json`)**:
  - Shared between Desktop and Service via `ConnectorConfigStore`.
  - Desktop Platform login (`CloudApiClient`) authenticates against `https://fssconnector.friendssoftwaresolutions.in` and holds the Platform JWT in-memory in the Desktop process without writing back to `connector_config.json` (explaining why `connector_config.json` timestamp remained `11:27:14 AM` after the 12:02 PM login).

---

## 2. Stage 3 — Comparison Table
| Item | Desktop | Windows Service |
| :--- | :--- | :--- |
| Token source | Interactive Login (`CloudApiClient`) + `connector_config.json` | `connector_config.json` (`ConnectorConfigStore`) |
| Persistence location | `C:\ProgramData\FSS\TallyConnector\connector_config.json` | `C:\ProgramData\FSS\TallyConnector\connector_config.json` |
| DPAPI scope | `DataProtectionScope.LocalMachine` | `DataProtectionScope.LocalMachine` |
| Refresh capability | Interactive UI login | Reads persisted config on each `RunManualOnceAsync` |
| Service-context access | N/A | `LocalSystem` can decrypt `LocalMachine` DPAPI |

---

## 3. Stage 4 — Recommended Smallest Safe Correction
1. Persist the Platform/Cloud JWT (protected via `DpapiSecretProtector` with `DataProtectionScope.LocalMachine`) into `C:\ProgramData\FSS\TallyConnector\` on Desktop login so `FSSTallyConnectorService` can read it, **or**
2. Ensure `SyncOrchestrator` uses `CustomerDataApiClient` (`X-API-Key`) directly when `CustomerApiConfig` is configured without requiring a separate Platform JWT for Customer Data API sync.

---

## 4. Safety Confirmation
- Strictly read-only; no source code, configuration, or database changes; no `SYNC_NOW` or `DRY_RUN` invoked; `AutoSyncEnabled=False`.

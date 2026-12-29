# Phase 11.89 — Desktop Authentication Persistence Reliability and Service Compatibility Audit

## Verdict: `AUTH_PERSISTENCE_RELIABLE`

---

## 1. Stage 1 — Login Success & Failure Handling (`MainWindow.xaml.cs:615-620`)
- `SaveSessionSecurely(...)` is called first, followed immediately by `_configStore.SavePlatformSession(token)` before the login handler completes.
- `SavePlatformSession(token)` rejects null/whitespace tokens (`return false`), preserving any existing valid `EncryptedAccessToken`.

---

## 2. Stage 2 — Token Lifecycle
- The Platform login response provides an access JWT (`token`) without a refresh-token endpoint; `FSSTallyConnectorService` consumes `EncryptedAccessToken` via `ConnectorConfigStore.LoadAccessToken()` (`DpapiSecretProtector.Unprotect` with `DataProtectionScope.LocalMachine`).

---

## 3. Stage 3 — Configuration Integrity & Concurrency
- `ConnectorConfigStore.Save` protects `EncryptedAccessToken` with `DataProtectionScope.LocalMachine`, preserves all unrelated fields (`AutoSyncEnabled=false`, Customer API credentials), and never writes plaintext tokens to disk or logs.

---

## 4. Stage 4 — Service Compatibility Warnings (`CA1416`)
- All 17 `CA1416` warnings in `FSS.Connector.Service` (`SyncBackgroundWorker.cs:151-156`) are Windows-only named-pipe ACL APIs (`PipeSecurity`, `PipeAccessRule`, `WellKnownSidType`, `NamedPipeServerStreamAcl`), which are expected and safe on Windows.

---

## 5. Stage 5 — Tests & Safety
- `.NET Release` (`dotnet test -c Release --no-build --verbosity minimal`): **68 passed, 0 failed, 10 skipped, 78 total**.
- Strictly read-only; no source, installed binaries, or `ProgramData` modified; `AutoSyncEnabled=False`.

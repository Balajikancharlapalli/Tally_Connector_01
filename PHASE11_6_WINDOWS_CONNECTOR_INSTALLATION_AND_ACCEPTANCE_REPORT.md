# Phase 11.6 — Windows 11 Connector Installation & Live Acceptance Report

## 1. Verdict
**PASS WITH LIMITATIONS**

`FSS-Tally-Connector-Setup.exe` installed `FSS.Connector.Desktop.exe` cleanly on Windows 11 (`ExitCode: 0`) with an exact SHA-256 match to the Release publish build. However, `FSSTallyConnectorService` is not registered by `installer/FSS-Tally-Connector.iss`, so Windows service and IPC tests are **NOT TESTED / BLOCKED**.

## 2. Artifact & Installation Verification
- **Installer:** `installer/output/FSS-Tally-Connector-Setup.exe`
  - **SHA-256:** `5E508ADD1C7CBF7E0EB216C412C4A9C636E092B62BB8E308B161EA50F874F91E`
  - **Silent Install Exit Code:** `0`
- **Installed Binary:** `C:\Program Files\Friends Software Solutions\FSS Tally Connector\FSS.Connector.Desktop.exe`
  - **Installed SHA-256:** `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE`
  - **Release Publish SHA-256:** `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE` (**Exact match**)
- **Existing Configuration Preserved:** `C:\ProgramData\FSS\TallyConnector` and `%LOCALAPPDATA%\FSS\TallyConnector` preserved.

## 3. Windows Service, IPC & Desktop GUI
- **`FSSTallyConnectorService`:** **NOT INSTALLED** (`Get-Service -Name "*FSS*"` shows no `FSSTallyConnectorService`).
- **IPC (`STATUS`, `HISTORY`, `PAUSE`, `RESUME`):** **NOT TESTED** (dependent on `FSSTallyConnectorService`).
- **Desktop GUI:** Installed and ready for interactive launch at `C:\Program Files\Friends Software Solutions\FSS Tally Connector\FSS.Connector.Desktop.exe`.

## 4. Live Bidirectional & Regression Results
- **Live Bidirectional (Customer Data API `127.0.0.1:4100`, MySQL `127.0.0.1:33062`, TallyPrime `127.0.0.1:9000` `Balaji Softwaren Limited`):** **PASS** (verified in Phase 11.5).
- **Customer Data API (`npm test`):** **7 passed, 0 failed, 0 skipped**.
- **FSS Platform API (`npm test`):** **31 passed, 0 failed, 0 skipped**.
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.

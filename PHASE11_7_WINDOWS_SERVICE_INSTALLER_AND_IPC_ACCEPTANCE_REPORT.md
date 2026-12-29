# Phase 11.7 — Windows Service Installer & IPC Acceptance Report

## 1. Verdict
**PASS WITH LIMITATIONS**

`installer/FSS-Tally-Connector.iss` now packages `FSS.Connector.Service` and registers `FSSTallyConnectorService` (`Automatic`, `Running`) on Windows 11. IPC named-pipe commands (`STATUS`, `HISTORY`, `PAUSE`, `RESUME`) and interactive Desktop GUI checks are **NOT TESTED**.

## 2. Installer & Service Verification
- **Backup:** `installer/FSS-Tally-Connector.iss.bak.phase11_7`
- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):**
  - **SHA-256:** `E06D705BD17014E002CBD8318C172E2909FA2C7658D095B8EB4762E79FD0CFB9`
  - **Silent Install Exit Code:** `0`
- **Installed Service (`FSSTallyConnectorService`):**
  - **Executable:** `C:\Program Files\Friends Software Solutions\FSS Tally Connector\service\FSS.Connector.Service.exe`
  - **SHA-256:** `4C4F20445AC799E5958365D84D3851517B508C563CD7E7950A846A88F0B34D8E`
  - **Status:** `Running` (`StartType: Automatic`)

## 3. Test Status Breakdown
- **Service Installation & Startup:** **PASS** (`FSSTallyConnectorService` registered and `Running`).
- **IPC (`STATUS`, `HISTORY`, `PAUSE`, `RESUME`):** **NOT TESTED** (no named-pipe IPC server found in `src/Services/FSS.Connector.Service`).
- **Desktop GUI (Interactive Login/Settings/Account):** **NOT TESTED** (non-interactive session).
- **Regression Suites:** **PASS** (`7/7` Customer Data API, `31/31` Platform API, `60/60` .NET Release with `10` skipped).

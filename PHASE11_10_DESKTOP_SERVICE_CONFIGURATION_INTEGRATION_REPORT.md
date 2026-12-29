# Phase 11.10 — Desktop & Service Configuration Integration Report

## 1. Root Cause
- Both `FSS.Connector.Desktop` and `FSS.Connector.Service` (`SyncBackgroundWorker`) already resolve `ConnectorConfigStore` to the same machine-wide path: `C:\ProgramData\FSS\TallyConnector\connector_config.json`.
- `connector_config.json` was missing because it is only created when the user logs in or saves settings in `FSS.Connector.Desktop.exe` (which has not yet been run interactively on this machine).
- Additionally, `installer/FSS-Tally-Connector.iss` did not explicitly create `{commonappdata}\FSS\TallyConnector` with `Permissions: users-modify`, which is required so a standard interactive desktop user can write `connector_config.json` for `FSSTallyConnectorService` (`LocalSystem`).

## 2. Installer & Configuration Changes
- **Modified:** `installer/FSS-Tally-Connector.iss` — added `[Dirs]` entry `Name: "{commonappdata}\FSS\TallyConnector"; Permissions: users-modify`.
- **Backup:** `installer/FSS-Tally-Connector.iss.bak.phase11_10`
- **Defaults:** `AutoSyncEnabled` remains `false` by default; no fake credentials are generated.

## 3. Test & Acceptance Statuses
- **Architecture & Path Resolution Audit:** **PASS** (`ConnectorConfigStore` resolves `C:\ProgramData\FSS\TallyConnector\connector_config.json` for both Desktop and Service).
- **Regression Suites:** **PASS** (`7/7` Customer Data API, `31/31` Platform API, `60/60` .NET Release with `10` skipped).
- **Interactive Desktop GUI & Installed-Service Live Sync:** **NOT TESTED** (requires interactive Windows user session to log in and save settings in `FSS.Connector.Desktop.exe`).

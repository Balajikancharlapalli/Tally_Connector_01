# Phase 11.14 — Installed Desktop IPC Acceptance Report

## 1. Verdict
**PASS WITH LIMITATIONS**

- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):** `SHA-256: 343A70EE3FD42F0EF4195C430738353AA8E9144404220B5F391C824B246D3A9E`, installed silently (`ExitCode: 0`).
- **Installed Service (`FSSTallyConnectorService`):** `Running` (`Automatic`, `LocalSystem`), listening on `FSSTallyConnectorService_IPC` with `PipeSecurity` ACLs (`LocalSystem`, `BuiltinAdministrators`, `AuthenticatedUser`).
- **Desktop UI (`src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`):** Currently `SyncNow_Click` runs `SyncOrchestrator` in-process; interactive Desktop GUI IPC wiring is **NOT TESTED** in this non-interactive session.
- **Dry-Run:** `AutoSyncEnabled=false` preserved; no live writes executed.
- **Regression Suites:** `.NET Release` **60 passed, 0 failed, 10 skipped**; `Customer Data API` **7 passed, 0 failed**; `FSS Platform API` **31 passed, 0 failed**.

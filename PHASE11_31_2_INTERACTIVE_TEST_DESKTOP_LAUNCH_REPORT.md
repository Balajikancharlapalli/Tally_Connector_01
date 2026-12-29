# Phase 11.31.2 — Interactive Test Desktop Launch Report

## 1. Test-Only Configuration Override
- **Modified:** `src/Synchronization/FSS.Sync.Engine/ConnectorConfigStore.cs` (backup: `ConnectorConfigStore.cs.bak.phase11_31_2`) — added explicit opt-in `FSS_TEST_CONFIG_PATH` environment variable override while preserving `C:\ProgramData\FSS\TallyConnector\connector_config.json` as the production default.
- **Isolated Config Path:** `C:\Users\Balu\.gemini\antigravity\brain\42c5584a-e57a-4131-b276-6b904b9dd364\scratch\test_connector_config.json` (`AutoSyncEnabled=false`).
- **Published Test Executable:** `src\Desktop\FSS.Connector.Desktop\bin\Release\net10.0-windows\win-x64\publish\FSS.Connector.Desktop.exe`
- **PHP API (`127.0.0.1:4200`):** Running (`fss-php-test` -> `127.0.0.1:33062`).

## 2. Launch Command
```powershell
$env:FSS_TEST_CONFIG_PATH = "C:\Users\Balu\.gemini\antigravity\brain\42c5584a-e57a-4131-b276-6b904b9dd364\scratch\test_connector_config.json"
Start-Process "src\Desktop\FSS.Connector.Desktop\bin\Release\net10.0-windows\win-x64\publish\FSS.Connector.Desktop.exe"
```

## 3. Manual Acceptance Steps (Pending User Confirmation)
1. Open **Settings**.
2. Enter `http://127.0.0.1:4200`.
3. Click **TEST CONNECTION** and confirm **Customer API Status** becomes `Connected`.
4. Click **SAVE CONFIGURATION**.
5. Close and reopen the test Desktop using the same command.
6. Confirm **Customer API Status** remains `Connected`.
7. Do **not** click **SYNC NOW**.

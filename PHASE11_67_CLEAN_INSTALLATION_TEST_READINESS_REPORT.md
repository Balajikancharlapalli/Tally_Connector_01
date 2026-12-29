# Phase 11.67 — Clean Windows Installation Test Readiness Report

## Verdict: `ISOLATED_TEST_MACHINE_UNAVAILABLE`

---

## 1. Stage 1 — Environment Discovery
- **Hyper-V (`Get-VM`)**: `HYPERV_AVAILABLE=False`.
- **VirtualBox (`VBoxManage.exe`)**: `VBOX_AVAILABLE=False`.
- No isolated local Windows VM or clean test machine is available on this host.

---

## 2. Stage 2 — Installer Integrity
- **Path**: `installer\output\FSS-Tally-Connector-Setup.exe`
- **Size**: `72,680,407` bytes (~69.3 MB)
- **SHA-256**: `67F0FA0849C98A75208A82DCB1B480E097A58B378CE2A870D691E308F0CDCF99` (`SHA256_MATCH=True`).

---

## 3. Stage 3 & 4 — Target Test Environment Requirements & Test Plan
- **Target**: Clean Windows 10/11 x64 machine without .NET 10 installed, with Administrator privileges and isolated from production.
- **Test Plan**:
  1. Run `FSS-Tally-Connector-Setup.exe` without installing .NET 10.
  2. Launch `FSS.Connector.Desktop.exe` and confirm no .NET download prompt appears.
  3. Confirm `FSSTallyConnectorService` is registered (`Automatic`) and `Running`.
  4. Confirm `C:\ProgramData\FSS\TallyConnector\connector_config.json` is readable and `AutoSyncEnabled=false` by default.
  5. Run uninstaller and confirm user configuration in `ProgramData` is preserved.

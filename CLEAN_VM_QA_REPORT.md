# FSS Tally Connector v1.0.0 — Clean Windows VM QA Procedure & Report

- **Installer:** `C:\Users\Balu\.gemini\antigravity\scratch\FSS-Tally-Connector\installer\output\FSS-Tally-Connector-Setup.exe`
- **Size:** `46,655,958 bytes`
- **Expected SHA-256:** `5E508ADD1C7CBF7E0EB216C412C4A9C636E092B62BB8E308B161EA50F874F91E` (Verified: **Match = True**)
- **Authenticode Signature:** `NotSigned` (unsigned; Windows SmartScreen prompt expected until signed)
- **Clean VM / Windows Sandbox:** Unavailable (`WindowsSandbox: False`)
- **Verdict:** **BLOCKED** (Installer SHA-256 verified; clean-machine installation QA requires a clean Windows 11 VM or Windows Sandbox.)
- **Environment:** Clean Windows 10/11 x64 VM (without .NET 10 Desktop Runtime pre-installed)

## Pre-Test SHA-256 Verification
```powershell
(Get-FileHash .\FSS-Tally-Connector-Setup.exe -Algorithm SHA256).Hash -eq "C66A585B8719C2BA011C77AFEA3B0A679DEEC9666EE579BE2D71C776B5374085"
```

## QA Checklist

| # | Scenario | Expected Result | Status |
|---:|---|---|---|
| 1 | Installer SHA-256 verification | Matches expected SHA-256 | PASS |
| 2 | Clean install (no .NET 10 pre-installed) | Installs to `C:\Program Files\Friends Software Solutions\FSS Tally Connector`, creates shortcuts | NOT TESTED (Pending clean VM) |
| 3 | Application launch | Launches without `.NET Desktop Runtime` prompt | NOT TESTED (Pending clean VM) |
| 4 | Registration & Welcome Email (QA account) | Registration succeeds; Welcome Email received | NOT TESTED (Pending clean VM) |
| 5 | Serial verification & auto-activation | Activates without admin approval; proceeds to Password Setup | NOT TESTED (Pending clean VM) |
| 6 | Password setup & Login | Login succeeds and opens Dashboard | NOT TESTED (Pending clean VM) |
| 7 | TallyPrime auto-connect & disconnect | Connects automatically when TallyPrime opens; disconnects when closed | NOT TESTED (Pending clean VM) |
| 8 | Customer Data API config & sync | `TEST CONNECTION` + `SAVE CONFIGURATION` (DPAPI) + sync succeeds | NOT TESTED (Pending clean VM) |
| 9 | Reboot recovery & Upgrade | Config and session persist across reboot and re-install | NOT TESTED (Pending clean VM) |
| 10 | Uninstall | Removes `{app}` while preserving `C:\ProgramData\FSS\TallyConnector` | NOT TESTED (Pending clean VM) |

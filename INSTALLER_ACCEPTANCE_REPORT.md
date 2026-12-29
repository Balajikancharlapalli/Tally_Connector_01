# FSS Tally Connector v1.0.0 — Installer Acceptance Report

- **Installer:** `installer\output\FSS-Tally-Connector-Setup.exe`
- **Size:** `46,654,733 bytes`
- **SHA-256:** `C66A585B8719C2BA011C77AFEA3B0A679DEEC9666EE579BE2D71C776B5374085`
- **Compiler:** Inno Setup 6.7.3 (`installer\FSS-Tally-Connector.iss`)

## 1. Installer Contents & Runtime Dependencies — PASS
- Packages all files from `src\Desktop\FSS.Connector.Desktop\bin\Release\net10.0-windows\win-x64\publish\*` (`recursesubdirs createallsubdirs`), including `FSS.Connector.Desktop.exe` and the self-contained .NET 10 Desktop Runtime.

## 2. Install Directory, Shortcuts & Upgrade/Uninstall Safety — PASS
- **Install Directory:** `{autopf}\Friends Software Solutions\FSS Tally Connector` (`ArchitecturesAllowed=x64compatible`, `PrivilegesRequired=admin`).
- **Shortcuts:** Start Menu (`{group}\FSS Tally Connector`) and optional Desktop shortcut (`{autodesktop}\FSS Tally Connector`).
- **Upgrade & Uninstall Safety:** Customer configuration (`C:\ProgramData\FSS\TallyConnector\connector_config.json`, DPAPI-encrypted credentials) and logs (`C:\ProgramData\FSS\TallyConnector\logs`) are stored outside `{app}` and are **not** deleted during upgrades or uninstall.

## 3. Secret Scanning — PASS
- No `.env`, private keys, JWTs, or test credentials are packaged in `publish\` or `FSS-Tally-Connector-Setup.exe`.

## 4. Live Installation Test Status — PENDING
- Static inspection and SHA-256 verification passed. Live installation/upgrade/uninstall testing on a clean Windows VM remains **pending** (not executed on this host to avoid altering the local environment).

## 5. Final Acceptance Recommendation
- **ACCEPTED FOR CLEAN-VM QA** — Ready for clean Windows VM installation testing prior to customer distribution.

# FSS Tally Connector — Installation Guide (v1.0.0)

1. Run `FSS-Tally-Connector-Setup.exe` (self-contained `win-x64`, bundles .NET 10 Desktop Runtime).
2. Launch **FSS Tally Connector** from the Start Menu or Desktop shortcut.
3. Register or log in using your FSS account (`https://fssconnector.friendssoftwaresolutions.in`).
4. Open **Settings → Customer Data API Configuration**, enter your Customer API Base URL (HTTPS), Auth Type, Credential, and optional Tenant/Company ID, then click **TEST CONNECTION** and **SAVE CONFIGURATION**.
5. Open TallyPrime or Tally ERP 9 — the connector will automatically detect and connect to Tally on `127.0.0.1:9000`.

# FSS Tally Connector — Release Notes v1.0.0

- **Version:** `1.0.0-PROD`
- **Platform API:** `https://fssconnector.friendssoftwaresolutions.in`
- **Highlights:**
  - Customer registration, automatic serial verification & activation (no admin approval required), password setup, and login.
  - Separated **FSS Platform API** from **Customer Data API** (`CustomerDataApiClient`, OpenAPI v1 contract, Windows DPAPI credential encryption).
  - Automatic TallyPrime / Tally ERP 9 connection and disconnect detection.
  - Self-contained `win-x64` Windows Desktop executable and Inno Setup installer (`FSS-Tally-Connector-Setup.exe`).

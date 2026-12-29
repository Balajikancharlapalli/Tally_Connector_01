# Phase 11.10.3 — Loopback HTTP Validation Fix Report

## 1. Root Cause
The installed Desktop binary had been published on `12/11/2026` **before** the loopback-HTTP exception (`uri.IsLoopback` in `CustomerDataApiClient.ValidateUrl` and `!isLoopback` in `MainWindow.BuildCustomerApiConfigFromInputs`) was added, so the installed app still rejected `http://127.0.0.1:4100` with `"HTTPS is required for Customer API URLs."`.

## 2. Build, Installer & Installation Verification
- **.NET Release Tests (`dotnet test FSS-Tally-Connector.sln -c Release`):** **60 passed, 0 failed, 10 skipped**.
- **Desktop Release Publish (`win-x64`, self-contained):** Succeeded.
  - `FSS.Infrastructure.API.dll` **Publish SHA-256:** `4185FE1C8ECA49A3F83DF8572F55057137A0673B5F9DE338BD0DBBC2BB1143E9`
- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):**
  - **SHA-256:** `F970CC750E7BED9B1AF4758ECDC1CDC307067E2B131F195555A96944F2FBF8E9`
  - **Silent Install Exit Code:** `0`
- **Installed `FSS.Infrastructure.API.dll` SHA-256:** `4185FE1C8ECA49A3F83DF8572F55057137A0673B5F9DE338BD0DBBC2BB1143E9` (**Exact match**).

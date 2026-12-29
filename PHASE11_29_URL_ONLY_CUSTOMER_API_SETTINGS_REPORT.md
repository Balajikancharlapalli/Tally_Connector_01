# Phase 11.29 — URL-Only Customer API Settings Report

## 1. Verdict
**PASS WITH LIMITATIONS** — Settings UI now displays only **Customer API Base URL**, **TEST CONNECTION**, **SAVE CONFIGURATION**, and **Customer API Status**, while preserving `AuthType`, DPAPI-encrypted `Credential`, `TenantId`, and `CompanyIdentifier` in `ConnectorConfigStore`. Automatic server-side provisioning of `CUSTOMER_API_KEY` from the FSS Platform API to a new customer's Desktop is not yet implemented, so URL-only configuration relies on pre-saved DPAPI credentials.

## 2. Files Changed & Backups
- **Modified:** `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml` (backup: `MainWindow.xaml.bak.phase11_29`)
  - Collapsed the `Authentication Type` / `API Key / Credential` and `Tenant ID` / `Company Identifier` grids (`Visibility="Collapsed"`).
  - `BuildCustomerApiConfigFromInputs()` and `SaveCustomerApi_Click()` continue to read/preserve existing DPAPI credentials and tenant/company metadata from `ConnectorConfigStore`.

## 3. Regression Results
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release`):** **60 passed, 0 failed, 10 skipped**.
- **Desktop Release Publish:** Succeeded (`win-x64`, self-contained).
- **Interactive Desktop GUI:** **NOT TESTED** (non-interactive session).

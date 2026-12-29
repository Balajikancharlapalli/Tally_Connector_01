# Settings Platform URL Fix Report — v1.0.0

## 1. Root Cause
In `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs:229`, `TxtCloudApiUrl.Text` was still initialized from `_configuredApiUrl` (loaded from `api_config.json`), causing the Settings screen to display stale values like `https://ionox.in/Tally/test.js` even though `GetApiBaseUrl()` was pinned to `FixedFssPlatformBaseUrl`.

## 2. Files Changed
- `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`: Updated line 229 to set `TxtCloudApiUrl.Text = FixedFssPlatformBaseUrl;` (`https://fssconnector.friendssoftwaresolutions.in`, read-only in `MainWindow.xaml`).

## 3. Tests Executed
- `dotnet test FSS-Tally-Connector.sln -c Release`: **60 passed, 0 failed, 10 skipped** (`Live_Phase*`).

## 4. Customer Data API Separation
- Customer Data API configuration (`TxtCustomerApiUrl`, `CmbCustomerAuthType`, `PwdCustomerCredential`, `TxtCustomerTenantId`, `TxtCustomerCompanyId`) remains completely separate and encrypted via Windows DPAPI.

## 5. Updated Artifacts
- `FSS.Connector.Desktop.dll`: `67,584 bytes` | SHA-256: `BA7C234F7AB546992194F1D311A710608E951D82FDE2017EB122D3DD1B6A18E5`
- `installer\output\FSS-Tally-Connector-Setup.exe`: `46,655,958 bytes` | SHA-256: `5E508ADD1C7CBF7E0EB216C412C4A9C636E092B62BB8E308B161EA50F874F91E`

# Customer API Loopback HTTP Fix Report

## 1. Files Changed
- `src/Infrastructure/API/CustomerDataApiClient.cs`: Updated `ValidateUrl()` to allow `http://` only when `uri.IsLoopback` (`127.0.0.1`, `localhost`, `::1`), while continuing to reject non-loopback `http://`, `.js` files, and invalid URLs.
- `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`: Updated `BuildCustomerApiConfigFromInputs()` to set `RequireHttps: !isLoopback`.
- `tests/Unit/CustomerDataApiTests.cs`: Updated `ValidateUrl_AllowsLoopbackHttp_RejectsNonLoopbackHttp_AndRejectsJsFiles` covering `http://127.0.0.1:4100`, `http://localhost:4100`, `https://api.ionox.in`, `http://api.ionox.in`, `https://ionox.in/Tally/test.js`, and invalid URLs.

## 2. Authentication Compatibility
- `CustomerDataApiClient` supports `Bearer` (`Authorization: Bearer`), `ApiKeyHeader` (`X-API-Key`), `Basic` (`Authorization: Basic`), and `None`.
- `FSS.CustomerData.API` (`src/app.js`) validates `Authorization: Bearer` and `X-API-Key` using timing-safe comparison against `CUSTOMER_API_KEY` (note: `Basic` and `None` are not used when `CUSTOMER_API_KEY` is enforced on the server).

## 3. Test & Build Results
- `dotnet test FSS-Tally-Connector.sln -c Release`: **60 passed, 0 failed, 10 skipped** (`Live_Phase*`).
- Installer was **not** rebuilt per instructions.

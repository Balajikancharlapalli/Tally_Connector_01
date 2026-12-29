# FSS Tally Connector — Platform API URL Fix Report

## 1. Root Cause
`GetApiBaseUrl()` in `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs` previously read `TxtCloudApiUrl.Text` or `_configuredApiUrl` (loaded from `C:\ProgramData\FSS\TallyConnector\api_config.json` / `LOCALAPPDATA`). When a stale URL (such as `https://ionox.in/Tally/test.js` or a `/v1`-suffixed URL) was present, `POST {baseUrl}/v1/onboarding/register` returned **HTTP 404**, which `Register_Click` displayed as `"Registration service is unavailable. Contact support."`.

## 2. Files Changed
- `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`
  - Pinned `GetApiBaseUrl()` to `FixedFssPlatformBaseUrl = "https://fssconnector.friendssoftwaresolutions.in"` so FSS Platform endpoints (`/v1/onboarding/*`, `/v1/sessions/me`) never use stale `api_config.json` values or double-append `/v1`.
  - Added safe diagnostic logging in `Register_Click` (`POST /v1/onboarding/register -> HTTP <status>`) without personal data or secrets.
- `tests/Unit/CustomerDataApiTests.cs`
  - Added `PlatformApiUrl_RejectsStaleScriptUrls_AndDoesNotDoubleAppendV1` test.

## 3. Build & Test Results
- `dotnet build FSS-Tally-Connector.sln -c Release --no-restore`: **0 Warning(s), 0 Error(s)**.
- `dotnet test FSS-Tally-Connector.sln -c Release --no-build`: **60 passed, 0 failed, 10 skipped** (`Live_Phase*` requiring live Tally).

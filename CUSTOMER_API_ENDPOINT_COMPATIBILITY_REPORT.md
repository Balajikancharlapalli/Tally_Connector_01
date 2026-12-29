# Customer API Endpoint Compatibility Report (`https://ionox.in/Tally/test.js`)

## 1. Why Desktop Reports `Invalid API`
In `src/Infrastructure/API/CustomerDataApiClient.cs:86`, `ValidateUrl()` checks:
```csharp
if (uri.AbsolutePath.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
{
    return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.InvalidApi, "URL points to a static script, not a REST API.");
}
```

## 2. Actual Response from `GET https://ionox.in/Tally/test.js`
- **HTTP Status:** `200 OK`
- **Content-Type:** `application/x-javascript`
- **Body:** Raw JavaScript source code (`import express from 'express'; ... export function createTwoWaySyncRouter() { ... }`) served as a static file on Hostinger (`hcdn`), **not** a running Express REST API.

## 3. Expected Customer Data API Contract (`docs/customer-api-openapi.yaml`)
The Customer Data API Base URL must point to a **running HTTPS REST API** (not a `.js` file) implementing:
- `GET /health` -> `200 OK` JSON (`{"status":"healthy"}`)
- `GET /v1/sync/status` -> `200 OK` JSON (`{"status":"IDLE"}`)
- `POST /v1/sync/push/masters`, `POST /v1/sync/push/vouchers`, `POST /v1/sync/push/reports`
- `GET /v1/sync/pull/masters`, `GET /v1/sync/pull/vouchers`
- `POST /v1/sync/acknowledge`, `POST /v1/sync/failures`

## 4. Recommended Correction
Deploy and run `test.js` inside a Node.js/Express process on your server/hosting (mounted under `/v1` with `GET /health` and `GET /v1/sync/status` returning JSON), then enter that running API's base URL (e.g., `https://api.ionox.in`) in **Settings → Customer Data API Configuration**.

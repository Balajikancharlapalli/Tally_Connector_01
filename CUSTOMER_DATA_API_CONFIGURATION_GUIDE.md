# FSS Tally Connector — Customer Data API Configuration Guide

## 1. Architecture Overview
- **FSS Platform API** (`https://fssconnector.friendssoftwaresolutions.in`, fixed/read-only): Handles registration, serial verification, password setup, login, licensing, and `/v1/sessions/me`.
- **Customer Data API** (customer-hosted HTTPS REST API): Handles all Tally accounting data synchronization (`masters`, `vouchers`, `reports`, `pull`, `acknowledge`, `failures`).

## 2. How Each Field Is Obtained & Configured
1. **Customer API Base URL (Required, HTTPS):**
   - Provided by the customer's own backend (e.g., `https://api.example-customer.com`).
   - Must be `https://` (not a `.js` file or `http://`).
2. **Authentication Type:**
   - `None`, `Bearer`, `ApiKeyHeader`, or `Basic` — chosen to match what the customer's API expects.
3. **API Key / Credential:**
   - **Issued by the customer's own API** (not by FSS).
   - Stored encrypted on Windows using **DPAPI** (`DpapiSecretProtector`) in `C:\ProgramData\FSS\TallyConnector\connector_config.json` and never displayed in plain text.
   - Sent as:
     - `Bearer`: `Authorization: Bearer <credential>`
     - `ApiKeyHeader`: `X-API-Key: <credential>`
     - `Basic`: `Authorization: Basic <base64(user:pass)>`
4. **Tenant ID (Optional):** Sent as `X-Tenant-Id` header if provided.
5. **Company Identifier (Optional):** Sent as `X-Company-Id` header if provided.

## 3. Required Endpoints (`CustomerDataApiClient.cs` & `docs/customer-api-openapi.yaml`)
- `GET /health` -> HTTP 200 JSON object (e.g., `{"status":"healthy"}`)
- `GET /v1/sync/status` -> HTTP 200 JSON object
- `POST /v1/sync/push/masters`
- `POST /v1/sync/push/vouchers`
- `POST /v1/sync/push/reports`
- `GET /v1/sync/pull/masters`
- `GET /v1/sync/pull/vouchers`
- `POST /v1/sync/acknowledge`
- `POST /v1/sync/failures`

## 4. Sample Configuration (Dummy Values)
- **Customer API Base URL:** `https://api.example-customer.com`
- **Authentication Type:** `Bearer`
- **API Key / Credential:** `example-customer-api-token-replace-me`
- **Tenant ID:** `tenant-001`
- **Company Identifier:** `comp-abc`

Click **TEST CONNECTION** (verifies `/health` and `/v1/sync/status`), then **SAVE CONFIGURATION**.

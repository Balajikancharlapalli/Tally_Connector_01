# Customer Data API — Deployment Plan

## 1. Existing Source & Database Architecture
- **Source (`test.js`):** Express router (`createTwoWaySyncRouter`) with `/sync/push/masters`, `/sync/push/vouchers`, `/sync/queue`, `/sync/pull/masters`, `/sync/pull/vouchers`, and `/sync/acknowledge`.
- **Database:** Customer-owned MySQL database (`tally_companies`, `ledgers`, `vouchers`, `sync_jobs`, `export_queue`).

## 2. Hostinger Node.js Compatibility
- `https://ionox.in/Tally/test.js` is currently served via Hostinger static web hosting (`hcdn`/`hpanel`).
- **Requirement:** A persistent Node.js 22+ runtime (Hostinger Cloud/VPS or Node.js App Manager, or another Node.js host) is required—static shared hosting cannot run Express.

## 3. Proposed Base URL & Required Endpoints
- **Proposed Base URL:** `https://api.ionox.in` (or `https://ionox.in/tally-api` reverse-proxied to the Node.js process).
- **Required Endpoints:**
  - `GET /health` → `200 OK` `{"status":"healthy"}`
  - `GET /v1/sync/status` → `200 OK` `{"status":"IDLE"}`
  - `POST /v1/sync/push/masters`, `POST /v1/sync/push/vouchers`, `POST /v1/sync/push/reports`
  - `GET /v1/sync/pull/masters`, `GET /v1/sync/pull/vouchers`
  - `POST /v1/sync/acknowledge`, `POST /v1/sync/failures`

## 4. Security & Environment Configuration
- Configure `.env` on the customer host (never committed): `PORT`, `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`, `CUSTOMER_API_KEY` (independent from FSS Platform JWTs).
- Enforce HTTPS, validate `Authorization: Bearer` / `X-API-Key`, and scope queries by `X-Tenant-Id` / `X-Company-Id`.

## 5. Deployment & Rollback Steps
1. Deploy the Express server alongside `test.js` (without deleting `test.js`) on a Node.js-capable host behind HTTPS.
2. Start the Node.js process (e.g., PM2 or systemd) and verify `GET /health` and `GET /v1/sync/status`.
3. Configure the new Base URL and API Key in **FSS Tally Connector → Settings → Customer Data API Configuration** and click **TEST CONNECTION** → **SAVE CONFIGURATION**.
4. **Rollback:** Stop the Node.js process and remove the reverse-proxy route; existing customer MySQL data remains untouched.

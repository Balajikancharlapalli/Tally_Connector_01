# Phase 11 — Customer Data API Production Deployment Preparation Report

## 1. Verdict
**READY WITH LIMITATIONS**

`FSS.CustomerData.API` is functionally, transactionally, and security-verified locally (`7/7` API unit tests, `31/31` Platform API tests, `60/60` .NET Release tests). Production deployment requires:
1. Confirming network/MySQL connectivity from the Docker host to the customer's MySQL database (Hostinger `srv465.hstgr.io` or customer-hosted MySQL).
2. Provisioning independent `CUSTOMER_API_KEY` and `CUSTOMER_ADMIN_JWT_SECRET` values in `.env.customer` (never reusing FSS Platform secrets).
3. Adding a `Dockerfile` for `src/Cloud/FSS.CustomerData.API` and a Cloudflare Tunnel HTTPS route (e.g. `https://api.ionox.in` -> `http://fss-customer-data-api:4100`).

## 2. Production Architecture
- **FSS Platform API (Existing):** `fss-tally-api` + `fss-tally-mysql` behind Cloudflare Tunnel (`https://fssconnector.friendssoftwaresolutions.in`). **Must remain isolated** from customer accounting data.
- **Customer Data API (Proposed):** `fss-customer-data-api` container on port `4100` (no public host port published), attached to the Cloudflare Tunnel network for HTTPS termination.
- **Customer Database:** Customer-owned MySQL (existing website schema), **not** `fss_connector_platform`.

## 3. Database Compatibility & Non-Destructive Migration Plan
- **Required Tables:** `tally_companies`, `ledgers` (with `alter_id`, `source_system`), `vouchers` (with `alter_id`, `source_system`), `voucher_entries`, `export_queue`, `sync_jobs`, `error_logs`, `sync_conflicts`, `sync_conflict_audit_logs`.
- **Pre-Migration Backup:** `mysqldump --single-transaction --routines --triggers <customer_db> > backup_pre_phase11.sql`
- **Migration:** Apply only `CREATE TABLE IF NOT EXISTS sync_conflict_audit_logs (...)` and `ALTER TABLE ... ADD COLUMN IF NOT EXISTS ...` where missing. **Never** drop/recreate tables or run `init-db.js`.
- **Rollback:** Restore from `backup_pre_phase11.sql` if needed.

## 4. Security Review
- **Independent Secrets:** `CUSTOMER_API_KEY` (API auth) and `CUSTOMER_ADMIN_JWT_SECRET` (HS256 admin JWTs, `iss=fss-customer-admin`, `aud=fss-customer-data-api`).
- **Isolation:** `X-Tenant-Id` and `X-Company-Id` enforced on all `/v1/*` routes; admin identity derived from verified JWT `sub`.
- **Protections:** `helmet()`, `10mb` JSON limit, parameterized SQL (`mysql2/promise`), transactional `SELECT ... FOR UPDATE` on conflict resolution, append-only `sync_conflict_audit_logs`.
- **Recommended Hardening:** Add `express-rate-limit` and explicit `cors` allowlist before public internet exposure.

## 5. Docker & HTTPS Design
```dockerfile
FROM node:22-alpine
WORKDIR /app
COPY package*.json ./
RUN npm ci --omit=dev
COPY src ./src
EXPOSE 4100
HEALTHCHECK --interval=30s --timeout=5s CMD wget -qO- http://127.0.0.1:4100/health || exit 1
CMD ["node", "src/server.js"]
```
- **Proposed Compose Service (`fss-customer-data-api`):** `env_file: .env.customer`, `restart: unless-stopped`, no `ports:` host binding, `networks: [cloudflared-net]`.
- **Cloudflare Tunnel:** Route `https://api.ionox.in` -> `http://fss-customer-data-api:4100` (HTTPS-only at edge).

## 6. Operational Readiness & Deployment Sequence
1. Back up customer MySQL database (`mysqldump`).
2. Verify MySQL TCP/TLS reachability from the host.
3. Apply non-destructive schema additions (`sync_conflict_audit_logs`).
4. Build `fss-customer-data-api` image and start container with `.env.customer`.
5. Configure Cloudflare Tunnel hostname and verify `GET /health` over HTTPS.
6. Run smoke tests: `GET /v1/sync/status`, `POST /v1/sync/push/masters`, `GET /v1/sync/pull/vouchers`, `GET /v1/sync/conflicts`.
7. **Rollback:** `docker compose stop fss-customer-data-api` and remove Cloudflare Tunnel route.

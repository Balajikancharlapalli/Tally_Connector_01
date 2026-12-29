# Production Login Fix — Security Review

## 1. `mysql2` & Network Context
- **Package:** `mysql2` (`^3.11.3` in `src/Cloud/FSS.Connector.API/package.json`)
- **MySQL Host:** `fss-tally-mysql` (MySQL 8.4, `caching_sha2_password`)
- **Docker Network:** Private isolated bridge `tally-connector_fss-tally-net` (MySQL port `3306` is not exposed to the host or public internet).

## 2. Security Assessment (`allowPublicKeyRetrieval: true`)
- `allowPublicKeyRetrieval: true` allows `mysql2` to fetch MySQL 8.4's RSA public key for `caching_sha2_password` over non-TLS connections.
- **Risk:** On untrusted/public networks, RSA key retrieval without TLS could be subject to MITM.
- **Mitigation:** `fss-tally-api` ↔ `fss-tally-mysql` communicates **exclusively** over the isolated private Docker bridge network `tally-connector_fss-tally-net` on `FSS2010`, so `allowPublicKeyRetrieval: true` is acceptable here.

## 3. Minimal Required Changes
1. `src/Cloud/FSS.Connector.API/src/db/pool.js`: Add `allowPublicKeyRetrieval: true` to `getCentralPool()`.
2. `src/Cloud/FSS.Connector.API/src/app.js`: Already fixed `/v1/sessions/me` to use `licensing.getCustomer(customerId)`.

## 4. Deployment & Rollback Plan (Awaiting Approval)
- **Deploy:**
  1. `scp src/Cloud/FSS.Connector.API/src/db/pool.js src/Cloud/FSS.Connector.API/src/app.js fss-server:/srv/fss-server/tally-connector/src/` (into `src/db/` and `src/`).
  2. `ssh fss-server "cd /srv/fss-server/tally-connector && docker compose up -d --build --no-deps fss-tally-api"`
- **Post-Deploy Checks:**
  - `GET https://fssconnector.friendssoftwaresolutions.in/health` → `200 OK`
  - `POST https://fssconnector.friendssoftwaresolutions.in/v1/onboarding/login` → `401` on invalid credentials (not `500`)
  - `GET https://fssconnector.friendssoftwaresolutions.in/v1/sessions/me` → `401` without token (not `500`)
- **Rollback:** Restore `src/` from `/srv/fss-server/tally-connector-pre-autoact-backup.tar.gz` and run `docker compose up -d --build --no-deps fss-tally-api`.

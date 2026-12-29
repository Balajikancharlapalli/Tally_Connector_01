# Production Login Fix Deployment Report

- **Timestamp:** `2026-12-14T11:38+05:30`
- **Backup:** `/srv/fss-server/tally-connector-pre-loginfix-backup.tar.gz` (`5.5K`)
- **Files Deployed:**
  - `src/db/pool.js` (`shouldAllowPublicKeyRetrieval` + `DB_ALLOW_PUBLIC_KEY_RETRIEVAL=true` in `.env`)
  - `src/app.js` (`/v1/sessions/me` using `licensing.getCustomer(customerId)`)
- **Container Rebuild:** `docker compose up -d --build --no-deps fss-tally-api` (`fss-tally-mysql` untouched)
- **Verification:**
  - `GET https://fssconnector.friendssoftwaresolutions.in/health` → `{"status":"healthy","version":"1.0.0-PROD","database":"connected"}`
  - `POST https://fssconnector.friendssoftwaresolutions.in/v1/onboarding/login` → `{"ok":false,"status":401,"error":"INVALID_CREDENTIALS"}` (no `500 PUBLIC_KEY_RETRIEVAL_NOT_ALLOWED`)
  - `GET https://fssconnector.friendssoftwaresolutions.in/v1/sessions/me` → `{"error":"UNAUTHORIZED","message":"Missing Bearer token"}`
- **Final Verdict:** **PASS**

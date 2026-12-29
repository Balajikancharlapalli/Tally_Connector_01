# Production Login Fix — Local Verification Report

## 1. Root Causes
1. **`src/Cloud/FSS.Connector.API/src/db/pool.js`:** `getCentralPool()` previously enabled `allowPublicKeyRetrieval` only for `127.0.0.1`/`localhost`, causing `PUBLIC_KEY_RETRIEVAL_NOT_ALLOWED` against `fss-tally-mysql` (MySQL 8.4 `caching_sha2_password`).
2. **`src/Cloud/FSS.Connector.API/src/app.js`:** `/v1/sessions/me` previously referenced undefined `licensingService` instead of `licensing` (fixed locally).

## 2. Files Changed
- `src/Cloud/FSS.Connector.API/src/db/pool.js`: Added `shouldAllowPublicKeyRetrieval(host, envFlag)` (defaults to `false` for non-loopback hosts unless `DB_ALLOW_PUBLIC_KEY_RETRIEVAL=true`).
- `src/Cloud/FSS.Connector.API/tests/loginFix.test.js`: Added unit tests for `shouldAllowPublicKeyRetrieval` and `/v1/sessions/me` (401, 200 active, 403 suspended, 403 disabled desktop).


## 3. Local Test Results
- `npm.cmd test`: **31 passed, 0 failed, 0 skipped**
- `node --test tests/loginFix.test.js`: **2 passed, 0 failed, 0 skipped**
- `node --check src/db/pool.js` & `node --check src/app.js`: **Passed**

## 4. Required Production Configuration (Not Yet Deployed)
- Set `DB_ALLOW_PUBLIC_KEY_RETRIEVAL=true` in `/srv/fss-server/tally-connector/.env` on `fss-server` when deploying `pool.js` and `app.js`.

# Login HTTP 500 Root Cause Report

## 1. Failed Endpoint
- `POST https://fssconnector.friendssoftwaresolutions.in/v1/onboarding/login`

## 2. Actual Server-Side Exception (`fss-tally-api` logs)
```
[Onboarding Error] PUBLIC_KEY_RETRIEVAL_NOT_ALLOWED
```

## 3. Root Cause
`src/Cloud/FSS.Connector.API/src/db/pool.js` (`getCentralPool()`) creates a `mysql2/promise` pool against `fss-tally-mysql` (MySQL 8.4, which uses `caching_sha2_password` by default) **without** `allowPublicKeyRetrieval: true`. When `mysql2` opens a new pool connection, MySQL 8.4 requires RSA public-key retrieval, throwing `PUBLIC_KEY_RETRIEVAL_NOT_ALLOWED`, which `handleOnboarding` in `src/app.js` returns as `HTTP 500 INTERNAL_SERVER_ERROR`.

*(Also observed in logs: `[Session Validation Error] licensingService is not defined` on `/v1/sessions/me`, which was already fixed locally in `src/app.js` but not yet deployed to `fss-server`.)*

## 4. Relevant Source Files
- `src/Cloud/FSS.Connector.API/src/db/pool.js`
- `src/Cloud/FSS.Connector.API/src/app.js`

## 5. Recommended Fix
1. Add `allowPublicKeyRetrieval: true` to `getCentralPool()` in `src/Cloud/FSS.Connector.API/src/db/pool.js`.
2. Deploy `pool.js` and the already-fixed `app.js` (`licensing` fix for `/v1/sessions/me`) to `fss-server` and rebuild **only** `fss-tally-api` (`--no-deps`).
3. **Server-side fix required:** **YES**.

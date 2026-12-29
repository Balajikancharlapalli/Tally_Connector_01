# Phase 11.52 — Existing TallyWeb and Hostinger Test Database Runtime Verification Report

## 1. Stage 1 & 5 — Website Startup & Browser Accessibility (`http://localhost:3000`)
- **Port 3000**: Already in use (`EADDRINUSE: address already in use :::3000`) by an existing running `tally-web` instance.
- **HTTP Check (`http://localhost:3000`)**: `HTTP 200`, `8,069` bytes (page loads).

---

## 2. Stage 2 — Hostinger Database Connectivity (`srv465.hstgr.io:3306` / `u588459601_tally`)
- **Result**: **FAILED (`Access denied`)**
- **Exact Error**: `Access denied for user 'u588459601_tally'@'2405:201:c008:8807:cdd7:ab57:fb89:3249' (using password: YES)`
- **Finding**: Hostinger MySQL is reachable over TCP, but rejects remote connections from the current IPv6 address (`2405:201:c008:8807:cdd7:ab57:fb89:3249`). Table availability, company IDs, and queue counts on `u588459601_tally` could not be queried.

---

## 3. Stage 3 — PHP Customer Data API (`http://127.0.0.1:4200`)
- **`fss-php-test` Environment**: Connected to `host.docker.internal:33062`, database `tallyweb_fss_integration_test` (local disposable MySQL), **not** Hostinger `u588459601_tally`.

---

## 4. Stage 4 — TallyPrime (`http://127.0.0.1:9000`)
- **Read-Only `List of Companies`**: `HTTP 200`, `Balaji Softwaren Limited` confirmed (`HAS_BALAJI=True`).

---

## 5. Next Step
Add the current IP/IPv6 (`2405:201:c008:8807:cdd7:ab57:fb89:3249`) to Hostinger **Remote MySQL** allowlist (or verify the `.env` DB credentials) before attempting any controlled test entries against `u588459601_tally`.

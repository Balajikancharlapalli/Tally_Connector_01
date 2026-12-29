# Phase 11.51 — Existing Local Website and Hostinger Database Connectivity Audit Report

## 1. Actual Architecture & Website URL
- **Project**: `C:\Users\Balu\.gemini\antigravity\scratch\tally-web`
- **Backend Runtime**: Node.js + Express (`^4.21.2`) + `mysql2` (`^3.12.0`), entry point `server.js`.
- **Configured Local URL**: `http://localhost:3000` (`PORT=3000` in `.env`).
- **Current Runtime Status**: Not currently running/listening on port `3000` (or `3100`).

---

## 2. Database Connectivity Configuration (No Secrets Exposed)
- **Host**: `srv465.hstgr.io` (Hostinger MySQL)
- **Port**: `3306`
- **Database**: `u588459601_tally`
- **Tables**: `ledgers`, `vouchers`, `voucher_entries`, `export_queue`, `account_groups`.
- **Read-Only Note**: Because `tally-web` is not running and we did not open a write/mutating session to Hostinger, live Hostinger query execution was not performed.

---

## 3. Ledger, Voucher & Queue Integration Findings
- **Ledger Creation**: `POST /api/ledgers` inserts into `ledgers` and atomically queues a `MASTER` record into `export_queue`.
- **Voucher Creation**: `POST /api/vouchers` validates company-scoped ledgers, inserts into `vouchers` and `voucher_entries`, and atomically queues a `VOUCHER` record into `export_queue`.
- **Connector Integration**: `tally-web` does **not** call the PHP Customer Data API (`http://127.0.0.1:4200`) directly; both `tally-web` and the Customer Data API share the MySQL database (`export_queue` for outbound, `ledgers`/`vouchers` for inbound reverse sync).

---

## 4. Read-Only Connectivity Checks
- **PHP Customer Data API (`http://127.0.0.1:4200/health`)**: Responding (`401 Unauthorized` without `X-API-Key`, confirming auth enforcement).
- **TallyPrime (`127.0.0.1:9000`)**: `TALLY_PORT_9000=True` (listening).

---

## 5. Safe Next Step
Start `tally-web` (`node server.js` on `http://localhost:3000`) only when explicitly authorized for a controlled read-only health/DB check against `u588459601_tally`.

# Phase 11.43 — Customer Website Voucher & Ledger Source Workflow Audit Report

## 1. Website API & Source Files (`C:\Users\Balu\.gemini\antigravity\scratch\tally-web`)
- **Backend:** `server.js` (`GET/POST /api/ledgers`, `GET/POST /api/vouchers`, `DELETE /api/ledgers/:id`, `DELETE /api/vouchers/:id`).
- **Frontend:** `public/app.js`.
- **Queue Tests:** `tests/outboundQueue.test.js` (verifies atomic `ledgers` + `export_queue` and `vouchers` + `voucher_entries` + `export_queue` transactions).

## 2. Database Relationships & Root Cause of Missing Ledger
- `voucher_entries` stores `ledger_name` (`varchar(255)`), not a foreign key `ledger_id` to `ledgers.id`.
- Queue `#14` (`P11_34_VCH_1797417481961`) was seeded directly into `vouchers`, `voucher_entries`, and `export_queue` during Phase 11.34 testing (not via `tally-web/server.js`), which is why `Sundry Debtor A` does not exist in `ledgers` or as a `MASTER` in `export_queue`.

## 3. Recommended Minimal Workflow & Validation
1. Validate that every `ledgerName` in `POST /api/vouchers` exists in `ledgers` for `company_id` (or in TallyPrime) before inserting into `vouchers`, `voucher_entries`, and `export_queue`.
2. Queue `MASTER` records in `export_queue` before `VOUCHER` records, and acknowledge only after TallyPrime read-back.
3. **Safety:** Read-only audit; no website code, database, or queue state was modified.

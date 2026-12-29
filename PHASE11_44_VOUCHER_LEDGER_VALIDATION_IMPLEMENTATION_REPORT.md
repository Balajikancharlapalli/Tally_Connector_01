# Phase 11.44 — Website Voucher Ledger Validation & Atomic Queue Protection Report

## 1. Change Summary (`C:\Users\Balu\.gemini\antigravity\scratch\tally-web\server.js`)
- **Backup:** `C:\Users\Balu\.gemini\antigravity\scratch\tally-web\server.js.bak.phase11_44`
- **Fix:** Updated `POST /api/vouchers` ledger lookup from `SELECT id, name FROM ledgers WHERE id IN (?)` to `SELECT id, name FROM ledgers WHERE company_id = ? AND id IN (?)` (`[companyId, ledgerIds]`), preventing cross-company ledger references while preserving atomic transaction rollback (`conn.rollback()` + HTTP `400`).

## 2. Regression Results
- **`tally-web` (`node --test tests/outboundQueue.test.js`):** **5 passed, 0 failed, 0 skipped**.
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release --no-build`):** **60 passed, 0 failed, 10 skipped**.
- **Safety:** Existing queue records `#12` (`EXPORTED`), `#13` (`PENDING`), `#14` (`PENDING`) untouched; no Tally imports; `AutoSyncEnabled=false`.

# Phase 11.61.4 — Controlled Company Identity Reconciliation Report

## Verdict: `PASSED`

---

## 1. Preflight & Backup
- **Host / Database**: `srv465.hstgr.io` / `u588459601_tally` (`SELECT DATABASE()` confirmed, no credentials exposed).
- **TallyPrime (`127.0.0.1:9000`)**: `Balaji Softwaren Limited` / `c3dd2df8-0d65-4446-891b-f7cb248f13a9` (`TALLY_PRECHECK=OK`).
- **Pre-Migration Backup**: `C:\Users\Balu\.gemini\antigravity\brain\42c5584a-e57a-4131-b276-6b904b9dd364\scratch\phase11_61_4_company_reconciliation_backup.json` (contains `tally_companies` `1, 2`, `ledgers.id=6`, and 15-table inventory).

---

## 2. Controlled Transaction & Affected-Row Assertions
Executed inside a single transaction (`TX_COMMIT=OK`):
1. `UPDATE ledgers SET company_id = 1 WHERE id = ? AND company_id = ? AND name = ?` (`[6, 2, "FSS_TALLY_TO_WEB_20261217_P1"]`) -> `affectedRows = 1`
2. `UPDATE tally_companies SET company_guid = ?, company_name = ? WHERE id = ? AND company_guid = ?` (`["c3dd2df8-0d65-4446-891b-f7cb248f13a9", "Balaji Softwaren Limited", 1, "bf70a872-c53a-45a1-9a55-7d9b7b487fa7"]`) -> `affectedRows = 1`
3. `DELETE FROM tally_companies WHERE id = ? AND company_guid = ?` (`[2, "Balaji Softwaren Limited"]`) -> `affectedRows = 1`

---

## 3. Post-Migration Verification
- **`tally_companies`**: Single canonical row `id=1`, `company_guid="c3dd2df8-0d65-4446-891b-f7cb248f13a9"`, `company_name="Balaji Softwaren Limited"` (`id=2` removed).
- **`ledgers`**: `id=5` (`FSS_BIDI_LEDGER_20261217_P2`, `company_id=1`, `tally-web`) and `id=6` (`FSS_TALLY_TO_WEB_20261217_P1`, `company_id=1`, `TALLY`).
- **`vouchers`**: `id=3` (`company_id=1`, `FSS_BIDI_VCH_20261217_P1`) unchanged.
- **`export_queue`**: `id=1` (`MASTER`, `PENDING`, `ledger-5`) and `id=2` (`VOUCHER`, `PENDING`, `voucher-3`) remain `PENDING` and unchanged.
- **Safety**: `AutoSyncEnabled=False`; no Day Book opened.

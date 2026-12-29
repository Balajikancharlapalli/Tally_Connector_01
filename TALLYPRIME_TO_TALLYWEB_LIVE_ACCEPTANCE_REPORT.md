# TallyPrime -> FSS Connector -> TallyWeb Live Acceptance Report

## 1. Executive Summary
- **Final Verdict:** **PASS**
- **Test Company:** `Balaji Softwaren Limited` (TallyPrime `EDU`, `http://127.0.0.1:9000`)
- **Customer Data API:** `http://127.0.0.1:4100` (`FSS.CustomerData.API`)
- **Disposable MySQL:** `127.0.0.1:33062` (`fss-customer-test-mysql`, database `tallyweb_fss_integration_test`)

## 2. Files Changed & Backups
- **Modified:** `src/Cloud/FSS.CustomerData.API/src/app.js`
  - Updated `POST /v1/sync/push/masters` to read `l.parentGroup` (falling back to `l.parent`).
  - Updated `POST /v1/sync/push/vouchers` to accept C# `TallyVoucher` camelCase fields (`voucherDate`, `partyLedgerName`, `totalAmount`, `alterId`, `masterId`, `referenceNumber`, `ledgerEntries`), upsert `vouchers` with `source_system = 'TALLY'`, and replace `voucher_entries` for the upserted `voucher_id`.
- **Backup:** `src/Cloud/FSS.CustomerData.API/src/app.js.bak.phase5`
- **Unit Tests:** `npm test` in `src/Cloud/FSS.CustomerData.API` -> **5 passed, 0 failed**.

## 3. Inbound Architecture (Phase 5A)
1. **TallyPrime -> Connector:** `MasterExtractionService` / `VoucherExtractionService` extract `TallyLedger` and `TallyVoucher` records from `http://127.0.0.1:9000`.
2. **Connector -> Customer Data API:** `SyncOrchestrator` calls `CustomerDataApiClient.PushMastersAsync` (`POST /v1/sync/push/masters`) and `PushVouchersAsync` (`POST /v1/sync/push/vouchers`) with `X-API-Key` and `X-Tenant-Id`.
3. **Customer Data API -> MySQL:** Handlers wrap `tally_companies`, `ledgers`, `vouchers`, `voucher_entries`, and `sync_jobs` in a transaction, rolling back and returning `503` on database errors.

## 4. Live Acceptance Results (Phases 5B–5E)
### Phase 5B — Ledger Synchronization & Duplicate Prevention
- **Test Ledger:** `FSS_P5_LEDGER_20261214135615` (`Sundry Debtors`, opening balance `1500.00`), created in TallyPrime (`<CREATED>1</CREATED>`).
- **Result:** `POST /v1/sync/push/masters` returned `200` on initial push and `200` on duplicate push.
- **MySQL `ledgers`:** `COUNT(*) = 1`, `company_id = 1`, `tally_guid = guid-FSS_P5_LEDGER_20261214135615`, `parent_group = Sundry Debtors`, `opening_balance = 1500.0000`.

### Phase 5C — Voucher Synchronization & Duplicate Prevention
- **Test Voucher:** `FSS-P5-20261214135615` (`Payment`, date `2026-12-31`, `750.00`), created in TallyPrime (`<CREATED>1</CREATED>`).
- **Result:** `POST /v1/sync/push/vouchers` returned `200` on initial push and `200` on duplicate push.
- **MySQL `vouchers`:** `COUNT(*) = 1`, `voucher_type = Payment`, `party_ledger_name = FSS_P5_LEDGER_20261214135615`, `total_amount = 750.0000`, `source_system = TALLY`.
- **MySQL `voucher_entries`:** `COUNT(*) = 2` (`FSS_P5_LEDGER_20261214135615` `is_deemed_positive = 1` `750.0000`; `Cash` `is_deemed_positive = 0` `750.0000`).

### Phase 5D — Modification Synchronization
- Updated `FSS_P5_LEDGER_20261214135615` opening balance to `2500.00` -> MySQL `ledgers.opening_balance = 2500.0000` (`COUNT(*) = 1`).
- Updated `FSS-P5-20261214135615` narration to `Phase 5 modified voucher` (`alterId = 2`) -> MySQL `vouchers.narration = Phase 5 modified voucher`, `alter_id = 2` (`COUNT(*) = 1`).

### Phase 5E — Failure & Recovery
- Invalid payload (`{}`): `400`
- Invalid `X-API-Key`: `401`
- Unauthorized `X-Tenant-Id`: `403`
- API unavailable (`127.0.0.1:4199`): `ECONNREFUSED` (no false acknowledgement).

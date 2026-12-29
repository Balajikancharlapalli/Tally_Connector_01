# Phase 11.45 — Genuine Website-Originated Ledger and Voucher Acceptance Report

## 1. Objective & Environment
- **Objective**: Prove that `tally-web` (`POST /api/ledgers` and `POST /api/vouchers`) can create a ledger, reject invalid/nonexistent-ledger vouchers (HTTP 400 with zero partial writes), create a genuine balanced voucher, queue both in `export_queue`, and deliver both read-only through the PHP Customer Data API (`http://127.0.0.1:4200`) to the C# `CustomerDataApiClient`.
- **Database**: Disposable local MySQL `127.0.0.1:33062` (`tallyweb_fss_integration_test`).
- **Safety**: No Tally `IMPORT` XML submitted, no queue records acknowledged, `AutoSyncEnabled=false`, and existing queue records `#12` (`EXPORTED`), `#13` (`PENDING`), and `#14` (`PENDING`) left untouched.

## 2. Stage Results

### Stage 1 — Preflight
- `export_queue` counts before testing: `PENDING=2` (`#13`, `#14`), `PROCESSING=5`, `EXPORTED=7`.
- Verified `Sundry Debtors` group (`id=1`) in `account_groups` and existing ledger `FSS_P5_LEDGER_20261214135615` (`id=1`, `company_id=1`) in `ledgers`.

### Stage 2 — Website Ledger Creation (`POST /api/ledgers`)
- Created `P11_45_LEDGER_1797421603` (`group_id=1` / `Sundry Debtors`, `opening_balance=0`).
- Response: `{"id":14,"integrationId":"ledger-14","message":"Ledger created successfully."}`
- Queued in `export_queue` as `id=15`, `record_type=MASTER`, `status=PENDING`, `integration_id=ledger-14`.

### Stage 3 — Negative Voucher Validation (`POST /api/vouchers`)
- Submitted voucher `P11_45_BAD_1797421603` referencing nonexistent `ledger_id=99999999`.
- Response: **HTTP 400** `{"error": "One or more selected ledgers do not exist."}`.
- MySQL check: `SELECT COUNT(*) FROM vouchers WHERE voucher_number = 'P11_45_BAD_1797421603'` returned `0` (zero partial writes).

### Stage 4 — Genuine Balanced Voucher Creation (`POST /api/vouchers`)
- Submitted `P11_45_VCH_1797421603` (`Payment`, `2026-12-31`, Dr `150` `P11_45_LEDGER_1797421603` / `id=14`, Cr `150` `FSS_P5_LEDGER_20261214135615` / `id=1`).
- Response: `{"id":12,"integrationId":"voucher-12","message":"Voucher saved successfully."}`
- Queued in `export_queue` as `id=16`, `record_type=VOUCHER`, `status=PENDING`, `integration_id=voucher-12`.

### Stage 5 — C# `CustomerDataApiClient` Read-Only Pull (`http://127.0.0.1:4200`)
- Executed `PullMastersJsonAsync` and `PullVouchersJsonAsync` using `FSS_TEST_CONFIG_PATH` (`test_connector_config.json`):
  - **Masters**: Returned queue `id=15` (`integration_id="ledger-14"`, `name="P11_45_LEDGER_1797421603"`, `parent="Sundry Debtors"`, `openingBalance=0`, `openingType="Dr"`).
  - **Vouchers**: Returned queue `id=16` (`integration_id="voucher-12"`, `voucherNumber="P11_45_VCH_1797421603"`, `voucherType="Payment"`, `date="2026-12-31"`, `amount=150`, balanced `ledgerEntries`: `P11_45_LEDGER_1797421603` `isDeemedPositive: true` `150` and `FSS_P5_LEDGER_20261214135615` `isDeemedPositive: false` `150`), alongside untouched `#13` and `#14`.

## 3. Conclusion
Phase 11.45 **PASSED**. `tally-web` enforces company-scoped ledger validation on `POST /api/vouchers`, atomically queues valid `MASTER` and `VOUCHER` records, and delivers complete payloads through the PHP Customer Data API to the C# `CustomerDataApiClient`.

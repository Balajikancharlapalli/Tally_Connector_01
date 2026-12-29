# TallyWeb Voucher Import Fix Report

## 1. Root Cause
- **TallyPrime Error:** `Voucher date is missing for: 'Payment' voucher FSS-073919. Verify the data, resolve errors (if any) and retry Split.`
- **Reason:** `2026-12-14` is outside `Balaji Softwaren Limited`'s active financial period in TallyPrime, causing both the raw XML voucher (`20261214`) and `Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip` (`DateTime.Today`) to be rejected by TallyPrime.
- **Acknowledgement Rule:** `POST /v1/sync/acknowledge` must only be called with `EXPORTED` when TallyPrime confirms `<CREATED>1</CREATED>` (`ImportResult.ImportedCount == 1`); otherwise it must be acknowledged as `FAILED` with the TallyPrime error message.

## 2. Test Results
- `Customer Data API` (`npm.cmd test`): **5 passed, 0 failed, 0 skipped**.
- `Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip` (Retest): **FAIL** (`First voucher import failed: Voucher date is missing for: 'Payment' voucher FSS-074316. Verify the data, resolve errors (if any) and retry Split.`).

## 3. Final Verdict
**FAIL** — TallyPrime still rejects `2026-12-14` with `Voucher date is missing...`. Check `Balaji Softwaren Limited`'s Books Beginning From / Current Period in TallyPrime (`Alt+F2`).

# TallyPrime Voucher Date Root Cause Report

## 1. `VoucherImportService.cs` XML Verification
In `src/Tally/FSS.Tally.Discovery/VoucherImportService.cs:149-154`:
```xml
<TALLYMESSAGE xmlns:UDF="TallyUDF">
  <VOUCHER VCHTYPE="Payment" ACTION="Create">
    <DATE>20261214</DATE>
    <VOUCHERTYPENAME>Payment</VOUCHERTYPENAME>
    <VOUCHERNUMBER>FSS-074316</VOUCHERTYPENAME>
    <REFERENCE>REF-FSS-074316</REFERENCE>
```
- `<DATE>` is present in the correct `<VOUCHER>` child position and formatted as `yyyyMMdd` (`20261214`).
- `VOUCHERTYPENAME` is `Payment`, `SVCURRENTCOMPANY` is `Balaji Softwaren Limited`.

## 2. Actual TallyPrime Response & Educational Mode Verification
- **On `2026-12-14`:** TallyPrime (`EDU` Educational Mode) rejected the voucher because Educational Mode only permits voucher dates on the **1st, 2nd, or 31st** of a month.
- **On `2026-12-31` (`TW-EDU-20261214133136`):**
  - `GET /v1/sync/pull/vouchers` → `1` item
  - TallyPrime XML Import (`<DATE>20261231</DATE>`, `Balaji Softwaren Limited`) → **`<CREATED>1</CREATED>` (`EDU_TALLY_CREATED: True`)**
  - `POST /v1/sync/acknowledge` → `{"acknowledged":1,"status":"EXPORTED"}`
  - `tallyweb_fss_integration_test.export_queue` → `TW-EDU-20261214133136 | EXPORTED | 0`

## 3. Final Verdict
**PASS** — Confirmed that `VoucherImportService.cs` generates valid `yyyyMMdd` XML and TallyPrime Educational Mode (`EDU`) accepts `20261231` with `CREATED=1`.

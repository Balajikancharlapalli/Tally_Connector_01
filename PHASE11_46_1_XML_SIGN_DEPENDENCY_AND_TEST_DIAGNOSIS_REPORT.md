# Phase 11.46.1 — Voucher XML Sign Convention, Tally Dependency and Test Failure Diagnosis Report

## 1. Stage 1 — Voucher XML Sign Convention
- **Evidence**: `tests/Unit/Phase7VoucherImportTests.cs` (`VoucherImportService_BuildVoucherXml_SupportsAll12VoucherTypes`, lines 158–159) establishes that Tally XML expects:
  - `IsDeemedPositive = true` (Debit) -> **negative** `<AMOUNT>` (e.g. `-100`).
  - `IsDeemedPositive = false` (Credit) -> **positive** `<AMOUNT>` (e.g. `100`).
- **Root Cause**: `VoucherImportService.BuildVoucherXml` (`src/Tally/FSS.Tally.Discovery/VoucherImportService.cs`) previously emitted `<AMOUNT>{e.Amount}</AMOUNT>` verbatim. When `tally-web` / PHP Customer Data API supplies unsigned positive `amount: 150` with `isDeemedPositive: true`, the Debit entry was emitted as `<AMOUNT>150</AMOUNT>` instead of `<AMOUNT>-150</AMOUNT>`.
- **Fix Applied**: Normalized `signedAmount = e.IsDeemedPositive ? -Math.Abs(e.Amount) : Math.Abs(e.Amount)` in `VoucherImportService.BuildVoucherXml`.
- **Regression Test Added**: `VoucherImportService_BuildVoucherXml_NormalizesDebitNegativeAndCreditPositiveSigns` in `tests/Unit/Phase7VoucherImportTests.cs`.

### Before / After XML Preview (Queue #16 — `voucher-12`)
**Before**:
```xml
<ALLLEDGERENTRIES.LIST>
  <LEDGERNAME>P11_45_LEDGER_1797421603</LEDGERNAME>
  <ISDEEMEDPOSITIVE>Yes</ISDEEMEDPOSITIVE>
  <AMOUNT>150</AMOUNT>
</ALLLEDGERENTRIES.LIST>
<ALLLEDGERENTRIES.LIST>
  <LEDGERNAME>FSS_P5_LEDGER_20261214135615</LEDGERNAME>
  <ISDEEMEDPOSITIVE>No</ISDEEMEDPOSITIVE>
  <AMOUNT>150</AMOUNT>
</ALLLEDGERENTRIES.LIST>
```
**After**:
```xml
<ALLLEDGERENTRIES.LIST>
  <LEDGERNAME>P11_45_LEDGER_1797421603</LEDGERNAME>
  <ISDEEMEDPOSITIVE>Yes</ISDEEMEDPOSITIVE>
  <AMOUNT>-150</AMOUNT>
</ALLLEDGERENTRIES.LIST>
<ALLLEDGERENTRIES.LIST>
  <LEDGERNAME>FSS_P5_LEDGER_20261214135615</LEDGERNAME>
  <ISDEEMEDPOSITIVE>No</ISDEEMEDPOSITIVE>
  <AMOUNT>150</AMOUNT>
</ALLLEDGERENTRIES.LIST>
```

---

## 2. Stage 2 — Tally Dependency Verification (`127.0.0.1:9000`, `Balaji Softwaren Limited`)
- `P11_45_LEDGER_1797421603`: `EXISTS=False` (not yet imported).
- `FSS_P5_LEDGER_20261214135615` (`List of Ledgers` collection): timed out at 20s (`HttpClient.Timeout`).
- `Sundry Debtors` (`List of Groups` collection): timed out at 20s (`HttpClient.Timeout`).
- **Classifications**:
  - **Queue #15 (`MASTER`, `ledger-14`)**: `NEEDS_DEPENDENCY` (parent group `Sundry Debtors` could not be confirmed due to TallyPrime 20s timeout).
  - **Queue #16 (`VOUCHER`, `voucher-12`)**: `NEEDS_MASTER` (depends on `P11_45_LEDGER_1797421603` from `#15`, and `FSS_P5_LEDGER_20261214135615` timed out).

---

## 3. Stage 3 — `.NET` Release Test Diagnosis
- **Root Cause**: Running `dotnet test -c Release --no-build` inside the sandbox exited with code 1 without output due to sandboxed MSBuild/NuGet restrictions.
- **Final Result** (`dotnet test -c Release --verbosity minimal` outside sandbox):
  - **Passed: 61, Failed: 0, Skipped: 10 (live Tally tests), Total: 71**.

---

## 4. Stage 4 — Final Safety Verification
- `export_queue`:
  - `#12`: `EXPORTED`
  - `#13`: `PENDING` (unchanged)
  - `#14`: `PENDING` (unchanged)
  - `#15`: `PENDING` (unchanged)
  - `#16`: `PENDING` (unchanged)
- `AutoSyncEnabled=False`; no Tally `IMPORT` XML submitted; no queue acknowledgements occurred.

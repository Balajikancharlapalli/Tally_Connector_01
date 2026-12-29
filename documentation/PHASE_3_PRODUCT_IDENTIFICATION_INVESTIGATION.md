# Phase 3 – Product Identification Feasibility Investigation

**Project:** FSS Tally Connector  
**Version:** 1.0.0-PROD  
**Date:** 2026-12-04  

## 1. Existing Implementation Analysis
- `TallyPrimeAdapter` and `TallyErp9Adapter` both implement `ITallyAdapter` independently.
- `TallyConnectionManager.ConnectAsync()` sends `TdlDefinitions.BuildVersionProbeRequest()` (`FSS_ProductInfo`) and inspects the XML response for `"TALLYPRIME"` or `"ERP 9"`.
- When neither is found in a valid `<ENVELOPE>` response, `TallyConnectionManager` transitions to `ConnectedUnknownProduct` with `DetectedProduct = TallyVersion.Unknown` and `_activeAdapter = null`.

## 2. Identification Methods Investigated
1. **Built-in `LicenseInfo` Export:** Returns license metadata (`SERIALNUMBER`, `ACCOUNTID`, etc.) without a reliable `"TallyPrime"` or `"Tally.ERP 9"` product-name tag.
2. **Inline `<DESC><TDL>` `FSS_ProductInfo` (`$$SysInfo:ProductName`, `$$SysInfo:Version`):** With `<TYPE>Data</TYPE>` and `<TYPE>String</TYPE>` + `<XMLTAG>`, TallyPrime returned `HTTP 200 OK` with `<ENVELOPE></ENVELOPE>`.
3. **`<TALLYREQUEST>Export Data</TALLYREQUEST>` with `<REQUESTDATA><TDL>`:** Returned `<LINEERROR>Could not find Report 'FSS_SysInfoTest'!</LINEERROR>`.

## 3. Feasibility Conclusion
- **Automatic XML/TDL Product Detection:** Currently **inconclusive** on this TallyPrime build; relying on `HTTP 200`, port `9000`, or company names would be unsafe.
- **Recommended Fallback:** **Explicit user-confirmed product selection** (`SelectedProduct`), kept strictly separate from `DetectedProduct` (`Unknown`).

## 4. Recommended Architecture & Safeguards
- Keep `DetectedProduct` (`TallyVersion.Unknown`) separate from `SelectedProduct` (`TallyPrime` / `TallyERP9`).
- Never silently assume or switch adapters when `State == ConnectedUnknownProduct`.
- Require explicit user confirmation in the Desktop UI / configuration before instantiating `TallyPrimeAdapter` or `TallyErp9Adapter` for product-specific operations.
- Disable product-specific extraction/sync operations and return `TALLY_OPERATION_UNSUPPORTED` when `SelectedProduct` is not confirmed.

## 5. Remaining Risks & Acceptance Criteria
- **Risk:** User selects the wrong product (`TallyERP9` for a `TallyPrime` instance or vice versa). Mitigation: validate adapter responses and surface `LINEERROR` / schema mismatches clearly.
- **Acceptance Criteria:** `ConnectedUnknownProduct` remains the verified connection state when auto-detection is inconclusive, and `Balaji Softwaren Limited` company discovery works read-only.

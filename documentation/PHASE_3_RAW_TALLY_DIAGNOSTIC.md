# Phase 3 Raw Tally Diagnostic Report

**Date:** 2026-12-04  
**Endpoint:** `http://127.0.0.1:9000`  

## 1. Observed Request & Response
- **Request:** Custom TDL `Export` (`<TYPE>Data</TYPE>`, `<ID>FSS_ProductInfo</ID>`) with `FSS_ProductName` (`$$SysInfo:ProductName`) and `FSS_ProductVersion` (`$$SysInfo:Version`).
- **Actual Response:** `HTTP 200 OK` with `<ENVELOPE></ENVELOPE>` (empty body).

## 2. Root Cause of Empty Response
In Tally's inline XML TDL, `<FIELD>` definitions without `<USE>Name Field</USE>` (or `<XMLTAG>`) are not serialized into the XML output by Tally's XML exporter, resulting in an empty `<ENVELOPE></ENVELOPE>` despite `HTTP 200 OK`.

## 3. Phase 2 vs Phase 3 Comparison
- **Phase 2 (`Live_TallyPrime_ConnectionAndCompanyDiscovery`):** Only asserted `info.IsConnected == true`, not `info.Version == TallyVersion.TallyPrime`.
- **Phase 3 (`TallyConnectionManager.ConnectAsync`):** Requires positive product identification (`TallyPrime` or `Tally.ERP 9`) and transitions to `Faulted` (`TALLY_VERSION_DETECTION_FAILED`) when the response does not identify the product.

## 4. Proposed Correction
Add `<USE>Name Field</USE>` and `<XMLTAG>` to `FSS_ProductName` and `FSS_ProductVersion` in `TdlDefinitions.BuildVersionProbeRequest()`, then verify the raw XML output using `Live_Phase3_Diagnostic_RawVersionProbe`.

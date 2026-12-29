# Phase 3 Product Identification Investigation

**Date:** 2026-12-04  
**Endpoint:** `http://127.0.0.1:9000`  

## 1. Observed Probe Matrix Results
Executed `Live_Phase3_Diagnostic_ProbeMatrix` against live TallyPrime (`127.0.0.1:9000`):

- **A (`A_CompanyCollection` — `<TALLYREQUEST>Export</TALLYREQUEST><TYPE>Collection</TYPE><ID>FSS_CompanyList</ID>`):**
  - `HTTP 200 OK`
  - Returned `<ENVELOPE><HEADER><VERSION>1</VERSION><STATUS>1</STATUS></HEADER><BODY><DESC><CMPINFO>...</CMPINFO></DESC></BODY></ENVELOPE>`
- **B (`B_ExportData_Const` — `<TALLYREQUEST>Export Data</TALLYREQUEST>` with `<REQUESTDATA><TDL>`):**
  - `HTTP 200 OK`
  - Returned `<RESPONSE><LINEERROR>Could not find Report 'FSS_ConstTest'!</LINEERROR></RESPONSE>`
- **C (`C_ExportData_SysInfo` — `<TALLYREQUEST>Export Data</TALLYREQUEST>` with `<REQUESTDATA><TDL>`):**
  - `HTTP 200 OK`
  - Returned `<RESPONSE><LINEERROR>Could not find Report 'FSS_SysInfoTest'!</LINEERROR></RESPONSE>`

## 2. Root Cause
1. `<TALLYREQUEST>Export Data</TALLYREQUEST>` does not load inline `<TDL>` from `<REQUESTDATA>`; inline `<TDL>` must be placed inside `<DESC><TDL><TDLMESSAGE>` with `<TALLYREQUEST>Export</TALLYREQUEST>`.
2. Even with `<TALLYREQUEST>Export</TALLYREQUEST><TYPE>Data</TYPE><ID>FSS_ProductInfo</ID>` inside `<DESC><TDL>`, TallyPrime returned `<ENVELOPE></ENVELOPE>` (no `$$SysInfo:ProductName` / `$$SysInfo:Version` output).

## 3. Recommended Architecture
- Keep **endpoint connectivity**, **product identification**, and **company discovery** strictly separated.
- Add `TallyConnectionState.ConnectedUnknownProduct` so `TallyConnectionManager` can report a valid Tally XML connection when `<ENVELOPE><HEADER><STATUS>1</STATUS></HEADER>` is received, while preserving `DetectedProduct = TallyVersion.Unknown` (never guessing `TallyPrime` or `TallyERP9`).

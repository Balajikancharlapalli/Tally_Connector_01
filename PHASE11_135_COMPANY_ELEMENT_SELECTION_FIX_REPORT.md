# Phase 11.135 — Fix Tally COMPANY Element Selection

**Verdict:** `COMPANY_ELEMENT_FIX_PASSED`

## 1. Changes Made

- **`src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs` (`ParseActiveCompanyFromXml`, line 34):**
  - Replaced `doc.Descendants("COMPANY").FirstOrDefault()` with `doc.Descendants("COLLECTION").Elements("COMPANY").FirstOrDefault()` so `<CMPINFO><COMPANY>0</COMPANY></CMPINFO>` is skipped and the active `<DATA><COLLECTION><COMPANY ...>` element is selected.
  - Retained `NAME` child-element parsing, `NAME` attribute fallback, `GUID` extraction, and fail-closed `COMPANY_MISMATCH` behavior.

## 2. Build & Test Results

- **`FSS.Connector.Service.csproj` Release Build:** `0 Error(s)`.
- **Full `.NET` Release Test Suite (`FSS.Connector.Tests.dll`):** `85` passed, `0` failed, `10` skipped (pre-existing live Tally tests), `95` total.

## 3. Safety Confirmation

- Source-only change; no service publish/install, `BOOTSTRAP_ONLY`, `SYNC_NOW`, `ProgramData`, Tally, or database changes occurred.

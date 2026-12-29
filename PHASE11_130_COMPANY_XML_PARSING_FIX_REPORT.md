# Phase 11.130 — Fix Active Company XML Attribute Parsing

**Verdict:** `COMPANY_XML_FIX_PASSED`

## 1. Changes Made

- **`src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs` (`GetActiveCompanyAsync` & `ParseActiveCompanyFromXml`, lines 28–38):**
  - Reads `comp?.Element("NAME")?.Value?.Trim()` first.
  - Falls back to `comp?.Attribute("NAME")?.Value?.Trim() ?? string.Empty` when the `NAME` child element is absent or blank.
  - Preserves fail-closed `COMPANY_MISMATCH` behavior when both are missing/blank or when a different company is active.

## 2. Build & Test Results

- **`FSS.Connector.Service.csproj` Release Build:** `0 Error(s)`.
- **Full `.NET` Release Test Suite (`FSS.Connector.Tests.dll`):** `85` passed, `0` failed, `10` skipped (pre-existing live Tally tests), `95` total.

## 3. Safety Confirmation

- Source-only change; no service installation, `BOOTSTRAP_ONLY`, `SYNC_NOW`, `ProgramData`, Tally, or database changes occurred.

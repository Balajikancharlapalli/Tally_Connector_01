# Phase 11.129 — Diagnose Active Tally Company Mismatch (READ-ONLY)

**Verdict:** `ACTIVE_COMPANY_MATCH`

## 1. Direct TallyPrime XML Query (`http://127.0.0.1:9000`)

- **Active Company Name:** `Balaji Softwaren Limited`
- **Active Company GUID:** `c3dd2df8-0d65-4446-891b-f7cb248f13a9`
- **Configured `SelectedCompany`:** `Balaji Softwaren Limited` (exact match).

## 2. Root Cause of `COMPANY_MISMATCH`

In `src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs` (`GetActiveCompanyAsync`, lines 18–31):
- `var name = comp?.Element("NAME")?.Value?.Trim() ?? string.Empty;` only checks the `<NAME>` child element and does not fall back to `comp?.Attribute("NAME")?.Value?.Trim()`. When Tally returns `<COMPANY NAME="Balaji Softwaren Limited">` as an attribute, `name` evaluates to `string.Empty`, triggering `COMPANY_MISMATCH`.

## 3. Safety Confirmation

- Strictly read-only audit. No source, `ProgramData`, service, Tally, or database changes were made.

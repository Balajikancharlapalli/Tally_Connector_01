# Phase 11.60.2 — Fix `PushMastersAsync` Company Name Contract Report

## 1. Files Changed
- `src/Infrastructure/API/CustomerDataApiClient.cs`: Added local validation in `PushMastersAsync` requiring a non-empty, non-whitespace `companyName` string property in the serialized JSON payload (throws `ArgumentException` locally before sending any HTTP request).
- `tests/Unit/Phase11_60_PushMastersTests.cs`: Added two unit tests:
  - `PushMastersAsync_MissingCompanyName_ThrowsArgumentExceptionLocally`
  - `PushMastersAsync_WithCompanyName_IncludesCompanyNameAndPreservesHeaders`

---

## 2. Before / After Request JSON Shape (Credentials Redacted)
- **Before**: `{"companyId":1,"ledgers":[...]}` (rejected by PHP with `400 VALIDATION_ERROR`).
- **After**: `{"companyId":1,"companyName":"<Active Tally Company>","ledgers":[...]}` (validated locally before sending).

---

## 3. Test Results (`dotnet test -c Release --verbosity minimal`)
- **Passed: 63, Failed: 0, Skipped: 10 (live Tally tests), Total: 73**.

---

## 4. Safety Confirmation
- No live Hostinger push executed; no database modifications; `export_queue` `#1` & `#2` untouched; `AutoSyncEnabled=False`.

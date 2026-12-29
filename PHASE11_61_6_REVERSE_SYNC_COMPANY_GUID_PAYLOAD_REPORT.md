# Phase 11.61.6 — C# Reverse-Sync Company GUID Payload Audit and Fix Report

## 1. Source of Tally Company GUID
- `TallyConnectionManager.DiscoverLoadedCompaniesAsync(cancellationToken)` returns `TallyCompanyInfo` records where `Identifier` holds the actual Tally company GUID (e.g., `c3dd2df8-0d65-4446-891b-f7cb248f13a9` for `Balaji Softwaren Limited`), never substituting `companyName`.

---

## 2. Files Changed & Payload Contract
- **`src/Synchronization/FSS.Sync.Engine/SyncOrchestrator.cs`**:
  - Both `PushMastersAsync` and `PushVouchersAsync` caller paths now resolve `companyGuid` from `_connectionManager.DiscoverLoadedCompaniesAsync(cancellationToken)` matching `companyName` and pass `new { companyName, companyGuid, bundle }` / `new { companyName, companyGuid, vouchers = vRes.Vouchers }`.
- **`src/Infrastructure/API/CustomerDataApiClient.cs`**:
  - Added shared `ValidateReverseSyncPayload(object payload)` called by both `PushMastersAsync` and `PushVouchersAsync`, rejecting missing/whitespace `companyName` or `companyGuid` locally with `ArgumentException` before any HTTP request.
- **`tests/Unit/Phase11_60_PushMastersTests.cs`**:
  - Added 5 unit tests covering missing `companyName`, missing `companyGuid`, and valid `companyName` + `companyGuid` + `X-API-Key` header preservation for both `PushMastersAsync` and `PushVouchersAsync`.

---

## 3. Test Results (`dotnet test -c Release --verbosity minimal`)
- **Passed: 66, Failed: 0, Skipped: 10 (live Tally tests), Total: 76**.

---

## 4. Safety Confirmation
- No live reverse-sync API calls executed; no Hostinger writes; `tally_companies` and `export_queue` `#1` & `#2` untouched; `AutoSyncEnabled=False`.

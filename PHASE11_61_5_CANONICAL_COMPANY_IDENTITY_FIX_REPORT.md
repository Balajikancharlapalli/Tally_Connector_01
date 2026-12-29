# Phase 11.61.5 — Canonical Company Identity Fix for Reverse Sync Report

## 1. Root Cause & Files Changed
- **`src/Cloud/FSS.CustomerData.PHP/index.php`**:
  - Previously, `POST /v1/sync/push/masters` and `POST /v1/sync/push/vouchers` substituted `$companyName` for `companyGuid` and ran `INSERT INTO tally_companies ... ON DUPLICATE KEY UPDATE`, which created duplicate company rows.
  - Added shared `resolveCanonicalCompanyId(PDO $pdo, array $body): int` used by both endpoints:
    1. Requires non-empty `companyGuid` (`400 COMPANY_GUID_REQUIRED` if missing; never falls back to `companyName`).
    2. Looks up `tally_companies` by exact `company_guid` (`400 UNKNOWN_COMPANY_GUID` if not found; never silently inserts a new company).
    3. Validates any supplied `companyId` / `X-Company-Id` against the resolved ID (`400 COMPANY_IDENTITY_MISMATCH` on mismatch).
- **`src/Infrastructure/API/CustomerDataApiClient.cs`**:
  - Added local `companyName` validation to `PushVouchersAsync` (matching `PushMastersAsync`).
- **`tests/Unit/Phase11_60_PushMastersTests.cs`**:
  - Added `PushVouchersAsync_MissingCompanyName_ThrowsArgumentExceptionLocally`.

---

## 2. Verification Results
- **PHP Syntax (`php -l /app/index.php`)**: `No syntax errors detected in /app/index.php`.
- **`.NET Release` (`dotnet test -c Release --verbosity minimal`)**: **Passed: 64, Failed: 0, Skipped: 10 (live Tally tests), Total: 74**.

---

## 3. Safety Confirmation
- No live reverse-sync API calls executed; no Hostinger database writes; `tally_companies` and `export_queue` `#1` & `#2` untouched; `AutoSyncEnabled=False`.

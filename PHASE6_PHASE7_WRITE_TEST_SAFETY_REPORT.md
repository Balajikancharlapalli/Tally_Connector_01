# Phase 6 & Phase 7 Write/Import Test Safety Report

## 1. Test Classification

| Test Name | Source File | Classification | Affected Records | Risk |
|---|---|---|---|---|
| `MasterImportService_SkipsExisting_AndImportsNew` | `Phase6MasterImportTests.cs` | READ-ONLY (Mocked) | None (in-memory mock) | Low |
| `MasterImportService_ReportConflict_AndValidationFailure` | `Phase6MasterImportTests.cs` | READ-ONLY (Mocked) | None (in-memory mock) | Low |
| `CloudApiClient_PullMastersAsync_MapsRecordsAndRejectsUnauthorized` | `Phase6MasterImportTests.cs` | READ-ONLY (Mocked) | None (in-memory mock) | Low |
| `Live_Phase6_ImportTestLedger_WithDuplicateSkip` | `Phase6MasterImportTests.cs` | **CREATES RECORDS** (Statically Skipped) | Ledgers in active Tally company | Medium (requires dedicated test company) |
| `VoucherImportService_ValidatesBalance_SkipsDuplicate_AndImportsNew` | `Phase7VoucherImportTests.cs` | READ-ONLY (Mocked) | None (in-memory mock) | Low |
| `CloudApiClient_PullVouchersAsync_MapsRecordsAndRejectsUnauthorized` | `Phase7VoucherImportTests.cs` | READ-ONLY (Mocked) | None (in-memory mock) | Low |
| `VoucherImportService_BuildVoucherXml_SupportsAll12VoucherTypes` | `Phase7VoucherImportTests.cs` | READ-ONLY (Mocked) | None (XML builder) | Low |
| `Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip` | `Phase7VoucherImportTests.cs` | **CREATES RECORDS** (Statically Skipped) | Payment vouchers in active Tally company | Medium (requires dedicated test company) |

## 2. Prerequisites & Safe Execution Order
1. Open a **dedicated, disposable Tally test company** (never a real customer company).
2. Remove `[Fact(Skip = ...)]` (or gate via `FSS_LIVE_TALLY_TEST=true`) only for the controlled test run.
3. Run `Live_Phase6_ImportTestLedger_WithDuplicateSkip` first, then `Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip`:
   ```powershell
   dotnet test tests\Unit\FSS.Connector.Tests.csproj -c Release --filter "FullyQualifiedName~Live_Phase6_ImportTestLedger_WithDuplicateSkip"
   dotnet test tests\Unit\FSS.Connector.Tests.csproj -c Release --filter "FullyQualifiedName~Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip"
   ```

# FSS Tally Connector v1.0.0 — Final Release Readiness Audit

## 1. Verified Capabilities & Evidence
- **FSS Platform API (`https://fssconnector.friendssoftwaresolutions.in`):**
  - Registration, automatic serial verification & activation (no admin approval), password setup, login, `/v1/sessions/me`, and Google Workspace SMTP verified.
- **Customer-Owned Data API (`src\Cloud\FSS.CustomerData.API` & `CustomerDataApiClient.cs`):**
  - Completely separate from FSS Platform API; credentials encrypted via Windows DPAPI; timing-safe `CUSTOMER_API_KEY` + `X-Tenant-Id` / `X-Company-Id` isolation.
  - Live bidirectional sync (`TallyPrime` `Balaji Softwaren Limited` ↔ `http://127.0.0.1:4100` ↔ `fss_customer_test` on `127.0.0.1:33062`) verified for masters, vouchers, stock items, duplicate prevention, `export_queue` acknowledgement, and `error_logs` failure logging.

## 2. Test Results
- **Cloud Platform API (`npm.cmd test`):** 31 passed, 0 failed, 0 skipped.
- **Disposable MySQL 8.4 Integration (`npm run test:mysql`):** 5 passed, 0 failed, 0 skipped.
- **Customer Data API (`npm.cmd test`):** 5 passed, 0 failed, 0 skipped (0 npm vulnerabilities).
- **.NET Release Suite (`dotnet test -c Release`):** 60 passed, 0 failed, 10 skipped (`Live_Phase*`).
- **Live Phase 6 & 7 (`Balaji Softwaren Limited`):** 2 passed (`Live_Phase6_ImportTestLedger_WithDuplicateSkip`, `Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip`).

## 3. Installer & Binary Verification
- **Installer:** `installer\output\FSS-Tally-Connector-Setup.exe` (`46,655,958 bytes`, SHA-256: `5E508ADD1C7CBF7E0EB216C412C4A9C636E092B62BB8E308B161EA50F874F91E`, self-contained `win-x64` + .NET 10 Desktop Runtime).
- **Compiled Assembly:** `publish\FSS.Connector.Desktop.dll` (`67,584 bytes`, SHA-256: `BA7C234F7AB546992194F1D311A710608E951D82FDE2017EB122D3DD1B6A18E5`).

## 4. Remaining Limitations
1. **Tally ERP 9 Live Acceptance:** Not tested against a live Tally ERP 9 instance (`Live_TallyErp9_ConnectionAndCompanyDiscovery` skipped; unit-tested only).
2. **Godown / Batch `inventory_allocations`:** Not tested live (unit-tested in `customerDb.test.js`).
3. **Clean Windows 11 VM QA:** Scenarios 2–10 in `CLEAN_VM_QA_REPORT.md` remain pending on a clean VM.
4. **Authenticode Signing:** `FSS-Tally-Connector-Setup.exe` is unsigned (`NotSigned`).
5. **Cloud Platform API `npm audit`:** 2 moderate vulnerabilities in `glob <=14.0.5` via `swagger-jsdoc` (static startup scan only; no non-breaking fix).

## 5. Final Verdict
**READY WITH LIMITATIONS**
*(Ready for controlled rollout; complete clean-VM QA, Tally ERP 9 live verification if required, and Customer Data API hosting when ready.)*

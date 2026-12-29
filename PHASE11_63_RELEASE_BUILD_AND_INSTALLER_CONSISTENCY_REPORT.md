# Phase 11.63 — Release Build and Installer Consistency Verification Report

## Final Release Verdict: `RELEASE_ARTIFACTS_VERIFIED_WITH_LIMITATIONS`

---

## 1. Stage 1 — Source & Fix Verification
- **Phase 11.46.1**: `VoucherImportService.BuildVoucherXml` sign normalization (`-Math.Abs(e.Amount)` for Debit, `Math.Abs(e.Amount)` for Credit) — **PRESENT**.
- **Phase 11.61.5**: PHP `resolveCanonicalCompanyId` in `src/Cloud/FSS.CustomerData.PHP/index.php` — **PRESENT**.
- **Phase 11.61.6**: `SyncOrchestrator.cs` & `CustomerDataApiClient.cs` `companyGuid` propagation and local validation — **PRESENT**.
- **Phase 11.61.9**: PHP `FOR UPDATE` source-ownership check & `409 VOUCHER_SOURCE_CONFLICT` — **PRESENT**.
- **Phase 11.61.13**: Tally `Auto Retain` numbering documented — **PRESENT**.

---

## 2. Stage 2 — Named-Pipe IPC Discrepancy Audit (`SyncBackgroundWorker.cs`)
- `STATUS` (line 177): **VERIFIED**
- `HISTORY` (line 183): **VERIFIED**
- `SYNC_NOW` (line 188): **VERIFIED**
- `DRY_RUN` (line 193): **VERIFIED**
- `PAUSE` & `RESUME`: **`NOT_IMPLEMENTED`** in `SyncBackgroundWorker.cs`.

---

## 3. Stage 3 & 4 — Fresh Release Build & Automated Tests
- **`dotnet test -c Release --verbosity minimal`** (without `--no-build`):
  - **Passed: 66, Failed: 0, Skipped: 10 (live Tally tests), Total: 76**.
- **PHP (`php -l /app/index.php` & `VoucherPushTest.php`)**: `No syntax errors detected`, **7/7** assertions passed.
- **`tally-web` (`node tests/outboundQueue.test.js`)**: **5 passed, 0 failed**.
- **`dotnet publish` (`-c Release -r win-x64 --self-contained false`)**:
  - `FSS.Connector.Desktop.exe`: `Size=162304` bytes, `SHA256=EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE`.
  - `FSS.Connector.Service.exe`: `Size=162304` bytes, `SHA256=4C4F20445AC799E5958365D84D3851517B508C563CD7E7950A846A88F0B34D8E`.

---

## 4. Stage 6 & 7 — Installer Compilation & Limitations
- `installer\FSS-Tally-Connector.iss` targets `x64compatible`, `net10.0-windows\win-x64\publish\*` (Desktop), and `net10.0\win-x64\publish\*` (Service).
- **Limitation**: `C:\Program Files (x86)\Inno Setup 6\ISCC.exe` was not found (`ISCC_NOT_FOUND`), so `FSS-Tally-Connector-Setup.exe` was not recompiled in this environment and remains **unsigned**.
- **Safety**: Installed binaries, `ProgramData` config, `FSSTallyConnectorService`, and `AutoSyncEnabled=False` were not modified.

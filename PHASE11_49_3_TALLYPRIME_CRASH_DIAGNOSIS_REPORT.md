# Phase 11.49.3 — TallyPrime Day Book Crash Diagnosis Report

## 1. Windows Event Viewer Evidence
- **Event ID 1000 (`Application Error`)** @ `12/16/2026 18:25:46`:
  - **Faulting application**: `C:\Program Files\TallyPrime\tally.exe` (version `1.1.7.2`, timestamp `0x6abe3b34`)
  - **Faulting module**: `tally.exe` (version `1.1.7.2`, timestamp `0x6abe3b34`)
  - **Exception code**: `0xc0000005` (Memory Access Violation)
  - **Fault offset**: `0x0000000000361157`
  - **Faulting process ID**: `0x3004`
  - **Report ID**: `55b74387-4765-473f-95fe-4e11de829c67`
- **Event ID 1001 (`Windows Error Reporting`)** @ `12/16/2026 18:25:51`:
  - `APPCRASH` (`tally.exe`, `1.1.7.2`, `c0000005`, offset `0000000000361157`).
  - WER Archive: `C:\ProgramData\Microsoft\Windows\WER\ReportArchive\AppCrash_tally.exe_e05aa6837652489b7781b76d888b625521d94_30ff8387_65264478-5d4f-4f92-920b-22db8d34dd52`.

---

## 2. TallyPrime Crash Dumps & Configuration (`C:\Program Files\TallyPrime\`)
- **Recent Crash Dumps**:
  - `tally1.dmp`: `351,443` bytes (`12/16/2026 5:23:11 PM`)
  - `tally2.dmp`: `361,513` bytes (`12/16/2026 6:12:17 PM`)
  - (Historical dumps `tally4.dmp`, `tally5.dmp`, `tally6.dmp` from `12/2/2026` also exist.)
- **`tally.ini`**:
  - `User TDL=Yes`, `TDL=#O:\MIX\Fss_Customer_Application\tally-integration\tdl\FssReportsSync.tdl` (commented out with `#`, so no active custom TDL is loaded).
  - `Client Server=Both`, `ServerPort=9000`, `EnableOptimizedReportsLoading=Yes`.

---

## 3. Probable Cause & Classification
- **Classification**: **TallyPrime application defect / internal memory access violation** (`tally.exe` `1.1.7.2` faulting inside `tally.exe` itself at offset `0x0000000000361157` with `0xc0000005`, with no active custom TDL loaded).
- **Confidence**: **High** that the crash is inside `tally.exe` `1.1.7.2` (not a third-party DLL or custom TDL). There is no evidence proving Voucher `#16` caused the crash; earlier dumps (`tally1.dmp` at 5:23 PM, `tally2.dmp` at 6:12 PM, and `12/2/2026` dumps) show recurring `tally.exe` crashes.

---

## 4. Safe Next Steps & Preserved Status
- **Preserved Status**:
  - Voucher `#16`: **`UNRESOLVED`**
  - Queue `#15` & `#16`: **`PENDING`** (unacknowledged)
  - `AutoSyncEnabled`: **`false`**
- **Next Steps**:
  1. Re-open TallyPrime (`Balaji Softwaren Limited`) and avoid `Day Book` if it reproduces `0xc0000005`, or test `Display More Reports -> Account Books -> Ledger -> P11_45_LEDGER_1797421603` (read-only) to inspect Voucher `#16` without opening Day Book.
  2. Consider updating TallyPrime from `1.1.7.2` or running TallyPrime's built-in **Rewrite / Repair** only after backing up the company folder.

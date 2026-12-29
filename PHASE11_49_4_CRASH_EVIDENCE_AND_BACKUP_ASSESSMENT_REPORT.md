# Phase 11.49.4 — TallyPrime Crash Evidence Preservation and Dump Analysis Report

## 1. Stage 1 — Crash Evidence
- **`C:\Program Files\TallyPrime\tally1.dmp`**:
  - Size: `351,443` bytes | Timestamp: `12/16/2026 17:23:11`
  - SHA-256: `E5574BC2167375AB098F89B81DEC273DA13C5BF38F539B43090BA2A03E165CA4`
- **`C:\Program Files\TallyPrime\tally2.dmp`**:
  - Size: `361,513` bytes | Timestamp: `12/16/2026 18:12:17`
  - SHA-256: `8FE405CA89602CBF9674F0C55C756A98ADEB2CD2B7C7B44A9FC18D25245D60FC`
- **WER Archive** (`C:\ProgramData\Microsoft\Windows\WER\ReportArchive\AppCrash_tally.exe_e05aa6837652489b7781b76d888b625521d94_30ff8387_65264478-5d4f-4f92-920b-22db8d34dd52`):
  - `Report.wer` (`89,748` bytes, `12/16/2026 6:25:51 PM`).
- **Dump Analysis**: `cdb.exe` and `windbg.exe` are not installed locally, so the exact failing function inside `tally.exe` (`0x0000000000361157`) cannot be resolved without public/private symbols.

---

## 2. Stage 2 — Company Data Backup Assessment
- **TallyPrime Process**: `TALLY_RUNNING=False` (fully closed).
- **Data Directory (`tally.ini` `Data=`)**: `C:\Users\Public\TallyPrime\data`
- **Size & File Count**: `145` files, `6,739,968` bytes (~6.43 MB).
- **Safe Backup Procedure** (awaiting explicit authorization):
  1. Confirm `tally.exe` is not running.
  2. Copy `C:\Users\Public\TallyPrime\data` to a timestamped backup folder (e.g. `C:\Users\Public\TallyPrime\data_backup_20261216`).
  3. Verify file count (`145`) and total bytes (`6,739,968`) match.

---

## 3. Stage 3 — TallyPrime Configuration
- **Executable**: `TallyPrime` (`Tally Solutions Pvt. Ltd.`), `FileVersion=1.1.7.2`, `ProductVersion=1.1.7.2`.
- **`tally.ini`**: `User TDL=Yes`, `TDL=#O:\MIX\Fss_Customer_Application\tally-integration\tdl\FssReportsSync.tdl` (commented out), `Client Server=Both`, `ServerPort=9000`, `EnableOptimizedReportsLoading=Yes`.

---

## 4. Preserved Status & Next Step
- Voucher `#16`: **`UNRESOLVED`** | Queue `#15` & `#16`: **`PENDING`** | `AutoSyncEnabled`: **`false`**.
- **Recommended Next Step**: Authorize creating the timestamped backup of `C:\Users\Public\TallyPrime\data` before any further TallyPrime UI or report testing.

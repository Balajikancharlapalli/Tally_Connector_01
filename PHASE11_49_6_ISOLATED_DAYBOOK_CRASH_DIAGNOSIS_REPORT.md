# Phase 11.49.6 — Isolated Company Copy and Day Book Crash Diagnosis Report

## 1. Stage 1 & 2 — Backup Verification & Isolated Test Copy
- **Verified Backup**: `C:\Users\Public\TallyPrime\data_backup_20261216` (`145` files, `6,739,968` bytes).
- **Isolated Test Copy**: `C:\Users\Public\TallyPrime\data_phase11_49_6_test` (`145` files, `6,739,968` bytes).
- **SHA-256 Verification**: `SHA256_MISMATCHES=0` (all 145 files match identically).

---

## 2. Stage 3 & 4 — Isolated TallyPrime Configuration & Controlled Test Status
- `tally.ini` (`C:\Program Files\TallyPrime\tally.ini`) was **not modified** and still points to `C:\Users\Public\TallyPrime\data`.
- `AutoSyncEnabled=False` and `tally.exe` is closed, so the connector service and desktop cannot write to the isolated copy.
- **Interactive UI Step Required**: Because opening **Day Book** in TallyPrime requires interactive UI navigation (and `tally.ini` was not modified to avoid touching production/default config):
  1. Launch **TallyPrime**.
  2. On **Select Company**, choose **Specify Path** and enter:
     `C:\Users\Public\TallyPrime\data_phase11_49_6_test`
  3. Open **Balaji Softwaren Limited** from that isolated path.
  4. Attempt to open **Day Book (`K`)** once.
  5. If it opens, press **`Esc`** without saving; if it crashes, note the time and report back.

---

## 3. Preserved Status
- Voucher `#16`: **`UNRESOLVED`** | Queue `#15` & `#16`: **`PENDING`** | `AutoSyncEnabled`: **`false`**.

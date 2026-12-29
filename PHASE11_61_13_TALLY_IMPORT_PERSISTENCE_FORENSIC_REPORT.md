# Phase 11.61.13 — Read-Only Forensic Diagnosis of Tally Voucher Import and Persistence

## Classification: `RETRIEVAL_FILTER_OR_PARSER_BUG` (caused by `NUMBERINGSTYLE=Auto Retain`)

---

## 1. Root Cause
- Querying TallyPrime (`127.0.0.1:9000`, `Balaji Softwaren Limited`) by `$MasterId = 24` (`VchByMasterId`) returned the exact voucher created in Phase 11.61.11:
  - `<GUID>`: `c3dd2df8-0d65-4446-891b-f7cb248f13a9-00000018`
  - `<DATE>`: `20261231`
  - `<VOUCHERTYPENAME>`: `Payment`
  - `<VOUCHERNUMBER>`: **`24`**
  - `<NUMBERINGSTYLE>`: **`Auto Retain`**
  - `<ALTERID>`: `24`
- Because TallyPrime's `Payment` voucher type uses `Auto Retain` numbering, TallyPrime replaced the imported `<VOUCHERNUMBER>FSS_TALLY_TO_WEB_VCH_20261218_P1</VOUCHERNUMBER>` with `24` on `ACTION="Create"`.
- Consequently, `CheckRevVch` (`$VoucherNumber = "FSS_TALLY_TO_WEB_VCH_20261218_P1"`) and `Voucher Register` string search for `FSS_TALLY_TO_WEB_VCH_20261218_P1` both failed to match it.

---

## 2. Safety Verification
- Strictly read-only; no Tally writes, no reverse-sync calls, Hostinger `u588459601_tally` (`vouchers.id=3`, `ledgers.id=5,6`, `export_queue` `#1` & `#2`) unchanged, `AutoSyncEnabled=False`, no Day Book opened.

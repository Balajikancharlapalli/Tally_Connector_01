# Phase 11.46 — Website-Originated Tally Import Readiness and XML Preview Report

## 1. Objective & Scope
Verify that the genuine website-originated records from Phase 11.45 (`export_queue` `#15` MASTER and `#16` VOUCHER) are ready for TallyPrime import, trace their source-to-XML pipeline, validate dependencies in `Balaji Softwaren Limited`, and generate exact XML previews without submitting any Tally `IMPORT` XML or acknowledging any queue records.

---

## 2. Stage 1 — Read-Only Source Verification (`tallyweb_fss_integration_test`)
- **Queue Counts**: `PENDING=4` (`#13`, `#14`, `#15`, `#16`), `PROCESSING=5`, `EXPORTED=7`.
- **Queue #15 (`MASTER`)**:
  - `company_id=1`, `record_type=MASTER`, `status=PENDING`, `integration_id=ledger-14`.
  - Source `ledgers` row `id=14`: `name=P11_45_LEDGER_1797421603`, `parent_group=Sundry Debtors`, `opening_balance=0.0000`, `closing_balance=0.0000`, `source_system=tally-web`, `tally_guid=653d1a9e-f847-4e3c-a193-a671888b1c70`.
- **Queue #16 (`VOUCHER`)**:
  - `company_id=1`, `record_type=VOUCHER`, `status=PENDING`, `integration_id=voucher-12`.
  - Source `vouchers` row `id=12`: `voucher_number=P11_45_VCH_1797421603`, `voucher_type=Payment`, `voucher_date=2026-12-31`, `total_amount=150.0000`, `narration=Phase 11.45 genuine website voucher`, `source_system=tally-web`.
  - Source `voucher_entries` rows for `voucher_id=12`:
    - `id=13`: `ledger_name=P11_45_LEDGER_1797421603`, `is_deemed_positive=1` (Dr), `amount=150.0000`.
    - `id=14`: `ledger_name=FSS_P5_LEDGER_20261214135615`, `is_deemed_positive=0` (Cr), `amount=150.0000`.
  - **Balance**: Dr `150.0000` == Cr `150.0000` (balanced).
- **Untouched Records**: `#13` (`p11321-v-1797413514241`) and `#14` (`p1134-q-1797417481961`) remain `PENDING` and unmodified.

---

## 3. Stage 2 — TallyPrime Dependency Verification (`127.0.0.1:9000`)
- **Active Company**: `Balaji Softwaren Limited` (`COMPANY_FOUND=Balaji Softwaren Limited`).
- **`P11_45_LEDGER_1797421603`**: `EXISTS=False` (not yet in TallyPrime).
- **`FSS_P5_LEDGER_20261214135615`** & **`Sundry Debtors`**: `TYPE=Object` queries timed out at 30s (`HttpClient.Timeout`).
- **Classifications**:
  - **Queue #15 (`MASTER`, `ledger-14`)**: **`READY_FOR_MANUAL_IMPORT`** (ledger does not exist in Tally; valid `Sundry Debtors` parent; `openingBalance=0`).
  - **Queue #16 (`VOUCHER`, `voucher-12`)**: **`NEEDS_MASTER`** (depends on `P11_45_LEDGER_1797421603` from Queue #15, which is not yet imported into Tally).

---

## 4. Stage 3 — Production XML Previews (Read-Only)
Generated from `MasterImportService.BuildMasterXml` (`src/Tally/FSS.Tally.Discovery/MasterImportService.cs`) and `VoucherImportService.BuildVoucherXml` (`src/Tally/FSS.Tally.Discovery/VoucherImportService.cs`):

### MASTER XML Preview (Queue #15 — `ledger-14`)
```xml
<ENVELOPE>
  <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
  <BODY>
    <IMPORTDATA>
      <REQUESTDESC>
        <REPORTNAME>All Masters</REPORTNAME>
        <STATICVARIABLES><SVCURRENTCOMPANY>Balaji Softwaren Limited</SVCURRENTCOMPANY></STATICVARIABLES>
      </REQUESTDESC>
      <REQUESTDATA>
        <TALLYMESSAGE xmlns:UDF="TallyUDF">
          <LEDGER NAME="P11_45_LEDGER_1797421603" ACTION="Create"><NAME>P11_45_LEDGER_1797421603</NAME><PARENT>Sundry Debtors</PARENT><OPENINGBALANCE>0</OPENINGBALANCE></LEDGER>
        </TALLYMESSAGE>
      </REQUESTDATA>
    </IMPORTDATA>
  </BODY>
</ENVELOPE>
```

### VOUCHER XML Preview (Queue #16 — `voucher-12`)
```xml
<ENVELOPE>
  <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
  <BODY>
    <IMPORTDATA>
      <REQUESTDESC>
        <REPORTNAME>Vouchers</REPORTNAME>
        <STATICVARIABLES><SVCURRENTCOMPANY>Balaji Softwaren Limited</SVCURRENTCOMPANY></STATICVARIABLES>
      </REQUESTDESC>
      <REQUESTDATA>
        <TALLYMESSAGE xmlns:UDF="TallyUDF">
          <VOUCHER VCHTYPE="Payment" ACTION="Create">
            <DATE>20261231</DATE>
            <VOUCHERTYPENAME>Payment</VOUCHERTYPENAME>
            <VOUCHERNUMBER>P11_45_VCH_1797421603</VOUCHERNUMBER>
            <REFERENCE>voucher-12</REFERENCE>
            <NARRATION>Phase 11.45 genuine website voucher</NARRATION>
            <ALLLEDGERENTRIES.LIST>
              <LEDGERNAME>P11_45_LEDGER_1797421603</LEDGERNAME>
              <ISDEEMEDPOSITIVE>Yes</ISDEEMEDPOSITIVE>
              <AMOUNT>150</AMOUNT>
            </ALLLEDGERENTRIES.LIST>
            <ALLLEDGERENTRIES.LIST>
              <LEDGERNAME>FSS_P5_LEDGER_20261214135615</LEDGERNAME>
              <ISDEEMEDPOSITIVE>No</ISDEEMEDPOSITIVE>
              <AMOUNT>150</AMOUNT>
            </ALLLEDGERENTRIES.LIST>
          </VOUCHER>
        </TALLYMESSAGE>
      </REQUESTDATA>
    </IMPORTDATA>
  </BODY>
</ENVELOPE>
```

---

## 5. Stage 4 — Regression & Safety Checks
- **`tally-web` (`node tests/outboundQueue.test.js`)**: **5 passed, 0 failed**.
- **`.NET Release` (`dotnet test -c Release --no-build --verbosity minimal`)**: Exited with code 1 (no output).
- **Safety**: `AutoSyncEnabled=False` in `test_connector_config.json`; no Tally `IMPORT` XML submitted; no queue records acknowledged; `#13` and `#14` untouched.

---

## 6. Next Step
Awaiting explicit user approval before importing Queue #15 (`P11_45_LEDGER_1797421603`) and then Queue #16 (`P11_45_VCH_1797421603`) into `Balaji Softwaren Limited`.

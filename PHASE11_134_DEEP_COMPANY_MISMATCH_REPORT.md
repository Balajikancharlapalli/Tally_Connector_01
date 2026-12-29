# Phase 11.134 — Deep Company Mismatch Diagnosis (READ-ONLY)

**Verdict:** `ROOT_CAUSE_IDENTIFIED`

## 1. Actual TallyPrime XML Structure (`http://127.0.0.1:9000`)

```xml
<ENVELOPE>
  <HEADER><VERSION>1</VERSION><STATUS>1</STATUS></HEADER>
  <BODY>
    <DESC>
      <CMPINFO>
        <COMPANY>0</COMPANY>
        ...
      </CMPINFO>
    </DESC>
    <DATA>
      <COLLECTION>
        <COMPANY NAME="Balaji Softwaren Limited" RESERVEDNAME="">
          <NAME TYPE="String">Balaji Softwaren Limited</NAME>
          <GUID TYPE="String">c3dd2df8-0d65-4446-891b-f7cb248f13a9</GUID>
        </COMPANY>
      </COLLECTION>
    </DATA>
  </BODY>
</ENVELOPE>
```

## 2. Root Cause (`TallyXmlReverseSource.ParseActiveCompanyFromXml`)

In `src/Services/FSS.Connector.Service/TallyXmlReverseSource.cs` (`line 30`):
- `var comp = doc.Descendants("COMPANY").FirstOrDefault();`
- `doc.Descendants("COMPANY")` matches `<CMPINFO><COMPANY>0</COMPANY></CMPINFO>` **before** `<DATA><COLLECTION><COMPANY ...>`.
- `<COMPANY>0</COMPANY>` has no `<NAME>` child element and no `NAME` attribute, so `ParseActiveCompanyFromXml` returns `("", "")`, causing `BootstrapOnlyAsync` to return `COMPANY_MISMATCH`.

## 3. Proposed Minimal Fix

Select from `DATA/COLLECTION/COMPANY` (e.g., `doc.Descendants("COLLECTION").Elements("COMPANY").FirstOrDefault()`), and add a regression test with `<CMPINFO><COMPANY>0</COMPANY></CMPINFO>` preceding `<DATA><COLLECTION><COMPANY ...>`.

## 4. Safety Confirmation

- Strictly read-only diagnosis. No source, installed binaries, `ProgramData`, `reverse_sync_checkpoint.json`, Tally, or database changes were made.

namespace FSS.Tally.TDL;

public static class TdlDefinitions
{
    public static string BuildCompanyListRequest() => """
        <ENVELOPE>
          <HEADER>
            <VERSION>1</VERSION>
            <TALLYREQUEST>Export</TALLYREQUEST>
            <TYPE>Collection</TYPE>
            <ID>FSS_CompanyList</ID>
          </HEADER>
          <BODY>
            <DESC>
              <TDL>
                <TDLMESSAGE>
                  <COLLECTION NAME="FSS_CompanyList" ISMODIFY="No">
                    <TYPE>Company</TYPE>
                    <FETCH>NAME, GUID, FORMALNAME, BOOKSFROM, STARTINGFROM, GSTIN, STATENAME, COUNTRYNAME, CURRENCYSYMBOL, ALTERID</FETCH>
                  </COLLECTION>
                </TDLMESSAGE>
              </TDL>
            </DESC>
          </BODY>
        </ENVELOPE>
        """;

    public static string BuildVersionProbeRequest() => """
        <ENVELOPE>
          <HEADER>
            <VERSION>1</VERSION>
            <TALLYREQUEST>Export</TALLYREQUEST>
            <TYPE>Data</TYPE>
            <ID>FSS_ProductInfo</ID>
          </HEADER>
          <BODY>
            <DESC>
              <STATICVARIABLES>
                <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
              </STATICVARIABLES>
              <TDL>
                <TDLMESSAGE>
                  <REPORT NAME="FSS_ProductInfo">
                    <FORMS>FSS_ProductInfoForm</FORMS>
                  </REPORT>
                  <FORM NAME="FSS_ProductInfoForm">
                    <PARTS>FSS_ProductInfoPart</PARTS>
                  </FORM>
                  <PART NAME="FSS_ProductInfoPart">
                    <LINES>FSS_ProductInfoLine</LINES>
                  </PART>
                  <LINE NAME="FSS_ProductInfoLine">
                    <FIELDS>FSS_ProductName, FSS_ProductVersion</FIELDS>
                  </LINE>
                  <FIELD NAME="FSS_ProductName">
                    <TYPE>String</TYPE>
                    <SET>$$SysInfo:ProductName</SET>
                    <XMLTAG>FSS_PRODUCTNAME</XMLTAG>
                  </FIELD>
                  <FIELD NAME="FSS_ProductVersion">
                    <TYPE>String</TYPE>
                    <SET>$$SysInfo:Version</SET>
                    <XMLTAG>FSS_PRODUCTVERSION</XMLTAG>
                  </FIELD>
                </TDLMESSAGE>
              </TDL>
            </DESC>
          </BODY>
        </ENVELOPE>
        """;

    public static string BuildMasterCollectionRequest(string companyName, string tallyType, string fetchFields)
    {
        var escapedCompany = System.Security.SecurityElement.Escape(companyName);
        var escapedType = System.Security.SecurityElement.Escape(tallyType);
        return $"""
            <ENVELOPE>
              <HEADER>
                <VERSION>1</VERSION>
                <TALLYREQUEST>Export</TALLYREQUEST>
                <TYPE>Collection</TYPE>
                <ID>FSS_{escapedType}List</ID>
              </HEADER>
              <BODY>
                <DESC>
                  <STATICVARIABLES>
                    <SVCURRENTCOMPANY>{escapedCompany}</SVCURRENTCOMPANY>
                    <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                  </STATICVARIABLES>
                  <TDL>
                    <TDLMESSAGE>
                      <COLLECTION NAME="FSS_{escapedType}List" ISMODIFY="No">
                        <TYPE>{escapedType}</TYPE>
                        <FETCH>{fetchFields}</FETCH>
                      </COLLECTION>
                    </TDLMESSAGE>
                  </TDL>
                </DESC>
              </BODY>
            </ENVELOPE>
            """;
    }

    public static string BuildVoucherCollectionRequest(string companyName, DateTime fromDate, DateTime toDate, string? voucherTypeFilter = null)
    {
        var escapedCompany = System.Security.SecurityElement.Escape(companyName);
        var filterXml = string.IsNullOrWhiteSpace(voucherTypeFilter) || string.Equals(voucherTypeFilter, "All", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : $"<FILTERS>FSS_VchTypeFilter</FILTERS>";
        var systemFormula = string.IsNullOrWhiteSpace(voucherTypeFilter) || string.Equals(voucherTypeFilter, "All", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : $"""<SYSTEM TYPE="Formulae" NAME="FSS_VchTypeFilter">$VoucherTypeName = "{System.Security.SecurityElement.Escape(voucherTypeFilter)}"</SYSTEM>""";

        return $"""
            <ENVELOPE>
              <HEADER>
                <VERSION>1</VERSION>
                <TALLYREQUEST>Export</TALLYREQUEST>
                <TYPE>Collection</TYPE>
                <ID>FSS_VoucherList</ID>
              </HEADER>
              <BODY>
                <DESC>
                  <STATICVARIABLES>
                    <SVCURRENTCOMPANY>{escapedCompany}</SVCURRENTCOMPANY>
                    <SVFROMDATE>{fromDate:yyyyMMdd}</SVFROMDATE>
                    <SVTODATE>{toDate:yyyyMMdd}</SVTODATE>
                    <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                  </STATICVARIABLES>
                  <TDL>
                    <TDLMESSAGE>
                      <COLLECTION NAME="FSS_VoucherList" ISMODIFY="No">
                        <TYPE>Voucher</TYPE>
                        <FETCH>GUID, MASTERID, ALTERID, VOUCHERNUMBER, VOUCHERTYPENAME, DATE, REFERENCE, PARTYLEDGERNAME, NARRATION, ISCANCELLED, ISOPTIONAL, ALLLEDGERENTRIES.LIST, ALLINVENTORYENTRIES.LIST</FETCH>
                        {filterXml}
                      </COLLECTION>
                      {systemFormula}
                    </TDLMESSAGE>
                  </TDL>
                </DESC>
              </BODY>
            </ENVELOPE>
            """;
    }
}

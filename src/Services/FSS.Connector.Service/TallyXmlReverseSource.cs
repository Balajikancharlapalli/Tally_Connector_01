using System.Text;
using System.Xml.Linq;
using FSS.Sync.Engine;

namespace FSS.Connector.Service;

public sealed class TallyXmlReverseSource : ITallyReverseSource
{
    private readonly HttpClient _httpClient;
    private readonly string _endpoint;

    public TallyXmlReverseSource(HttpClient? httpClient = null, string endpoint = "http://127.0.0.1:9000")
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _endpoint = endpoint;
    }

    public async Task<(string CompanyName, string CompanyGuid)> GetActiveCompanyAsync(CancellationToken ct = default)
    {
        const string xml = """
            <ENVELOPE>
              <HEADER><VERSION>1</VERSION><TALLYREQUEST>Export</TALLYREQUEST><TYPE>Collection</TYPE><ID>ActiveComp</ID></HEADER>
              <BODY><DESC><STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT></STATICVARIABLES>
              <TDL><TDLMESSAGE><COLLECTION NAME="ActiveComp"><TYPE>Company</TYPE><FETCH>NAME, GUID</FETCH></COLLECTION></TDLMESSAGE></TDL></DESC></BODY>
            </ENVELOPE>
            """;

        var doc = await PostXmlAsync(xml, ct);
        return ParseActiveCompanyFromXml(doc);
    }

    public static (string CompanyName, string CompanyGuid) ParseActiveCompanyFromXml(XDocument doc)
    {
        var comp = doc.Descendants("COLLECTION").Elements("COMPANY").FirstOrDefault();
        var elemName = comp?.Element("NAME")?.Value?.Trim();
        var name = !string.IsNullOrWhiteSpace(elemName)
            ? elemName
            : comp?.Attribute("NAME")?.Value?.Trim() ?? string.Empty;
        var guid = comp?.Element("GUID")?.Value?.Trim() ?? string.Empty;
        return (name, guid);
    }

    public async Task<long> GetMaxLedgerAlterIdAsync(string companyName, CancellationToken ct = default)
    {
        var xml = $"""
            <ENVELOPE>
              <HEADER><VERSION>1</VERSION><TALLYREQUEST>Export</TALLYREQUEST><TYPE>Collection</TYPE><ID>MaxLedgerAlter</ID></HEADER>
              <BODY><DESC><STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT><SVCURRENTCOMPANY>{System.Security.SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
              <TDL><TDLMESSAGE><COLLECTION NAME="MaxLedgerAlter"><TYPE>Ledger</TYPE><FETCH>ALTERID</FETCH></COLLECTION></TDLMESSAGE></TDL></DESC></BODY>
            </ENVELOPE>
            """;
        var doc = await PostXmlAsync(xml, ct);
        long max = 0;
        foreach (var el in doc.Descendants("LEDGER"))
        {
            if (long.TryParse(el.Element("ALTERID")?.Value?.Trim(), out var id) && id > max)
            {
                max = id;
            }
        }
        return max;
    }

    public async Task<long> GetMaxVoucherAlterIdAsync(string companyName, CancellationToken ct = default)
    {
        var xml = $"""
            <ENVELOPE>
              <HEADER><VERSION>1</VERSION><TALLYREQUEST>Export</TALLYREQUEST><TYPE>Collection</TYPE><ID>MaxVoucherAlter</ID></HEADER>
              <BODY><DESC><STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT><SVCURRENTCOMPANY>{System.Security.SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
              <TDL><TDLMESSAGE><COLLECTION NAME="MaxVoucherAlter"><TYPE>Voucher</TYPE><FETCH>ALTERID</FETCH></COLLECTION></TDLMESSAGE></TDL></DESC></BODY>
            </ENVELOPE>
            """;
        var doc = await PostXmlAsync(xml, ct);
        long max = 0;
        foreach (var el in doc.Descendants("VOUCHER"))
        {
            if (long.TryParse(el.Element("ALTERID")?.Value?.Trim(), out var id) && id > max)
            {
                max = id;
            }
        }
        return max;
    }

    public async Task<IReadOnlyList<ReverseLedgerCandidate>> GetChangedLedgersAsync(
        string companyName, long afterAlterId, CancellationToken ct = default)
    {
        var xml = $"""
            <ENVELOPE>
              <HEADER><VERSION>1</VERSION><TALLYREQUEST>Export</TALLYREQUEST><TYPE>Collection</TYPE><ID>ChangedLedgers</ID></HEADER>
              <BODY><DESC><STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT><SVCURRENTCOMPANY>{System.Security.SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
              <TDL><TDLMESSAGE>
                <COLLECTION NAME="ChangedLedgers">
                  <TYPE>Ledger</TYPE>
                  <FETCH>NAME, GUID, PARENT, OPENINGBALANCE, ALTERID</FETCH>
                  <FILTER>AfterAlterId</FILTER>
                </COLLECTION>
                <SYSTEM TYPE="Formulae" NAME="AfterAlterId">$AlterId &gt; {afterAlterId}</SYSTEM>
              </TDLMESSAGE></TDL></DESC></BODY>
            </ENVELOPE>
            """;

        var doc = await PostXmlAsync(xml, ct);
        var list = new List<ReverseLedgerCandidate>();
        foreach (var el in doc.Descendants("LEDGER"))
        {
            var name = el.Element("NAME")?.Value?.Trim() ?? el.Attribute("NAME")?.Value?.Trim();
            var guid = el.Element("GUID")?.Value?.Trim();
            var parent = el.Element("PARENT")?.Value?.Trim() ?? "Sundry Debtors";
            var obText = el.Element("OPENINGBALANCE")?.Value?.Trim();
            var alterText = el.Element("ALTERID")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(guid))
            {
                continue;
            }
            _ = decimal.TryParse(obText, out var ob);
            _ = long.TryParse(alterText, out var alterId);
            list.Add(new ReverseLedgerCandidate(name, guid, parent, ob, alterId));
        }
        return list;
    }

    public async Task<IReadOnlyList<ReverseVoucherCandidate>> GetChangedVouchersAsync(
        string companyName, long afterAlterId, CancellationToken ct = default)
    {
        var xml = $"""
            <ENVELOPE>
              <HEADER><VERSION>1</VERSION><TALLYREQUEST>Export</TALLYREQUEST><TYPE>Collection</TYPE><ID>ChangedVouchers</ID></HEADER>
              <BODY><DESC><STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT><SVCURRENTCOMPANY>{System.Security.SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
              <TDL><TDLMESSAGE>
                <COLLECTION NAME="ChangedVouchers">
                  <TYPE>Voucher</TYPE>
                  <FETCH>VOUCHERNUMBER, VOUCHERTYPENAME, DATE, GUID, ALTERID, PARTYLEDGERNAME, NARRATION, ALLLEDGERENTRIES.LIST</FETCH>
                  <FILTER>AfterAlterId</FILTER>
                </COLLECTION>
                <SYSTEM TYPE="Formulae" NAME="AfterAlterId">$AlterId &gt; {afterAlterId}</SYSTEM>
              </TDLMESSAGE></TDL></DESC></BODY>
            </ENVELOPE>
            """;

        var doc = await PostXmlAsync(xml, ct);
        return ParseVouchersFromXml(doc);
    }

    public static IReadOnlyList<ReverseVoucherCandidate> ParseVouchersFromXml(XDocument doc)
    {
        var list = new List<ReverseVoucherCandidate>();
        foreach (var el in doc.Descendants("VOUCHER"))
        {
            var vchNo = el.Element("VOUCHERNUMBER")?.Value?.Trim() ?? string.Empty;
            var vchType = el.Element("VOUCHERTYPENAME")?.Value?.Trim() ?? string.Empty;
            var date = el.Element("DATE")?.Value?.Trim() ?? string.Empty;
            var guid = el.Element("GUID")?.Value?.Trim();
            var alterText = el.Element("ALTERID")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(guid) || string.IsNullOrWhiteSpace(vchType) || string.IsNullOrWhiteSpace(date))
            {
                continue;
            }
            _ = long.TryParse(alterText, out var alterId);

            var entryNodes = el.Elements("ALLLEDGERENTRIES.LIST").Concat(el.Elements("LEDGERENTRIES.LIST")).ToList();
            if (entryNodes.Count == 0)
            {
                continue;
            }

            var entries = new List<object>();
            decimal debitTotal = 0m;
            bool malformed = false;

            foreach (var entryNode in entryNodes)
            {
                var ledgerName = entryNode.Element("LEDGERNAME")?.Value?.Trim();
                var amountText = entryNode.Element("AMOUNT")?.Value?.Trim();
                var deemedPosText = entryNode.Element("ISDEEMEDPOSITIVE")?.Value?.Trim();

                if (string.IsNullOrWhiteSpace(ledgerName) || !decimal.TryParse(amountText, out var rawAmount))
                {
                    malformed = true;
                    break;
                }

                var absAmount = Math.Abs(rawAmount);
                var isDebit = string.Equals(deemedPosText, "Yes", StringComparison.OrdinalIgnoreCase) || rawAmount < 0m;
                if (isDebit)
                {
                    debitTotal += absAmount;
                }

                entries.Add(new
                {
                    ledgerName,
                    amount = absAmount,
                    isDebit
                });
            }

            if (malformed || entries.Count == 0 || debitTotal <= 0m)
            {
                continue;
            }

            list.Add(new ReverseVoucherCandidate(vchNo, vchType, date, guid, debitTotal, alterId, entries));
        }
        return list;
    }

    private async Task<XDocument> PostXmlAsync(string xml, CancellationToken ct)
    {
        using var content = new StringContent(xml, Encoding.UTF8, "text/xml");
        using var resp = await _httpClient.PostAsync(_endpoint, content, ct);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadAsStringAsync(ct);
        return XDocument.Parse(body);
    }
}

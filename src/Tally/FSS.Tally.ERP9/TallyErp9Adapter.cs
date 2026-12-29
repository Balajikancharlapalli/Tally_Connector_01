using System.Security;
using FSS.Connector.Core.Interfaces;
using FSS.Connector.Core.Models;
using FSS.Tally.TDL;
using FSS.Tally.XML;

namespace FSS.Tally.ERP9;

/// <summary>
/// Independent Tally ERP 9 adapter with ERP 9-specific version detection and XML handling.
/// </summary>
public class TallyErp9Adapter : ITallyAdapter
{
    private readonly TallyXmlClient _xmlClient;
    private string _host = "localhost";
    private int _port = 9000;
    private string? _selectedCompany;

    public TallyVersion SupportedVersion => TallyVersion.TallyERP9;

    public TallyErp9Adapter(TallyXmlClient? xmlClient = null)
    {
        _xmlClient = xmlClient ?? new TallyXmlClient();
    }

    public async Task<bool> ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        _host = host;
        _port = port;
        return await TestConnectionAsync(cancellationToken);
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _selectedCompany = null;
        return Task.CompletedTask;
    }

    public TallyAdapterCapabilities GetCapabilities(string? detectedVersion = null) => new(
        ProductType: TallyVersion.TallyERP9,
        DetectedVersion: detectedVersion,
        XmlCommunication: CapabilitySupportStatus.ImplementedNotLiveTested,
        TdlSupport: CapabilitySupportStatus.ImplementedNotLiveTested,
        CompanyDiscovery: CapabilitySupportStatus.ImplementedNotLiveTested,
        MasterExport: CapabilitySupportStatus.Planned,
        VoucherExport: CapabilitySupportStatus.Planned,
        MasterImport: CapabilitySupportStatus.Planned,
        VoucherImport: CapabilitySupportStatus.Planned
    );

    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var resp = await _xmlClient.SendXmlAsync(_host, _port, TdlDefinitions.BuildVersionProbeRequest(), cancellationToken);
            return !string.IsNullOrWhiteSpace(resp) && resp.Contains("<ENVELOPE", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public async Task<TallyInstanceInfo> DetectVersionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var resp = await _xmlClient.SendXmlAsync(_host, _port, TdlDefinitions.BuildVersionProbeRequest(), cancellationToken);
            var isErp9 = resp.Contains("ERP 9", StringComparison.OrdinalIgnoreCase);
            var isPrime = resp.Contains("TallyPrime", StringComparison.OrdinalIgnoreCase);
            var version = isErp9 ? TallyVersion.TallyERP9 : (isPrime ? TallyVersion.TallyPrime : TallyVersion.Unknown);
            var product = isErp9 ? "Tally.ERP 9" : (isPrime ? "TallyPrime" : null);
            return new TallyInstanceInfo(_host, _port, version, product, null, true);
        }
        catch
        {
            return new TallyInstanceInfo(_host, _port, TallyVersion.Unknown, null, null, false);
        }
    }

    public async Task<IReadOnlyList<TallyCompany>> GetCompaniesAsync(CancellationToken cancellationToken = default)
    {
        var resp = await _xmlClient.SendXmlAsync(_host, _port, TdlDefinitions.BuildCompanyListRequest(), cancellationToken);
        return TallyXmlParser.ParseCompanies(resp);
    }

    public async Task<bool> SelectCompanyAsync(string companyName, CancellationToken cancellationToken = default)
    {
        var companies = await GetCompaniesAsync(cancellationToken);
        if (!companies.Any(c => string.Equals(c.Name, companyName, StringComparison.OrdinalIgnoreCase)))
            return false;

        _selectedCompany = companyName;
        return true;
    }

    public async Task<TallyMasterBundle> ExportMastersAsync(string companyName, long? fromAlterId = null, CancellationToken cancellationToken = default)
    {
        var escapedCompany = SecurityElement.Escape(companyName);
        var xml = $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Export Data</TALLYREQUEST></HEADER>
              <BODY>
                <EXPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>List of Accounts</REPORTNAME>
                    <STATICVARIABLES>
                      <SVCURRENTCOMPANY>{escapedCompany}</SVCURRENTCOMPANY>
                      <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                    </STATICVARIABLES>
                  </REQUESTDESC>
                </EXPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
        _ = await _xmlClient.SendXmlAsync(_host, _port, xml, cancellationToken);
        return new TallyMasterBundle([], [], [], []);
    }

    public async Task<IReadOnlyList<TallyVoucher>> ExportVouchersAsync(string companyName, DateTime fromDate, DateTime toDate, long? fromAlterId = null, CancellationToken cancellationToken = default)
    {
        var escapedCompany = SecurityElement.Escape(companyName);
        var xml = $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Export Data</TALLYREQUEST></HEADER>
              <BODY>
                <EXPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>Voucher Register</REPORTNAME>
                    <STATICVARIABLES>
                      <SVCURRENTCOMPANY>{escapedCompany}</SVCURRENTCOMPANY>
                      <SVFROMDATE>{fromDate:yyyyMMdd}</SVFROMDATE>
                      <SVTODATE>{toDate:yyyyMMdd}</SVTODATE>
                      <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                    </STATICVARIABLES>
                  </REQUESTDESC>
                </EXPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
        _ = await _xmlClient.SendXmlAsync(_host, _port, xml, cancellationToken);
        return [];
    }

    public async Task<TallyReportData> ExportReportsAsync(string companyName, string reportName, DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
        var escapedCompany = SecurityElement.Escape(companyName);
        var escapedReport = SecurityElement.Escape(reportName);
        var xml = $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Export Data</TALLYREQUEST></HEADER>
              <BODY>
                <EXPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>{escapedReport}</REPORTNAME>
                    <STATICVARIABLES>
                      <SVCURRENTCOMPANY>{escapedCompany}</SVCURRENTCOMPANY>
                      <SVFROMDATE>{fromDate:yyyyMMdd}</SVFROMDATE>
                      <SVTODATE>{toDate:yyyyMMdd}</SVTODATE>
                      <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                    </STATICVARIABLES>
                  </REQUESTDESC>
                </EXPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
        var raw = await _xmlClient.SendXmlAsync(_host, _port, xml, cancellationToken);
        return new TallyReportData(reportName, fromDate, toDate, raw, DateTime.UtcNow);
    }

    public async Task<ImportResult> ImportLedgerAsync(string companyName, TallyLedger ledger, CancellationToken cancellationToken = default)
    {
        var xml = $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
              <BODY>
                <IMPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>All Masters</REPORTNAME>
                    <STATICVARIABLES><SVCURRENTCOMPANY>{SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
                  </REQUESTDESC>
                  <REQUESTDATA>
                    <TALLYMESSAGE xmlns:UDF="TallyUDF">
                      <LEDGER NAME="{SecurityElement.Escape(ledger.Name)}" ACTION="Create">
                        <NAME>{SecurityElement.Escape(ledger.Name)}</NAME>
                        <PARENT>{SecurityElement.Escape(ledger.ParentGroup)}</PARENT>
                        <OPENINGBALANCE>{ledger.OpeningBalance}</OPENINGBALANCE>
                      </LEDGER>
                    </TALLYMESSAGE>
                  </REQUESTDATA>
                </IMPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
        var resp = await _xmlClient.SendXmlAsync(_host, _port, xml, cancellationToken);
        return await GetImportResultAsync(resp, cancellationToken);
    }

    public async Task<ImportResult> ImportStockItemAsync(string companyName, TallyStockItem stockItem, CancellationToken cancellationToken = default)
    {
        var xml = $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
              <BODY>
                <IMPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>All Masters</REPORTNAME>
                    <STATICVARIABLES><SVCURRENTCOMPANY>{SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
                  </REQUESTDESC>
                  <REQUESTDATA>
                    <TALLYMESSAGE xmlns:UDF="TallyUDF">
                      <STOCKITEM NAME="{SecurityElement.Escape(stockItem.Name)}" ACTION="Create">
                        <NAME>{SecurityElement.Escape(stockItem.Name)}</NAME>
                        <PARENT>{SecurityElement.Escape(stockItem.ParentGroup ?? "Primary")}</PARENT>
                        <BASEUNITS>{SecurityElement.Escape(stockItem.BaseUnit ?? "Nos")}</BASEUNITS>
                      </STOCKITEM>
                    </TALLYMESSAGE>
                  </REQUESTDATA>
                </IMPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
        var resp = await _xmlClient.SendXmlAsync(_host, _port, xml, cancellationToken);
        return await GetImportResultAsync(resp, cancellationToken);
    }

    public async Task<ImportResult> ImportVoucherAsync(string companyName, TallyVoucher voucher, CancellationToken cancellationToken = default)
    {
        var entriesXml = string.Join("\n", voucher.LedgerEntries.Select(e => $"""
            <ALLLEDGERENTRIES.LIST>
              <LEDGERNAME>{SecurityElement.Escape(e.LedgerName)}</LEDGERNAME>
              <ISDEEMEDPOSITIVE>{(e.IsDeemedPositive ? "Yes" : "No")}</ISDEEMEDPOSITIVE>
              <AMOUNT>{e.Amount}</AMOUNT>
            </ALLLEDGERENTRIES.LIST>
            """));

        var xml = $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
              <BODY>
                <IMPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>Vouchers</REPORTNAME>
                    <STATICVARIABLES><SVCURRENTCOMPANY>{SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
                  </REQUESTDESC>
                  <REQUESTDATA>
                    <TALLYMESSAGE xmlns:UDF="TallyUDF">
                      <VOUCHER VCHTYPE="{SecurityElement.Escape(voucher.VoucherType)}" ACTION="Create">
                        <DATE>{voucher.VoucherDate:yyyyMMdd}</DATE>
                        <VOUCHERTYPENAME>{SecurityElement.Escape(voucher.VoucherType)}</VOUCHERTYPENAME>
                        <VOUCHERNUMBER>{SecurityElement.Escape(voucher.VoucherNumber)}</VOUCHERNUMBER>
                        <NARRATION>{SecurityElement.Escape(voucher.Narration ?? string.Empty)}</NARRATION>
                        {entriesXml}
                      </VOUCHER>
                    </TALLYMESSAGE>
                  </REQUESTDATA>
                </IMPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
        var resp = await _xmlClient.SendXmlAsync(_host, _port, xml, cancellationToken);
        return await GetImportResultAsync(resp, cancellationToken);
    }

    public Task<ImportResult> GetImportResultAsync(string rawResponseXml, CancellationToken cancellationToken = default)
        => Task.FromResult(TallyXmlParser.ParseImportResult(rawResponseXml));
}

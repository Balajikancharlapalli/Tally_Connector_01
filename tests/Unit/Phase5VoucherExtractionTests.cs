using System.Net;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Tally.Discovery;
using FSS.Tally.XML;
using Xunit;
using Xunit.Abstractions;

namespace FSS.Connector.Tests;

public class Phase5VoucherExtractionTests
{
    private readonly ITestOutputHelper _output;

    public Phase5VoucherExtractionTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TallyVoucherXmlParser_ParsesVouchersLedgerInventoryCancelledAndDeduplicates()
    {
        var xml = """
            <ENVELOPE>
              <VOUCHER VCHTYPE="Sales">
                <GUID>vch-guid-1</GUID>
                <VOUCHERNUMBER>INV-001</VOUCHERNUMBER>
                <VOUCHERTYPENAME>Sales</VOUCHERTYPENAME>
                <DATE>20261201</DATE>
                <PARTYLEDGERNAME>Acme Customer</PARTYLEDGERNAME>
                <ISCANCELLED>No</ISCANCELLED>
                <ISOPTIONAL>No</ISOPTIONAL>
                <ALLLEDGERENTRIES.LIST>
                  <LEDGERNAME>Acme Customer</LEDGERNAME>
                  <ISDEEMEDPOSITIVE>Yes</ISDEEMEDPOSITIVE>
                  <AMOUNT>-1180.00</AMOUNT>
                </ALLLEDGERENTRIES.LIST>
                <ALLLEDGERENTRIES.LIST>
                  <LEDGERNAME>Sales Account</LEDGERNAME>
                  <ISDEEMEDPOSITIVE>No</ISDEEMEDPOSITIVE>
                  <AMOUNT>1180.00</AMOUNT>
                </ALLLEDGERENTRIES.LIST>
                <ALLINVENTORYENTRIES.LIST>
                  <STOCKITEMNAME>Laptop</STOCKITEMNAME>
                  <GODOWNNAME>Main</GODOWNNAME>
                  <ACTUALQTY>1</ACTUALQTY>
                  <BILLEDQTY>1</BILLEDQTY>
                  <RATE>1000</RATE>
                  <AMOUNT>1000</AMOUNT>
                </ALLINVENTORYENTRIES.LIST>
              </VOUCHER>
              <VOUCHER VCHTYPE="Sales">
                <GUID>vch-guid-1</GUID>
                <VOUCHERNUMBER>INV-001</VOUCHERNUMBER>
              </VOUCHER>
              <VOUCHER VCHTYPE="Journal">
                <GUID>vch-guid-2</GUID>
                <VOUCHERNUMBER>JRN-001</VOUCHERNUMBER>
                <VOUCHERTYPENAME>Journal</VOUCHERTYPENAME>
                <DATE>20261202</DATE>
                <ISCANCELLED>Yes</ISCANCELLED>
                <ISOPTIONAL>Yes</ISOPTIONAL>
              </VOUCHER>
            </ENVELOPE>
            """;

        var vouchers = TallyVoucherXmlParser.ParseVouchers(xml);
        Assert.Equal(2, vouchers.Count); // Deduplicated vch-guid-1
        Assert.Equal("INV-001", vouchers[0].VoucherNumber);
        Assert.Equal(2, vouchers[0].LedgerEntries.Count);
        Assert.Single(vouchers[0].InventoryEntries);
        Assert.Equal(1180.00m, vouchers[0].TotalAmount);
        Assert.True(vouchers[1].IsCancelled);
        Assert.True(vouchers[1].IsOptional);
    }

    [Fact]
    public void TallyVoucherXmlParser_EnforcesMaxRecords_AndHandlesLineError()
    {
        var xml = "<ENVELOPE><VOUCHER><GUID>g1</GUID><DATE>20261201</DATE><VOUCHERTYPENAME>Sales</VOUCHERTYPENAME></VOUCHER><VOUCHER><GUID>g2</GUID><DATE>20261202</DATE><VOUCHERTYPENAME>Sales</VOUCHERTYPENAME></VOUCHER></ENVELOPE>";
        var limited = TallyVoucherXmlParser.ParseVouchers(xml, maxRecords: 1);
        Assert.Single(limited);

        var ex = Assert.Throws<TallyAdapterException>(() =>
            TallyVoucherXmlParser.ParseVouchers("<RESPONSE><LINEERROR>Invalid date range</LINEERROR></RESPONSE>"));
        Assert.Equal(ErrorCodes.TallyApplicationError, ex.ErrorCode);
    }

    [Fact]
    public void TallyVoucherXmlParser_SkipsEmptyTemplateVoucher_AndRejectsInvalidDate()
    {
        var xmlWithTemplate = "<ENVELOPE><VOUCHER></VOUCHER><VOUCHER><GUID>g1</GUID><DATE>20261201</DATE><VOUCHERTYPENAME>Payment</VOUCHERTYPENAME><VOUCHERNUMBER>1</VOUCHERNUMBER></VOUCHER></ENVELOPE>";
        var parsed = TallyVoucherXmlParser.ParseVouchers(xmlWithTemplate);
        Assert.Single(parsed);
        Assert.Equal("Payment", parsed[0].VoucherType);

        var ex = Assert.Throws<TallyAdapterException>(() =>
            TallyVoucherXmlParser.ParseVouchers("<ENVELOPE><VOUCHER><GUID>g2</GUID><VOUCHERTYPENAME>Payment</VOUCHERTYPENAME></VOUCHER></ENVELOPE>"));
        Assert.Equal(ErrorCodes.InvalidXmlResponse, ex.ErrorCode);

        var exInvalidDate = Assert.Throws<TallyAdapterException>(() =>
            TallyVoucherXmlParser.ParseVouchers("<ENVELOPE><VOUCHER><GUID>g3</GUID><DATE>NOTADATE</DATE><VOUCHERTYPENAME>Payment</VOUCHERTYPENAME></VOUCHER></ENVELOPE>"));
        Assert.Equal(ErrorCodes.InvalidXmlResponse, exInvalidDate.ErrorCode);

        var noGuidWithMasterId = TallyVoucherXmlParser.ParseVouchers("<ENVELOPE><VOUCHER><MASTERID>99</MASTERID><DATE>20261201</DATE><VOUCHERTYPENAME>Receipt</VOUCHERTYPENAME></VOUCHER></ENVELOPE>");
        Assert.Single(noGuidWithMasterId);
        Assert.Equal(99, noGuidWithMasterId[0].MasterId);
    }

    [Fact]
    public async Task VoucherExtractionService_BlocksExtraction_WhenCompatibilityUnverified()
    {
        var client = new TallyXmlClient(new HttpClient(new MockHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<ENVELOPE><UNKNOWN>1</UNKNOWN></ENVELOPE>", Encoding.UTF8, "application/xml")
            }))));

        using var mgr = new TallyConnectionManager(client);
        await mgr.ConnectAsync("127.0.0.1", 9000);
        var extractor = new VoucherExtractionService(mgr, client);

        var res = await extractor.ExtractAsync(new VoucherExtractionRequest("Balaji Softwaren Limited", DateTime.Today.AddDays(-30), DateTime.Today));
        Assert.False(res.Success);
        Assert.Equal(ErrorCodes.TallyOperationUnsupported, res.ErrorCode);
    }

    private sealed class LivePhase5FactAttribute : FactAttribute
    {
        public LivePhase5FactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("FSS_LIVE_TALLY_PHASE5"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = "Set FSS_LIVE_TALLY_PHASE5=true to run Phase 5 live TallyPrime voucher extraction tests.";
            }
        }
    }

    [LivePhase5Fact]
    public async Task Live_Phase5_ExtractVouchers_FromTallyPrime()
    {
        using var mgr = new TallyConnectionManager();
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.True(status.State == TallyConnectionState.Connected || status.State == TallyConnectionState.ConnectedUnknownProduct);

        if (mgr.ActiveAdapter == null)
            await mgr.SelectProductAsync(TallyVersion.TallyPrime);

        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.True(companies.Count > 0, "No loaded company in TallyPrime.");

        var extractor = new VoucherExtractionService(mgr);
        var res = await extractor.ExtractAsync(new VoucherExtractionRequest(
            companies[0].Name, DateTime.Today.AddYears(-2), DateTime.Today, "All", 100));

        Assert.True(res.Success, $"Voucher extraction failed: [{res.ErrorCode}] {res.ErrorMessage}");
        _output.WriteLine($"Extracted {res.TotalRecords} voucher(s) from {companies[0].Name}");
        foreach (var v in res.Vouchers.Take(5))
        {
            Assert.True(v.VoucherDate > new DateTime(1900, 1, 1), $"Invalid VoucherDate for {v.VoucherNumber}");
            Assert.False(string.IsNullOrWhiteSpace(v.VoucherType), $"Missing VoucherType for {v.VoucherNumber}");
            _output.WriteLine($"  {v.VoucherType} #{v.VoucherNumber} | Date={v.VoucherDate:yyyy-MM-dd} | Total={v.TotalAmount}");
        }
    }
}

using System.Net;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Tally.Discovery;
using FSS.Tally.XML;
using Xunit;
using Xunit.Abstractions;

namespace FSS.Connector.Tests;

public class Phase7VoucherImportTests
{
    private readonly ITestOutputHelper _output;

    public Phase7VoucherImportTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task VoucherImportService_ValidatesBalance_SkipsDuplicate_AndImportsNew()
    {
        var client = new TallyXmlClient(new HttpClient(new MockHttpMessageHandler((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_ProductInfo")
                ? "<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME></ENVELOPE>"
                : body.Contains("FSS_VoucherList")
                    ? "<ENVELOPE><VOUCHER><GUID>g-1</GUID><VOUCHERTYPENAME>Payment</VOUCHERTYPENAME><VOUCHERNUMBER>1</VOUCHERNUMBER><DATE>20261201</DATE></VOUCHER></ENVELOPE>"
                    : "<RESPONSE><CREATED>1</CREATED><ALTERED>0</ALTERED><ERRORS>0</ERRORS><LASTVCHID>501</LASTVCHID></RESPONSE>";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        })));

        using var mgr = new TallyConnectionManager(client);
        await mgr.ConnectAsync("127.0.0.1", 9000);
        var importer = new VoucherImportService(mgr, null, client);

        var res = await importer.ImportAsync(new VoucherImportRequest("Acme", [
            new VoucherImportRecord("api-1", "Payment", "1", new DateTime(2026, 12, 1), LedgerEntries: [
                new TallyVoucherEntry("Cash", false, 500m, null),
                new TallyVoucherEntry("Expense", true, -500m, null)
            ]),
            new VoucherImportRecord("api-2", "Payment", "2", new DateTime(2026, 12, 2), LedgerEntries: [
                new TallyVoucherEntry("Cash", false, 250m, null),
                new TallyVoucherEntry("Expense", true, -250m, null)
            ]),
            new VoucherImportRecord("api-3", "Payment", "3", new DateTime(2026, 12, 2), LedgerEntries: [
                new TallyVoucherEntry("Cash", false, 100m, null),
                new TallyVoucherEntry("Expense", true, -50m, null) // Unbalanced
            ])
        ], DuplicatePolicy.SkipExisting));

        Assert.False(res.Success);
        Assert.Equal(1, res.SkippedCount);
        Assert.Equal(1, res.ImportedCount);
        Assert.Equal(1, res.FailedCount);
    }

    [Fact]
    public async Task CloudApiClient_PullVouchersAsync_MapsRecordsAndRejectsUnauthorized()
    {
        var http = new HttpClient(new MockHttpMessageHandler((req, _) =>
        {
            if (req.Headers.Authorization?.Parameter != "valid-jwt")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

            var json = """{"customerId":1001,"items":[{"apiVoucherId":"v-1","voucherType":"Sales","voucherNumber":"INV-10","voucherDate":"2026-12-01T00:00:00"}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }))
        { BaseAddress = new Uri("http://localhost:4000/v1/") };

        var api = new FSS.Infrastructure.API.CloudApiClient("http://localhost:4000/v1", http);
        var unauthEx = await Assert.ThrowsAsync<TallyAdapterException>(() => api.PullVouchersAsync("Acme"));
        Assert.Equal(ErrorCodes.ApiUnauthorized, unauthEx.ErrorCode);

        api.SetBearerToken("valid-jwt");
        var items = await api.PullVouchersAsync("Acme", page: 1, pageSize: 50);
        Assert.Single(items);
        Assert.Equal("INV-10", items[0].VoucherNumber);
    }

    private sealed class LivePhase7FactAttribute : FactAttribute
    {
        public LivePhase7FactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("FSS_LIVE_TALLY_PHASE7"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = "Set FSS_LIVE_TALLY_PHASE7=true to run Phase 7 live TallyPrime voucher import test.";
            }
        }
    }

    [LivePhase7Fact]
    public async Task Live_Phase7_ImportTestPaymentVoucher_WithDuplicateSkip()
    {
        using var mgr = new TallyConnectionManager();
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.True(status.State == TallyConnectionState.Connected || status.State == TallyConnectionState.ConnectedUnknownProduct);

        if (mgr.ActiveAdapter == null)
            await mgr.SelectProductAsync(TallyVersion.TallyPrime);

        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.True(companies.Count > 0, "No loaded company in TallyPrime.");

        var vchNum = $"FSS-{DateTime.UtcNow:HHmmss}";
        var refNum = $"REF-{vchNum}";
        var record = new VoucherImportRecord("test-vch-1", "Payment", vchNum, DateTime.Today, ReferenceNumber: refNum, Narration: "FSS Phase 7 Test", LedgerEntries: [
            new TallyVoucherEntry("Cash", false, 10m, null),
            new TallyVoucherEntry("Cash", true, -10m, null)
        ]);

        var importer = new VoucherImportService(mgr);
        var first = await importer.ImportAsync(new VoucherImportRequest(companies[0].Name, [record], DuplicatePolicy.SkipExisting));
        Assert.True(first.Success, $"First voucher import failed: {first.Items.FirstOrDefault()?.ErrorMessage}");
        Assert.Equal(1, first.ImportedCount);

        var second = await importer.ImportAsync(new VoucherImportRequest(companies[0].Name, [record], DuplicatePolicy.SkipExisting));
        Assert.True(second.Success);
        Assert.Equal(1, second.SkippedCount);
        Assert.Equal(0, second.ImportedCount);

        var extractor = new VoucherExtractionService(mgr);
        var readBack = await extractor.ExtractAsync(new VoucherExtractionRequest(companies[0].Name, DateTime.Today.AddDays(-1), DateTime.Today.AddDays(1), "Payment", 100));
        Assert.True(readBack.Success);
        var matched = readBack.Vouchers.Where(v =>
            string.Equals(v.ReferenceNumber, refNum, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v.VoucherNumber, vchNum, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(matched);
        Assert.Equal("Payment", matched[0].VoucherType);

        _output.WriteLine($"Live Voucher Import Verified: Payment #{matched[0].VoucherNumber} (Ref={refNum}) | First=Imported(1), Second=Skipped(1), ReadBack=1");
    }

    [Theory]
    [InlineData("Sales")]
    [InlineData("Purchase")]
    [InlineData("Receipt")]
    [InlineData("Payment")]
    [InlineData("Contra")]
    [InlineData("Journal")]
    [InlineData("Debit Note")]
    [InlineData("Credit Note")]
    [InlineData("Sales Order")]
    [InlineData("Purchase Order")]
    [InlineData("Delivery Note")]
    [InlineData("Receipt Note")]
    public void VoucherImportService_BuildVoucherXml_SupportsAll12VoucherTypes(string voucherType)
    {
        var rec = new VoucherImportRecord("api-1", voucherType, "NUM-1", new DateTime(2026, 12, 4), LedgerEntries: [
            new TallyVoucherEntry("Cash", false, 100m, null),
            new TallyVoucherEntry("Sales", true, -100m, null)
        ]);
        var xml = VoucherImportService.BuildVoucherXml("Acme", rec);
        Assert.Contains($"VCHTYPE=\"{voucherType}\"", xml);
        Assert.Contains($"<VOUCHERTYPENAME>{voucherType}</VOUCHERTYPENAME>", xml);
    }

    [Fact]
    public void VoucherImportService_BuildVoucherXml_NormalizesDebitNegativeAndCreditPositiveSigns()
    {
        var rec = new VoucherImportRecord("voucher-12", "Payment", "P11_45_VCH", new DateTime(2026, 12, 31), LedgerEntries: [
            new TallyVoucherEntry("Party A", true, 150m, null),
            new TallyVoucherEntry("Cash", false, 150m, null)
        ]);
        var xml = VoucherImportService.BuildVoucherXml("Balaji Softwaren Limited", rec);
        Assert.Contains("<ISDEEMEDPOSITIVE>Yes</ISDEEMEDPOSITIVE>", xml);
        Assert.Contains("<AMOUNT>-150</AMOUNT>", xml);
        Assert.Contains("<ISDEEMEDPOSITIVE>No</ISDEEMEDPOSITIVE>", xml);
        Assert.Contains("<AMOUNT>150</AMOUNT>", xml);
    }
}

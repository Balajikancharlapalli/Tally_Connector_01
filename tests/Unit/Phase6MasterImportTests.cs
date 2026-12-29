using System.Net;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Tally.Discovery;
using FSS.Tally.XML;
using Xunit;
using Xunit.Abstractions;

namespace FSS.Connector.Tests;

public class Phase6MasterImportTests
{
    private readonly ITestOutputHelper _output;

    public Phase6MasterImportTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task MasterImportService_SkipsExisting_AndImportsNew()
    {
        var client = new TallyXmlClient(new HttpClient(new MockHttpMessageHandler((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_ProductInfo")
                ? "<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME></ENVELOPE>"
                : body.Contains("FSS_LedgerList") || body.Contains("FSS_CompanyList")
                    ? "<ENVELOPE><LEDGER><NAME>Cash</NAME><PARENT>Cash-in-Hand</PARENT></LEDGER></ENVELOPE>"
                    : "<RESPONSE><CREATED>1</CREATED><ALTERED>0</ALTERED><ERRORS>0</ERRORS><LASTVCHID>101</LASTVCHID></RESPONSE>";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        })));

        using var mgr = new TallyConnectionManager(client);
        await mgr.ConnectAsync("127.0.0.1", 9000);
        var importer = new MasterImportService(mgr, null, client);

        var res = await importer.ImportAsync(new MasterImportRequest("Acme", [
            new MasterImportRecord("api-1", MasterDataType.Ledgers, "Cash", "Cash-in-Hand"),
            new MasterImportRecord("api-2", MasterDataType.Ledgers, "New Customer", "Sundry Debtors")
        ], DuplicatePolicy.SkipExisting));

        Assert.True(res.Success);
        Assert.Equal(1, res.SkippedCount);
        Assert.Equal(1, res.ImportedCount);
        Assert.Equal(0, res.FailedCount);
    }

    [Fact]
    public async Task MasterImportService_ReportConflict_AndValidationFailure()
    {
        var client = new TallyXmlClient(new HttpClient(new MockHttpMessageHandler((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_ProductInfo")
                ? "<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME></ENVELOPE>"
                : "<ENVELOPE><GROUP><NAME>Sundry Debtors</NAME></GROUP></ENVELOPE>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        })));

        using var mgr = new TallyConnectionManager(client);
        await mgr.ConnectAsync("127.0.0.1", 9000);
        var importer = new MasterImportService(mgr, null, client);

        var res = await importer.ImportAsync(new MasterImportRequest("Acme", [
            new MasterImportRecord("api-1", MasterDataType.Groups, "Sundry Debtors", "Current Assets"),
            new MasterImportRecord("api-2", MasterDataType.Ledgers, "MissingParent", null)
        ], DuplicatePolicy.ReportConflict));

        Assert.False(res.Success);
        Assert.Equal(1, res.ConflictCount);
        Assert.Equal(1, res.FailedCount);
    }

    private sealed class LivePhase6FactAttribute : FactAttribute
    {
        public LivePhase6FactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("FSS_LIVE_TALLY_PHASE6"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = "Set FSS_LIVE_TALLY_PHASE6=true to run Phase 6 live TallyPrime master import test.";
            }
        }
    }

    [LivePhase6Fact]
    public async Task Live_Phase6_ImportTestLedger_WithDuplicateSkip()
    {
        using var mgr = new TallyConnectionManager();
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.True(status.State == TallyConnectionState.Connected || status.State == TallyConnectionState.ConnectedUnknownProduct);

        if (mgr.ActiveAdapter == null)
            await mgr.SelectProductAsync(TallyVersion.TallyPrime);

        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.True(companies.Count > 0, "No loaded company in TallyPrime.");

        var testLedgerName = $"FSS_Test_Import_{DateTime.UtcNow:yyyyMMddHHmmss}";
        var record = new MasterImportRecord("test-api-1", MasterDataType.Ledgers, testLedgerName, "Sundry Debtors");

        var importer = new MasterImportService(mgr);
        var first = await importer.ImportAsync(new MasterImportRequest(companies[0].Name, [record], DuplicatePolicy.SkipExisting));
        Assert.True(first.Success, $"First import failed: {first.Items.FirstOrDefault()?.ErrorMessage}");
        Assert.Equal(1, first.ImportedCount);

        var second = await importer.ImportAsync(new MasterImportRequest(companies[0].Name, [record], DuplicatePolicy.SkipExisting));
        Assert.True(second.Success);
        Assert.Equal(1, second.SkippedCount);
        Assert.Equal(0, second.ImportedCount);

        var extractor = new MasterDataExtractionService(mgr);
        var readBack = await extractor.ExtractAsync(new MasterDataRequest(companies[0].Name, MasterDataType.Ledgers));
        Assert.True(readBack.Success);
        var matched = readBack.Records.OfType<TallyLedger>().Where(l => string.Equals(l.Name, testLedgerName, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(matched);
        Assert.Equal("Sundry Debtors", matched[0].ParentGroup);

        _output.WriteLine($"Live Master Import Verified: {testLedgerName} | First=Imported(1), Second=Skipped(1), ReadBack=1");
    }

    [Fact]
    public async Task CloudApiClient_PullMastersAsync_MapsRecordsAndRejectsUnauthorized()
    {
        var http = new HttpClient(new MockHttpMessageHandler((req, _) =>
        {
            if (req.Headers.Authorization?.Parameter != "valid-jwt")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

            var json = """{"customerId":1001,"items":[{"apiRecordId":"api-99","masterType":2,"name":"API Test Ledger","parentName":"Sundry Debtors"}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }))
        { BaseAddress = new Uri("http://localhost:4000/v1/") };

        var api = new FSS.Infrastructure.API.CloudApiClient("http://localhost:4000/v1", http);
        var unauthEx = await Assert.ThrowsAsync<TallyAdapterException>(() => api.PullMastersAsync("Acme"));
        Assert.Equal(ErrorCodes.ApiUnauthorized, unauthEx.ErrorCode);

        api.SetBearerToken("valid-jwt");
        var items = await api.PullMastersAsync("Acme", page: 1, pageSize: 50);
        Assert.Single(items);
        Assert.Equal("API Test Ledger", items[0].Name);
        Assert.Equal(MasterDataType.Ledgers, items[0].MasterType);
    }
}

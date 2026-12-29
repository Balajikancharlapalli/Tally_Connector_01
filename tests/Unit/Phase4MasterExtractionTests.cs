using System.Net;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Tally.Discovery;
using FSS.Tally.XML;
using Xunit;
using Xunit.Abstractions;

namespace FSS.Connector.Tests;

public class Phase4MasterExtractionTests
{
    private readonly ITestOutputHelper _output;

    public Phase4MasterExtractionTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TallyMasterXmlParser_ParsesGroupsLedgersStockItemsUnitsGodownsCostCentres()
    {
        var groups = TallyMasterXmlParser.ParseGroups("<ENVELOPE><GROUP><NAME>Sundry Debtors</NAME><PARENT>Current Assets</PARENT><ISREVENUE>No</ISREVENUE></GROUP></ENVELOPE>");
        Assert.Single(groups);
        Assert.Equal("Sundry Debtors", groups[0].Name);

        var ledgers = TallyMasterXmlParser.ParseLedgers("<ENVELOPE><LEDGER><NAME>Cash</NAME><PARENT>Cash-in-Hand</PARENT><OPENINGBALANCE>1000.50</OPENINGBALANCE><PARTYGSTIN>27ABCDE1234F1Z5</PARTYGSTIN></LEDGER></ENVELOPE>");
        Assert.Single(ledgers);
        Assert.Equal(1000.50m, ledgers[0].OpeningBalance);
        Assert.Equal("27ABCDE1234F1Z5", ledgers[0].Gstin);

        var stockGroups = TallyMasterXmlParser.ParseStockGroups("<ENVELOPE><STOCKGROUP><NAME>Electronics</NAME><PARENT>Primary</PARENT></STOCKGROUP></ENVELOPE>");
        Assert.Single(stockGroups);

        var items = TallyMasterXmlParser.ParseStockItems("<ENVELOPE><STOCKITEM><NAME>Laptop</NAME><BASEUNITS>Nos</BASEUNITS><HSNCODE>8471</HSNCODE></STOCKITEM></ENVELOPE>");
        Assert.Single(items);
        Assert.Equal("8471", items[0].HsnCode);

        var units = TallyMasterXmlParser.ParseUnits("<ENVELOPE><UNIT><NAME>Nos</NAME><DECIMALPLACES>0</DECIMALPLACES></UNIT></ENVELOPE>");
        Assert.Single(units);

        var godowns = TallyMasterXmlParser.ParseGodowns("<ENVELOPE><GODOWN><NAME>Main Location</NAME></GODOWN></ENVELOPE>");
        Assert.Single(godowns);

        var costCentres = TallyMasterXmlParser.ParseCostCentres("<ENVELOPE><COSTCENTRE><NAME>Sales Dept</NAME><CATEGORY>Primary Cost Category</CATEGORY></COSTCENTRE></ENVELOPE>");
        Assert.Single(costCentres);
    }

    [Fact]
    public void TallyMasterXmlParser_LineError_ThrowsTallyApplicationError()
    {
        var ex = Assert.Throws<TallyAdapterException>(() =>
            TallyMasterXmlParser.ParseLedgers("<RESPONSE><LINEERROR>Company not found</LINEERROR></RESPONSE>"));
        Assert.Equal(ErrorCodes.TallyApplicationError, ex.ErrorCode);
    }

    [Fact]
    public void TallyXmlClient_Sanitizes0x04ControlChar_AndPreservesUnicode()
    {
        var xmlWith0x04 = "<ENVELOPE><GROUP><NAME>\u0004 Primary</NAME><PARENT>₹ Assets</PARENT></GROUP><GROUP><NAME>&#4; Secondary</NAME><PARENT>&#x04;Sub</PARENT></GROUP></ENVELOPE>";
        var groups = TallyMasterXmlParser.ParseGroups(xmlWith0x04);
        Assert.Equal(2, groups.Count);
        Assert.Equal(" Primary", groups[0].Name);
        Assert.Equal("₹ Assets", groups[0].ParentName);
        Assert.Equal(" Secondary", groups[1].Name);
        Assert.Equal("Sub", groups[1].ParentName);
    }

    [Fact]
    public async Task MasterDataExtractionService_BlocksExtraction_WhenCompatibilityUnverified()
    {
        var client = new TallyXmlClient(new HttpClient(new MockHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<ENVELOPE><UNKNOWN>1</UNKNOWN></ENVELOPE>", Encoding.UTF8, "application/xml")
            }))));

        using var mgr = new TallyConnectionManager(client);
        await mgr.ConnectAsync("127.0.0.1", 9000);
        var extractor = new MasterDataExtractionService(mgr, client);

        var result = await extractor.ExtractAsync(new MasterDataRequest("Balaji Softwaren Limited", MasterDataType.Ledgers));
        Assert.False(result.Success);
        Assert.Equal(ErrorCodes.TallyOperationUnsupported, result.ErrorCode);
    }

    private sealed class LivePhase4FactAttribute : FactAttribute
    {
        public LivePhase4FactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("FSS_LIVE_TALLY_PHASE4"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = "Set FSS_LIVE_TALLY_PHASE4=true to run Phase 4 live TallyPrime master extraction tests.";
            }
        }
    }

    [LivePhase4Fact]
    public async Task Live_Phase4_ExtractAllMasterTypes_FromTallyPrime()
    {
        using var mgr = new TallyConnectionManager();
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.True(status.State == TallyConnectionState.Connected || status.State == TallyConnectionState.ConnectedUnknownProduct);

        if (mgr.ActiveAdapter == null)
            await mgr.SelectProductAsync(TallyVersion.TallyPrime);

        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.True(companies.Count > 0, "No loaded company in TallyPrime.");
        var companyName = companies[0].Name;

        var extractor = new MasterDataExtractionService(mgr);
        foreach (var masterType in Enum.GetValues<MasterDataType>())
        {
            var res = await extractor.ExtractAsync(new MasterDataRequest(companyName, masterType));
            Assert.True(res.Success, $"{masterType} failed: [{res.ErrorCode}] {res.ErrorMessage}");
            var sample = res.Records.FirstOrDefault() switch
            {
                TallyCompany c => $"Sample={c.Name}",
                TallyGroup g => $"Sample={g.Name} (Parent={g.ParentName})",
                TallyLedger l => $"Sample={l.Name} (Parent={l.ParentGroup})",
                TallyGodown gd => $"Sample={gd.Name}",
                _ => "Sample=None"
            };
            _output.WriteLine($"{masterType}: {res.TotalRecords} record(s) | {sample}");
        }
    }
}

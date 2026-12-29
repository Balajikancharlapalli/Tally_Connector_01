using System.Net;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using FSS.Sync.Engine.Models;
using FSS.Tally.Discovery;
using FSS.Tally.XML;
using Xunit;

namespace FSS.Connector.Tests;

public class Phase8SyncEngineTests
{
    private static TallyXmlClient CreateTallyMock() => new(new HttpClient(new MockHttpMessageHandler((req, _) =>
    {
        var body = req.Content!.ReadAsStringAsync().Result;
        var xml = body.Contains("FSS_ProductInfo")
            ? "<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME></ENVELOPE>"
            : body.Contains("FSS_LedgerList")
                ? "<ENVELOPE><LEDGER><NAME>Cash</NAME><PARENT>Cash-in-Hand</PARENT></LEDGER></ENVELOPE>"
                : body.Contains("FSS_VoucherList")
                    ? "<ENVELOPE><VOUCHER><GUID>v1</GUID><VOUCHERTYPENAME>Payment</VOUCHERTYPENAME><VOUCHERNUMBER>1</VOUCHERNUMBER><DATE>20261201</DATE></VOUCHER></ENVELOPE>"
                    : "<RESPONSE><CREATED>1</CREATED><ERRORS>0</ERRORS><LASTVCHID>900</LASTVCHID></RESPONSE>";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(xml, Encoding.UTF8, "application/xml")
        });
    })));

    private static CloudApiClient CreateApiMock(bool authorized = true)
    {
        var http = new HttpClient(new MockHttpMessageHandler((req, _) =>
        {
            if (!authorized || req.Headers.Authorization?.Parameter != "jwt")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

            var path = req.RequestUri!.AbsolutePath;
            var json = path.Contains("pull/masters")
                ? """{"customerId":1001,"items":[{"apiRecordId":"m1","masterType":2,"name":"Cloud Ledger","parentName":"Sundry Debtors"}]}"""
                : path.Contains("pull/vouchers")
                    ? """{"customerId":1001,"items":[]}"""
                    : """{"accepted":true}""";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }))
        { BaseAddress = new Uri("http://localhost:4000/v1/") };

        var client = new CloudApiClient("http://localhost:4000/v1", http);
        if (authorized) client.SetBearerToken("jwt");
        return client;
    }

    [Fact]
    public async Task SyncOrchestrator_Bidirectional_ExportsAndImports()
    {
        var tally = CreateTallyMock();
        using var mgr = new TallyConnectionManager(tally);
        await mgr.ConnectAsync("127.0.0.1", 9000);

        var checkpoint = Path.Combine(Path.GetTempPath(), $"fss_cp_{Guid.NewGuid():N}.json");
        var orchestrator = new SyncOrchestrator(mgr, CreateApiMock(), tally, checkpointPath: checkpoint);

        var res = await orchestrator.ExecuteAsync("Acme", SyncDirection.Bidirectional, SyncEntityType.All);
        Assert.Equal(SyncStatus.Completed, res.Status);
        Assert.True(res.ExportedCount >= 2);
        Assert.Equal(1, res.ImportedCount);
        Assert.True(File.Exists(checkpoint));
        File.Delete(checkpoint);
    }

    [Fact]
    public async Task SyncOrchestrator_BlocksUnverifiedAdapter_AndHandlesUnauthorizedApi()
    {
        var unknownTally = new TallyXmlClient(new HttpClient(new MockHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<ENVELOPE><UNKNOWN>1</UNKNOWN></ENVELOPE>", Encoding.UTF8, "application/xml")
            }))));

        using var mgr = new TallyConnectionManager(unknownTally);
        await mgr.ConnectAsync("127.0.0.1", 9000);

        var orchestrator = new SyncOrchestrator(mgr, CreateApiMock(), unknownTally);
        var blocked = await orchestrator.ExecuteAsync("Acme", SyncDirection.TallyToCloud);
        Assert.Equal(SyncStatus.Failed, blocked.Status);
        Assert.Equal(ErrorCodes.TallyOperationUnsupported, blocked.ErrorCode);

        await mgr.SelectProductAsync(TallyVersion.TallyPrime);
        var unauthOrch = new SyncOrchestrator(mgr, CreateApiMock(authorized: false), unknownTally);
        var unauth = await unauthOrch.ExecuteAsync("Acme", SyncDirection.CloudToTally);
        Assert.Equal(SyncStatus.Failed, unauth.Status);
        Assert.Equal(ErrorCodes.ApiUnauthorized, unauth.ErrorCode);
    }

    [Fact]
    public async Task SyncOrchestrator_ReportConflict_ReturnsConflictStatus()
    {
        var tally = CreateTallyMock();
        using var mgr = new TallyConnectionManager(tally);
        await mgr.ConnectAsync("127.0.0.1", 9000);

        var conflictHttp = new HttpClient(new MockHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"customerId":1001,"items":[{"apiRecordId":"m-cash","masterType":2,"name":"Cash","parentName":"Cash-in-Hand"}]}""", Encoding.UTF8, "application/json")
            })))
        { BaseAddress = new Uri("http://localhost:4000/v1/") };
        var conflictApi = new CloudApiClient("http://localhost:4000/v1", conflictHttp);
        conflictApi.SetBearerToken("jwt");

        var conflictOrch = new SyncOrchestrator(mgr, conflictApi, tally);
        var conflictRes = await conflictOrch.ExecuteAsync("Acme", SyncDirection.CloudToTally, SyncEntityType.Masters, DuplicatePolicy.ReportConflict);
        Assert.Equal(SyncStatus.Conflict, conflictRes.Status);
        Assert.Equal(1, conflictRes.ConflictCount);
        Assert.Single(conflictRes.Conflicts);
    }

    [Fact]
    public async Task SyncOrchestrator_Cancelled_ReturnsFailedWithTallyCancelledAndReleasesLock()
    {
        var tally = CreateTallyMock();
        using var mgr = new TallyConnectionManager(tally);
        await mgr.ConnectAsync("127.0.0.1", 9000);

        var orch = new SyncOrchestrator(mgr, CreateApiMock(), tally);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var cancelRes = await orch.ExecuteAsync("Acme", SyncDirection.TallyToCloud, cancellationToken: cts.Token);
        Assert.Equal(SyncStatus.Failed, cancelRes.Status);
        Assert.Equal(ErrorCodes.TallyCancelled, cancelRes.ErrorCode);

        // Verify semaphore was not leaked: a subsequent non-cancelled job succeeds
        var nextRes = await orch.ExecuteAsync("Acme", SyncDirection.TallyToCloud, SyncEntityType.Masters);
        Assert.Equal(SyncStatus.Completed, nextRes.Status);
    }

    [Fact]
    public async Task SyncOrchestrator_TransientError_RetriesWithBackoff()
    {
        var tally = CreateTallyMock();
        using var mgr = new TallyConnectionManager(tally);
        await mgr.ConnectAsync("127.0.0.1", 9000);

        var attempts = 0;
        var retryHttp = new HttpClient(new MockHttpMessageHandler((_, _) =>
        {
            attempts++;
            if (attempts < 2) throw new HttpRequestException("Transient");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"accepted":true}""", Encoding.UTF8, "application/json")
            });
        }))
        { BaseAddress = new Uri("http://localhost:4000/v1/") };
        var retryApi = new CloudApiClient("http://localhost:4000/v1", retryHttp);
        retryApi.SetBearerToken("jwt");

        var retryOrch = new SyncOrchestrator(mgr, retryApi, tally, new SyncRetryPolicy(MaxRetries: 2, BaseDelayMs: 10));
        var retryRes = await retryOrch.ExecuteAsync("Acme", SyncDirection.TallyToCloud, SyncEntityType.Masters);
        Assert.Equal(SyncStatus.Completed, retryRes.Status);
        Assert.True(attempts >= 2);
    }
}

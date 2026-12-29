using FSS.Connector.Core.Models;
using FSS.Sync.Engine;
using FSS.Sync.Engine.Models;
using Xunit;

namespace FSS.Connector.Tests;

public class Phase9DesktopServiceTests
{
    [Fact]
    public void ConnectorConfigStore_PersistsSettings_AndProtectsTokenWithDpapi()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_cfg_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(path);
            var settings = new ConnectorSettings(
                ApiBaseUrl: "http://localhost:4000/v1",
                SelectedProduct: TallyVersion.TallyPrime,
                SelectedCompany: "Balaji Softwaren Limited",
                Direction: SyncDirection.Bidirectional,
                IntervalMinutes: 5,
                AutoSyncEnabled: true);

            store.Save(settings, "secret-jwt-token");
            var rawJson = File.ReadAllText(path);
            Assert.DoesNotContain("secret-jwt-token", rawJson);

            var loaded = store.Load();
            Assert.Equal("Balaji Softwaren Limited", loaded.SelectedCompany);
            Assert.Equal(TallyVersion.TallyPrime, loaded.SelectedProduct);
            Assert.True(loaded.AutoSyncEnabled);

            if (OperatingSystem.IsWindows())
                Assert.Equal("secret-jwt-token", store.GetDecryptedToken(loaded));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SyncHistoryStore_AppendsAndFiltersByCompanyDirectionStatus()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_hist_{Guid.NewGuid():N}.json");
        try
        {
            var store = new SyncHistoryStore(path);
            store.Append(new SyncJobResult("j1", "Acme", SyncDirection.TallyToCloud, SyncStatus.Completed, 5, 0, 0, 0, 0, []));
            store.Append(new SyncJobResult("j2", "Beta", SyncDirection.CloudToTally, SyncStatus.Failed, 0, 0, 0, 0, 1, [], ErrorCodes.ApiUnavailable, "Down"));

            Assert.Equal(2, store.LoadAll().Count);
            Assert.Single(store.Query(company: "Acme"));
            Assert.Single(store.Query(status: SyncStatus.Failed));
            Assert.Single(store.Query(direction: SyncDirection.CloudToTally));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task SyncOrchestrator_PauseAndResume_HaltsNewWorkUntilResumed()
    {
        var tally = new FSS.Tally.XML.TallyXmlClient(new HttpClient(new MockHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME></ENVELOPE>", System.Text.Encoding.UTF8, "application/xml")
            }))));
        using var mgr = new FSS.Tally.Discovery.TallyConnectionManager(tally);
        await mgr.ConnectAsync("127.0.0.1", 9000);

        var api = new FSS.Infrastructure.API.CloudApiClient("http://localhost:4000/v1", new HttpClient(new MockHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("""{"accepted":true}""", System.Text.Encoding.UTF8, "application/json")
            })))
        { BaseAddress = new Uri("http://localhost:4000/v1/") });

        var orch = new SyncOrchestrator(mgr, api, tally);
        orch.Pause();
        var paused = await orch.ExecuteAsync("Acme", SyncDirection.TallyToCloud, SyncEntityType.Masters);
        Assert.Equal(SyncStatus.Pending, paused.Status);

        orch.Resume();
        var resumed = await orch.ExecuteAsync("Acme", SyncDirection.TallyToCloud, SyncEntityType.Masters);
        Assert.Equal(SyncStatus.Completed, resumed.Status);
    }

    [Fact]
    public async Task ServiceIpc_ValidatesCommands_And_Responds()
    {
        var pipeName = $"FSS_Test_Pipe_{Guid.NewGuid():N}";
        using var server = new ServiceIpcServer(cmd => $"OK:{cmd}", pipeName);
        await server.StartAsync();

        var statusResp = await ServiceIpcClient.SendCommandAsync("STATUS", pipeName, timeoutMs: 3000);
        Assert.Equal("OK:STATUS", statusResp);

        var invalidResp = await ServiceIpcClient.SendCommandAsync("DROP_ALL", pipeName, timeoutMs: 3000);
        Assert.Equal("ERROR:INVALID_COMMAND", invalidResp);
    }

    [Fact]
    public void CrossProcessCompanyLock_AcquiresAndReleases()
    {
        var company = $"Acme_{Guid.NewGuid():N}";
        using var lock1 = new CrossProcessCompanyLock(company);
        Assert.True(lock1.TryAcquire(TimeSpan.FromSeconds(1)));
    }
}

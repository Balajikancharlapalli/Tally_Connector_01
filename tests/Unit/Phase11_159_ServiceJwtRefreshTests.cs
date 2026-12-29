using System.Net;
using System.Net.Http;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Connector.Service;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using FSS.Sync.Engine.Models;
using Xunit;

namespace FSS.Connector.Tests;

public sealed class Phase11_159_ServiceJwtRefreshTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _configPath;
    private readonly string _historyPath;

    public Phase11_159_ServiceJwtRefreshTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "fss_svc_refresh_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _configPath = Path.Combine(_tempDir, "connector_config.json");
        _historyPath = Path.Combine(_tempDir, "sync_history.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class MockRefreshHandler : HttpMessageHandler
    {
        public int RefreshCallCount { get; private set; }
        public HttpStatusCode StatusToReturn { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/auth/refresh", StringComparison.OrdinalIgnoreCase) == true)
            {
                await Task.Delay(25, cancellationToken);
                RefreshCallCount++;
                if (StatusToReturn != HttpStatusCode.OK)
                {
                    return new HttpResponseMessage(StatusToReturn);
                }
                var json = "{\"accessToken\":\"rotated-access\",\"refreshToken\":\"rotated-refresh\",\"expiresIn\":900}";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    private SyncBackgroundWorker CreateWorker(ConnectorConfigStore store)
    {
        var history = new SyncHistoryStore(_historyPath);
        var cp = new ReverseSyncCheckpointStore(Path.Combine(_tempDir, "cp.json"));
        var coord = new AutomaticReverseSyncCoordinator(
            new DummyTallyReverseSource(),
            new DummyReverseApi(),
            cp);
        return new SyncBackgroundWorker(store, history, coord);
    }

    private sealed class DummyTallyReverseSource : ITallyReverseSource
    {
        public Task<(string CompanyName, string CompanyGuid)> GetActiveCompanyAsync(CancellationToken ct = default)
            => Task.FromResult(("Balaji Softwaren Limited", "g1"));
        public Task<long> GetMaxLedgerAlterIdAsync(string companyName, CancellationToken ct = default) => Task.FromResult(0L);
        public Task<long> GetMaxVoucherAlterIdAsync(string companyName, CancellationToken ct = default) => Task.FromResult(0L);
        public Task<IReadOnlyList<ReverseLedgerCandidate>> GetChangedLedgersAsync(string companyName, long afterAlterId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ReverseLedgerCandidate>>(Array.Empty<ReverseLedgerCandidate>());
        public Task<IReadOnlyList<ReverseVoucherCandidate>> GetChangedVouchersAsync(string companyName, long afterAlterId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ReverseVoucherCandidate>>(Array.Empty<ReverseVoucherCandidate>());
    }

    private sealed class DummyReverseApi : IReverseCustomerApiClient
    {
        public Task<bool> PushMastersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> PushVouchersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static SyncJobResult MakeResult(SyncStatus status, string? error = null) => new(
        "j1",
        "Balaji Softwaren Limited",
        SyncDirection.Bidirectional,
        status,
        0, 0, 0, 0, 0,
        Array.Empty<SyncConflict>(),
        null,
        error,
        DateTime.UtcNow,
        DateTime.UtcNow);

    [Fact]
    public async Task ExecuteWithRefreshAsync_ValidToken_SucceedsWithoutRefresh()
    {
        var store = new ConnectorConfigStore(_configPath);
        store.SavePlatformSession("valid-access", "valid-refresh");
        var worker = CreateWorker(store);
        var handler = new MockRefreshHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.com/v1/") };
        var api = new CloudApiClient("https://example.com/v1", http);

        int calls = 0;
        var res = await worker.ExecuteWithRefreshAsync(api, store.Load(), "valid-access", () =>
        {
            calls++;
            return Task.FromResult(MakeResult(SyncStatus.Completed));
        });

        Assert.Equal(SyncStatus.Completed, res.Status);
        Assert.Equal(1, calls);
        Assert.Equal(0, handler.RefreshCallCount);
    }

    [Fact]
    public async Task ExecuteWithRefreshAsync_Platform401_RefreshesPersistsAndRetriesOnce()
    {
        var store = new ConnectorConfigStore(_configPath);
        store.SavePlatformSession("expired-access", "old-refresh");
        var worker = CreateWorker(store);
        var handler = new MockRefreshHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.com/v1/") };
        var api = new CloudApiClient("https://example.com/v1", http);

        int calls = 0;
        var res = await worker.ExecuteWithRefreshAsync(api, store.Load(), "expired-access", () =>
        {
            calls++;
            return Task.FromResult(calls == 1
                ? MakeResult(SyncStatus.Failed, "Cloud API authentication failed (HTTP 401).")
                : MakeResult(SyncStatus.Completed));
        });

        Assert.Equal(SyncStatus.Completed, res.Status);
        Assert.Equal(2, calls);
        Assert.Equal(1, handler.RefreshCallCount);
        var updated = store.Load();
        Assert.Equal("rotated-access", store.GetDecryptedToken(updated));
        Assert.Equal("rotated-refresh", store.GetDecryptedRefreshToken(updated));
    }

    [Fact]
    public async Task ExecuteWithRefreshAsync_MissingOrRejectedRefresh_FailsClosed()
    {
        var store = new ConnectorConfigStore(_configPath);
        store.SavePlatformSession("expired-access", null);
        var worker = CreateWorker(store);
        var handler = new MockRefreshHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.com/v1/") };
        var api = new CloudApiClient("https://example.com/v1", http);

        var res = await worker.ExecuteWithRefreshAsync(api, store.Load(), "expired-access",
            () => Task.FromResult(MakeResult(SyncStatus.Failed, "HTTP 401")));

        Assert.Equal(SyncStatus.Failed, res.Status);
        Assert.Equal(0, handler.RefreshCallCount);
    }

    [Fact]
    public async Task ExecuteWithRefreshAsync_Http403OrCustomerApi401_DoesNotRefresh()
    {
        var store = new ConnectorConfigStore(_configPath);
        store.SavePlatformSession("access", "refresh");
        var worker = CreateWorker(store);
        var handler = new MockRefreshHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.com/v1/") };
        var api = new CloudApiClient("https://example.com/v1", http);

        await worker.ExecuteWithRefreshAsync(api, store.Load(), "access",
            () => Task.FromResult(MakeResult(SyncStatus.Failed, "HTTP 403 Forbidden")));
        await worker.ExecuteWithRefreshAsync(api, store.Load(), "access",
            () => Task.FromResult(MakeResult(SyncStatus.Failed, "Customer Data API HTTP 401")));

        Assert.Equal(0, handler.RefreshCallCount);
    }

    [Fact]
    public async Task ExecuteWithRefreshAsync_Concurrent401s_OnlyOneRefreshOccurs()
    {
        var store = new ConnectorConfigStore(_configPath);
        store.SavePlatformSession("expired-access", "old-refresh");
        var worker = CreateWorker(store);
        var handler = new MockRefreshHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.com/v1/") };
        var api = new CloudApiClient("https://example.com/v1", http);

        int c1 = 0, c2 = 0;
        var t1 = worker.ExecuteWithRefreshAsync(api, store.Load(), "expired-access", () =>
        {
            c1++;
            return Task.FromResult(c1 == 1 ? MakeResult(SyncStatus.Failed, "HTTP 401") : MakeResult(SyncStatus.Completed));
        });
        var t2 = worker.ExecuteWithRefreshAsync(api, store.Load(), "expired-access", () =>
        {
            c2++;
            return Task.FromResult(c2 == 1 ? MakeResult(SyncStatus.Failed, "HTTP 401") : MakeResult(SyncStatus.Completed));
        });

        var results = await Task.WhenAll(t1, t2);
        Assert.All(results, r => Assert.Equal(SyncStatus.Completed, r.Status));
        Assert.Equal(1, handler.RefreshCallCount);
    }
}

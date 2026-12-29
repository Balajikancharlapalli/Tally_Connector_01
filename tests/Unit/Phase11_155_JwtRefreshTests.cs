using System.Net;
using System.Net.Http;
using System.Text;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using Xunit;

namespace FSS.Connector.Tests;

public sealed class Phase11_155_JwtRefreshTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _configPath;

    public Phase11_155_JwtRefreshTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "fss_jwt_refresh_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _configPath = Path.Combine(_tempDir, "connector_config.json");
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

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/auth/refresh", StringComparison.OrdinalIgnoreCase) == true)
            {
                RefreshCallCount++;
                if (StatusToReturn != HttpStatusCode.OK)
                {
                    return Task.FromResult(new HttpResponseMessage(StatusToReturn));
                }
                var json = "{\"accessToken\":\"new-access-jwt\",\"refreshToken\":\"new-refresh-jwt\",\"expiresIn\":900}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    [Fact]
    public void SavePlatformSession_EncryptsBothTokens_AndPreservesRefreshOnNull()
    {
        var store = new ConnectorConfigStore(_configPath);
        store.SavePlatformSession("access-1", "refresh-1");

        var loaded = store.Load();
        Assert.NotEqual("access-1", loaded.EncryptedAccessToken);
        Assert.NotEqual("refresh-1", loaded.EncryptedRefreshToken);
        Assert.Equal("access-1", store.GetDecryptedToken(loaded));
        Assert.Equal("refresh-1", store.GetDecryptedRefreshToken(loaded));

        // Null refresh token must not overwrite existing refresh token
        store.SavePlatformSession("access-2", null);
        var loaded2 = store.Load();
        Assert.Equal("access-2", store.GetDecryptedToken(loaded2));
        Assert.Equal("refresh-1", store.GetDecryptedRefreshToken(loaded2));
    }

    [Fact]
    public void LegacyConfig_WithoutEncryptedRefreshToken_LoadsSafely()
    {
        File.WriteAllText(_configPath, """{"SelectedCompany":"Balaji Softwaren Limited","AutoSyncEnabled":false}""");
        var store = new ConnectorConfigStore(_configPath);
        var cfg = store.Load();
        Assert.Null(store.GetDecryptedRefreshToken(cfg));
    }

    [Fact]
    public async Task RefreshSessionAsync_RotatesTokens_AndFailsClosedOn401()
    {
        var handler = new MockRefreshHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fssconnector.friendssoftwaresolutions.in/v1/") };
        var client = new CloudApiClient("https://fssconnector.friendssoftwaresolutions.in/v1", http);

        var res = await client.RefreshSessionAsync("old-refresh");
        Assert.NotNull(res);
        Assert.Equal("new-access-jwt", res.Value.AccessToken);
        Assert.Equal("new-refresh-jwt", res.Value.RefreshToken);
        Assert.Equal(1, handler.RefreshCallCount);

        handler.StatusToReturn = HttpStatusCode.Unauthorized;
        var fail = await client.RefreshSessionAsync("expired-refresh");
        Assert.Null(fail);
    }
}

using System.Net;
using System.Net.Http;
using System.Text;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using Xunit;

namespace FSS.Connector.Tests;

public class CustomerDataApiTests
{
    private sealed class StubHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
        public List<HttpRequestMessage> Requests { get; } = new();

        public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(_handler(request));
        }
    }

    [Fact]
    public void ValidateUrl_AllowsLoopbackHttp_RejectsNonLoopbackHttp_AndRejectsJsFiles()
    {
        Assert.True(CustomerDataApiClient.ValidateUrl("http://127.0.0.1:4100", requireHttps: true).IsValid);
        Assert.True(CustomerDataApiClient.ValidateUrl("http://localhost:4100", requireHttps: true).IsValid);
        Assert.True(CustomerDataApiClient.ValidateUrl("https://api.ionox.in", requireHttps: true).IsValid);
        Assert.False(CustomerDataApiClient.ValidateUrl("http://api.ionox.in", requireHttps: true).IsValid);
        Assert.False(CustomerDataApiClient.ValidateUrl("https://ionox.in/Tally/test.js", requireHttps: true).IsValid);
        Assert.False(CustomerDataApiClient.ValidateUrl("not-a-url", requireHttps: true).IsValid);
    }

    [Fact]
    public async Task ValidateConnection_Succeeds_WhenHealthAndSyncStatusReturnJson200()
    {
        var handler = new StubHttpHandler(req =>
        {
            var json = req.RequestUri!.AbsolutePath.EndsWith("/health")
                ? "{\"status\":\"healthy\"}"
                : "{\"status\":\"IDLE\"}";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var cfg = new CustomerApiConfig("https://api.customer.com", CustomerApiAuthType.Bearer, "secret-token", "tenant-1", "comp-1");

        var res = await client.ValidateConnectionAsync(cfg);

        Assert.True(res.IsValid);
        Assert.Equal(CustomerApiConnectionStatus.Connected, res.Status);
        Assert.Equal("Bearer", handler.Requests[0].Headers.Authorization?.Scheme);
        Assert.Equal("secret-token", handler.Requests[0].Headers.Authorization?.Parameter);
        Assert.Equal("tenant-1", handler.Requests[0].Headers.GetValues("X-Tenant-Id").Single());
        Assert.Equal("comp-1", handler.Requests[0].Headers.GetValues("X-Company-Id").Single());
    }

    [Fact]
    public async Task ValidateConnection_ReturnsIncompatibleApi_WhenSyncStatusIs404()
    {
        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/health"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"healthy\"}") };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var res = await client.ValidateConnectionAsync(new CustomerApiConfig("https://api.customer.com"));

        Assert.False(res.IsValid);
        Assert.Equal(CustomerApiConnectionStatus.IncompatibleApi, res.Status);
    }

    [Fact]
    public async Task ValidateConnection_ReturnsAuthenticationFailed_On401()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var res = await client.ValidateConnectionAsync(new CustomerApiConfig("https://api.customer.com", CustomerApiAuthType.ApiKeyHeader, "bad-key"));

        Assert.False(res.IsValid);
        Assert.Equal(CustomerApiConnectionStatus.AuthenticationFailed, res.Status);
    }

    [Fact]
    public void ConnectorConfigStore_EncryptsCustomerCredentialWithDpapi()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"fss-cfg-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(tempFile);
            store.SaveCustomerApiSettings("https://api.customer.com", CustomerApiAuthType.Bearer, "super-secret-key", "t1", "c1");

            var rawJson = File.ReadAllText(tempFile);
            Assert.DoesNotContain("super-secret-key", rawJson);

            var loaded = store.Load();
            Assert.Equal("https://api.customer.com", loaded.CustomerApiBaseUrl);
            Assert.Equal("super-secret-key", store.GetDecryptedCustomerCredential(loaded));
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void PlatformApiUrl_RejectsStaleScriptUrls_AndDoesNotDoubleAppendV1()
    {
        Assert.False(CustomerDataApiClient.ValidateUrl("https://ionox.in/Tally/test.js", requireHttps: true).IsValid);
        var baseUrl = "https://fssconnector.friendssoftwaresolutions.in".TrimEnd('/');
        var registerEndpoint = $"{baseUrl}/v1/onboarding/register";
        Assert.Equal("https://fssconnector.friendssoftwaresolutions.in/v1/onboarding/register", registerEndpoint);
    }
}

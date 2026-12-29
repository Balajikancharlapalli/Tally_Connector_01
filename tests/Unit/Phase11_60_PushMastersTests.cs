using System.Net;
using System.Text;
using System.Text.Json;
using FSS.Infrastructure.API;
using Xunit;

namespace FSS.Connector.Tests;

public class Phase11_60_PushMastersTests
{
    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? LastBody { get; private set; }
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is not null ? await request.Content.ReadAsStringAsync(cancellationToken) : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":\"OK\"}", Encoding.UTF8, "application/json")
            };
        }
    }

    private static CustomerApiConfig CreateTestConfig() =>
        new("http://127.0.0.1:4200", CustomerApiAuthType.ApiKeyHeader, "test-key", "tenant-test-1", "1", false);

    [Fact]
    public async Task PushMastersAsync_MissingCompanyName_ThrowsArgumentExceptionLocally()
    {
        var handler = new CaptureHandler();
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var payload = new { companyId = 1, companyGuid = "c3dd2df8-0d65-4446-891b-f7cb248f13a9", ledgers = Array.Empty<object>() };
        await Assert.ThrowsAsync<ArgumentException>(() => client.PushMastersAsync(CreateTestConfig(), payload));
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task PushMastersAsync_MissingCompanyGuid_ThrowsArgumentExceptionLocally()
    {
        var handler = new CaptureHandler();
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var payload = new { companyId = 1, companyName = "Balaji Softwaren Limited", ledgers = Array.Empty<object>() };
        await Assert.ThrowsAsync<ArgumentException>(() => client.PushMastersAsync(CreateTestConfig(), payload));
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task PushMastersAsync_WithCompanyNameAndGuid_IncludesBothAndPreservesHeaders()
    {
        var handler = new CaptureHandler();
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var payload = new
        {
            companyId = 1,
            companyName = "Balaji Softwaren Limited",
            companyGuid = "c3dd2df8-0d65-4446-891b-f7cb248f13a9",
            ledgers = new[] { new { name = "L1", parent = "Sundry Debtors", openingBalance = 0m } }
        };

        var ok = await client.PushMastersAsync(CreateTestConfig(), payload);
        Assert.True(ok);
        using var doc = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("Balaji Softwaren Limited", doc.RootElement.GetProperty("companyName").GetString());
        Assert.Equal("c3dd2df8-0d65-4446-891b-f7cb248f13a9", doc.RootElement.GetProperty("companyGuid").GetString());
        Assert.True(handler.LastRequest!.Headers.Contains("X-API-Key"));
    }

    [Fact]
    public async Task PushVouchersAsync_MissingCompanyGuid_ThrowsArgumentExceptionLocally()
    {
        var handler = new CaptureHandler();
        var client = new CustomerDataApiClient(new HttpClient(handler));
        await Assert.ThrowsAsync<ArgumentException>(() => client.PushVouchersAsync(CreateTestConfig(), new { companyName = "Balaji Softwaren Limited", vouchers = Array.Empty<object>() }));
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task PushVouchersAsync_WithCompanyNameAndGuid_IncludesBothAndPreservesHeaders()
    {
        var handler = new CaptureHandler();
        var client = new CustomerDataApiClient(new HttpClient(handler));
        var payload = new
        {
            companyName = "Balaji Softwaren Limited",
            companyGuid = "c3dd2df8-0d65-4446-891b-f7cb248f13a9",
            vouchers = Array.Empty<object>()
        };

        var ok = await client.PushVouchersAsync(CreateTestConfig(), payload);
        Assert.True(ok);
        using var doc = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("Balaji Softwaren Limited", doc.RootElement.GetProperty("companyName").GetString());
        Assert.Equal("c3dd2df8-0d65-4446-891b-f7cb248f13a9", doc.RootElement.GetProperty("companyGuid").GetString());
        Assert.True(handler.LastRequest!.Headers.Contains("X-API-Key"));
    }
}

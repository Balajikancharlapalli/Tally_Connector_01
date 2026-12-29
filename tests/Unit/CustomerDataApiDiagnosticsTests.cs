using System.Net;
using System.Text;
using FSS.Infrastructure.API;
using Xunit;

namespace FSS.Connector.Tests;

public class CustomerDataApiDiagnosticsTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"UNBALANCED_VOUCHER"}""", false)]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":"UNAUTHORIZED"}""", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"error":"CUSTOMER_DB_UNAVAILABLE"}""", false)]
    [InlineData(HttpStatusCode.OK, """{"inserted":1}""", true)]
    public async Task PushVouchersAsync_HandlesStatusCodesSafely(HttpStatusCode code, string body, bool expected)
    {
        var client = new CustomerDataApiClient(new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") })));
        var cfg = new CustomerApiConfig("http://127.0.0.1:4200", CustomerApiAuthType.ApiKeyHeader, "secret-key");

        var ok = await client.PushVouchersAsync(cfg, new
        {
            companyName = "Balaji Softwaren Limited",
            companyGuid = "c3dd2df8-0d65-4446-891b-f7cb248f13a9",
            vouchers = Array.Empty<object>()
        });
        Assert.Equal(expected, ok);
    }
}

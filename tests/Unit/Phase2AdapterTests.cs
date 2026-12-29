using System.Net;
using System.Net.Sockets;
using System.Text;
using FSS.Connector.Core.Interfaces;
using FSS.Connector.Core.Models;
using FSS.Tally.ERP9;
using FSS.Tally.Prime;
using FSS.Tally.XML;
using Xunit;

namespace FSS.Connector.Tests;

internal sealed class MockHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

    public MockHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        _handler = handler;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => _handler(request, cancellationToken);
}

public class Phase2AdapterTests
{
    private static TallyXmlClient CreateMockClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler, TimeSpan? timeout = null)
    {
        var http = new HttpClient(new MockHttpMessageHandler(handler));
        return new TallyXmlClient(http, timeout ?? TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Architecture_AdaptersAreIndependentAndImplementITallyAdapter()
    {
        var primeRefs = typeof(TallyPrimeAdapter).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        var erp9Refs = typeof(TallyErp9Adapter).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("FSS.Tally.ERP9", primeRefs);
        Assert.DoesNotContain("FSS.Tally.Prime", erp9Refs);
        Assert.True(typeof(ITallyAdapter).IsAssignableFrom(typeof(TallyPrimeAdapter)));
        Assert.True(typeof(ITallyAdapter).IsAssignableFrom(typeof(TallyErp9Adapter)));
    }

    [Fact]
    public async Task TallyPrime_Mocked_ConnectAndDetectVersion_Succeeds()
    {
        var client = CreateMockClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<ENVELOPE><LICENSEINFO><PRODUCT>TallyPrime</PRODUCT></LICENSEINFO></ENVELOPE>", Encoding.UTF8, "application/xml")
        }));

        var adapter = new TallyPrimeAdapter(client);
        Assert.True(await adapter.ConnectAsync("127.0.0.1", 9000));
        var info = await adapter.DetectVersionAsync();
        Assert.Equal(TallyVersion.TallyPrime, info.Version);
        Assert.True(info.IsConnected);
        Assert.Equal(CapabilitySupportStatus.ImplementedNotLiveTested, adapter.GetCapabilities().XmlCommunication);
    }

    [Fact]
    public async Task TallyErp9_Mocked_ConnectAndDetectVersion_Succeeds()
    {
        var client = CreateMockClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<ENVELOPE><LICENSEINFO><PRODUCT>Tally.ERP 9</PRODUCT></LICENSEINFO></ENVELOPE>", Encoding.UTF8, "application/xml")
        }));

        var adapter = new TallyErp9Adapter(client);
        Assert.True(await adapter.ConnectAsync("127.0.0.1", 9000));
        var info = await adapter.DetectVersionAsync();
        Assert.Equal(TallyVersion.TallyERP9, info.Version);
        Assert.True(info.IsConnected);
        Assert.Equal(CapabilitySupportStatus.ImplementedNotLiveTested, adapter.GetCapabilities().CompanyDiscovery);
    }

    [Fact]
    public async Task TallyXmlClient_Mocked_EmptyResponse_ThrowsTallyInvalidResponse()
    {
        var client = CreateMockClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("", Encoding.UTF8, "application/xml")
        }));

        var ex = await Assert.ThrowsAsync<TallyAdapterException>(() => client.SendXmlAsync("127.0.0.1", 9000, "<ENVELOPE/>", CancellationToken.None));
        Assert.Equal(ErrorCodes.TallyInvalidResponse, ex.ErrorCode);
    }

    [Fact]
    public void TallyXmlClient_MalformedXml_ThrowsInvalidXmlResponse()
    {
        var ex = Assert.Throws<TallyAdapterException>(() => TallyXmlClient.ParseSafe("<ENVELOPE><BROKEN>"));
        Assert.Equal(ErrorCodes.InvalidXmlResponse, ex.ErrorCode);
    }

    [Fact]
    public async Task TallyXmlClient_Mocked_ConnectionRefused_ThrowsTallyNotRunning()
    {
        var client = CreateMockClient((_, _) =>
            throw new HttpRequestException("Refused", new SocketException((int)SocketError.ConnectionRefused)));

        var ex = await Assert.ThrowsAsync<TallyAdapterException>(() => client.SendXmlAsync("127.0.0.1", 9000, "<ENVELOPE/>", CancellationToken.None));
        Assert.Equal(ErrorCodes.TallyNotRunning, ex.ErrorCode);
    }

    [Fact]
    public async Task TallyXmlClient_Mocked_Cancelled_ThrowsTallyCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var client = CreateMockClient((_, ct) => Task.FromCanceled<HttpResponseMessage>(ct));

        var ex = await Assert.ThrowsAsync<TallyAdapterException>(() => client.SendXmlAsync("127.0.0.1", 9000, "<ENVELOPE/>", cts.Token));
        Assert.Equal(ErrorCodes.TallyCancelled, ex.ErrorCode);
    }

    private sealed class LiveTallyPrimeFactAttribute : FactAttribute
    {
        public LiveTallyPrimeFactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("FSS_LIVE_TALLY_PRIME"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = "Set FSS_LIVE_TALLY_PRIME=true to run live TallyPrime integration test against 127.0.0.1:9000.";
            }
        }
    }

    [LiveTallyPrimeFact]
    public async Task Live_TallyPrime_ConnectionAndCompanyDiscovery()
    {
        var adapter = new TallyPrimeAdapter();
        var connected = await adapter.ConnectAsync("127.0.0.1", 9000);
        Assert.True(connected, "Failed to connect to live TallyPrime XML server at 127.0.0.1:9000.");

        var info = await adapter.DetectVersionAsync();
        Assert.True(info.IsConnected, "TallyPrime version detection reported disconnected.");

        var companies = await adapter.GetCompaniesAsync();
        Assert.True(companies.Count > 0, "No company is currently loaded in TallyPrime at 127.0.0.1:9000.");
    }

    [Fact(Skip = "Live Tally ERP 9 instance required on 127.0.0.1:9000")]
    public async Task Live_TallyErp9_ConnectionAndCompanyDiscovery()
    {
        var adapter = new TallyErp9Adapter();
        Assert.True(await adapter.ConnectAsync("127.0.0.1", 9000));
        var companies = await adapter.GetCompaniesAsync();
        Assert.NotNull(companies);
    }
}

using System.Net;
using System.Net.Sockets;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Tally.Discovery;
using FSS.Tally.TDL;
using FSS.Tally.XML;
using Xunit;
using Xunit.Abstractions;

namespace FSS.Connector.Tests;

public class Phase3ConnectionDiscoveryTests
{
    private readonly ITestOutputHelper _output;

    public Phase3ConnectionDiscoveryTests(ITestOutputHelper output)
    {
        _output = output;
    }
    private static TallyXmlClient CreateMockClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        var http = new HttpClient(new MockHttpMessageHandler(handler));
        return new TallyXmlClient(http, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ConnectAsync_InvalidHostOrPort_ThrowsTallyConnectionFailed()
    {
        using var mgr = new TallyConnectionManager();
        await Assert.ThrowsAsync<TallyAdapterException>(() => mgr.ConnectAsync("", 9000));
        await Assert.ThrowsAsync<TallyAdapterException>(() => mgr.ConnectAsync("127.0.0.1", 0));
        await Assert.ThrowsAsync<TallyAdapterException>(() => mgr.ConnectAsync("127.0.0.1", 70000));
    }

    [Fact]
    public async Task ConnectAsync_TallyPrime_IdentifiesProductAndDiscoversCompanies()
    {
        var client = CreateMockClient((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_ProductInfo")
                ? "<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME><FSS_PRODUCTVERSION>4.1</FSS_PRODUCTVERSION></ENVELOPE>"
                : "<ENVELOPE><COMPANY><NAME>Acme Corp</NAME><GUID>guid-1</GUID></COMPANY><COMPANY><NAME>Beta Ltd</NAME><GUID>guid-2</GUID></COMPANY></ENVELOPE>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        });

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);

        Assert.Equal(TallyConnectionState.Connected, status.State);
        Assert.Equal(TallyVersion.TallyPrime, status.DetectedProduct);
        Assert.Equal(2, status.LoadedCompaniesCount);

        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.Equal(2, companies.Count);
        Assert.Equal("Acme Corp", companies[0].Name);
        Assert.Equal("guid-1", companies[0].Identifier);
    }

    [Fact]
    public async Task ConnectAsync_TallyErp9_IdentifiesProduct()
    {
        var client = CreateMockClient((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_ProductInfo")
                ? "<ENVELOPE><FSS_PRODUCTNAME>Tally.ERP 9</FSS_PRODUCTNAME><FSS_PRODUCTVERSION>6.6.3</FSS_PRODUCTVERSION></ENVELOPE>"
                : "<ENVELOPE></ENVELOPE>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        });

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);

        Assert.Equal(TallyConnectionState.Connected, status.State);
        Assert.Equal(TallyVersion.TallyERP9, status.DetectedProduct);
        Assert.Equal(0, status.LoadedCompaniesCount);
    }

    [Fact]
    public async Task ConnectAsync_UnknownProduct_ReturnsConnectedUnknownProductAndSupportsDisconnectReconnect()
    {
        var client = CreateMockClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<ENVELOPE><UNKNOWN>1</UNKNOWN></ENVELOPE>", Encoding.UTF8, "application/xml")
        }));

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);

        Assert.Equal(TallyConnectionState.ConnectedUnknownProduct, status.State);
        Assert.Equal(TallyVersion.Unknown, status.DetectedProduct);
        Assert.Equal(ErrorCodes.TallyVersionDetectionFailed, status.LastErrorCode);

        await mgr.DisconnectAsync();
        Assert.Equal(TallyConnectionState.Disconnected, mgr.GetConnectionStatus().State);

        var reconnected = await mgr.ReconnectAsync();
        Assert.Equal(TallyConnectionState.ConnectedUnknownProduct, reconnected.State);
    }

    [Fact]
    public async Task SelectProductAsync_ExplicitSelection_PreservesDetectedUnknownAndInstantiatesAdapter()
    {
        var client = CreateMockClient((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_CompanyList")
                ? "<ENVELOPE><COMPANY><NAME>Balaji Softwaren Limited</NAME></COMPANY></ENVELOPE>"
                : "<ENVELOPE><UNKNOWN>1</UNKNOWN></ENVELOPE>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        });

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);

        Assert.Equal(TallyConnectionState.ConnectedUnknownProduct, status.State);
        Assert.Equal(TallyVersion.Unknown, status.DetectedProduct);
        Assert.Equal(TallyVersion.Unknown, status.SelectedProduct);
        Assert.Null(mgr.ActiveAdapter);

        // Company discovery works independently of product selection
        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.Single(companies);

        // Explicit TallyPrime selection
        var selected = await mgr.SelectProductAsync(TallyVersion.TallyPrime);
        Assert.Equal(TallyVersion.Unknown, selected.DetectedProduct);
        Assert.Equal(TallyVersion.TallyPrime, selected.SelectedProduct);
        Assert.NotNull(mgr.ActiveAdapter);
        Assert.Equal(TallyVersion.TallyPrime, mgr.ActiveAdapter!.SupportedVersion);

        // Disconnect clears selection
        await mgr.DisconnectAsync();
        Assert.Equal(TallyVersion.Unknown, mgr.GetConnectionStatus().SelectedProduct);
        Assert.Null(mgr.ActiveAdapter);
    }

    [Fact]
    public async Task SelectProductAsync_WhenAdapterValidationFails_DisablesActiveAdapterAndKeepsUnknown()
    {
        var callCount = 0;
        var client = CreateMockClient((_, _) =>
        {
            callCount++;
            if (callCount <= 2)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<ENVELOPE><UNKNOWN>1</UNKNOWN></ENVELOPE>", Encoding.UTF8, "application/xml")
                });
            }
            throw new HttpRequestException("Refused", new SocketException((int)SocketError.ConnectionRefused));
        });

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.Equal(TallyConnectionState.ConnectedUnknownProduct, status.State);

        var failedSelection = await mgr.SelectProductAsync(TallyVersion.TallyERP9);
        Assert.Equal(TallyVersion.Unknown, failedSelection.SelectedProduct);
        Assert.Equal(ErrorCodes.TallyConnectionFailed, failedSelection.LastErrorCode);
        Assert.Null(mgr.ActiveAdapter);
    }

    [LivePhase3Fact]
    public async Task Live_Phase3_WrongProduct_SelectErp9OnLiveTallyPrime_DoesNotSilentlySwitch()
    {
        using var mgr = new TallyConnectionManager();
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.True(status.State == TallyConnectionState.Connected || status.State == TallyConnectionState.ConnectedUnknownProduct);

        var selected = await mgr.SelectProductAsync(TallyVersion.TallyERP9);
        Assert.Equal(TallyVersion.TallyERP9, selected.SelectedProduct);
        Assert.IsType<FSS.Tally.ERP9.TallyErp9Adapter>(mgr.ActiveAdapter);

        var info = await mgr.ActiveAdapter!.DetectVersionAsync();
        Assert.NotEqual(TallyVersion.TallyERP9, info.Version);
        _output.WriteLine($"Wrong-product read-only DetectVersionAsync: IsConnected={info.IsConnected}, Version={info.Version}, Product={info.ProductName}");
        await mgr.DisconnectAsync();
    }

    [Fact]
    public async Task ConnectAsync_ConnectionRefused_ReturnsFaultedWithTallyNotRunning()
    {
        var client = CreateMockClient((_, _) =>
            throw new HttpRequestException("Refused", new SocketException((int)SocketError.ConnectionRefused)));

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000, maxRetries: 0);

        Assert.Equal(TallyConnectionState.Faulted, status.State);
        Assert.Equal(ErrorCodes.TallyNotRunning, status.LastErrorCode);
    }

    [Fact]
    public async Task ConnectAsync_Cancelled_ReturnsFaultedWithTallyCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var client = CreateMockClient((_, ct) => Task.FromCanceled<HttpResponseMessage>(ct));

        using var mgr = new TallyConnectionManager(client);
        var status = await mgr.ConnectAsync("127.0.0.1", 9000, maxRetries: 0, cts.Token);

        Assert.Equal(TallyConnectionState.Faulted, status.State);
        Assert.Equal(ErrorCodes.TallyCancelled, status.LastErrorCode);
    }

    [Fact]
    public async Task ReconnectAsync_AfterDisconnect_Succeeds()
    {
        var client = CreateMockClient((req, _) =>
        {
            var body = req.Content!.ReadAsStringAsync().Result;
            var xml = body.Contains("FSS_ProductInfo")
                ? "<ENVELOPE><FSS_PRODUCTNAME>TallyPrime</FSS_PRODUCTNAME><FSS_PRODUCTVERSION>4.1</FSS_PRODUCTVERSION></ENVELOPE>"
                : "<ENVELOPE><COMPANY><NAME>Acme Corp</NAME></COMPANY></ENVELOPE>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        });

        using var mgr = new TallyConnectionManager(client);
        await mgr.ConnectAsync("127.0.0.1", 9000);
        await mgr.DisconnectAsync();
        Assert.Equal(TallyConnectionState.Disconnected, mgr.GetConnectionStatus().State);

        var reconnected = await mgr.ReconnectAsync();
        Assert.Equal(TallyConnectionState.Connected, reconnected.State);
    }

    private sealed class LivePhase3FactAttribute : FactAttribute
    {
        public LivePhase3FactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("FSS_LIVE_TALLY_PHASE3"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = "Set FSS_LIVE_TALLY_PHASE3=true to run Phase 3 live TallyConnectionManager test against 127.0.0.1:9000.";
            }
        }
    }

    [LivePhase3Fact]
    public async Task Live_Phase3_TallyConnectionManager_ConnectDiscoverDisconnectReconnect()
    {
        using var mgr = new TallyConnectionManager();
        var status = await mgr.ConnectAsync("127.0.0.1", 9000);
        Assert.True(
            status.State == TallyConnectionState.Connected || status.State == TallyConnectionState.ConnectedUnknownProduct,
            $"Expected Connected or ConnectedUnknownProduct, got {status.State}: [{status.LastErrorCode}] {status.ErrorMessage}");

        var companies = await mgr.DiscoverLoadedCompaniesAsync();
        Assert.True(companies.Count > 0, "No loaded companies returned by TallyPrime at 127.0.0.1:9000.");

        await mgr.DisconnectAsync();
        Assert.Equal(TallyConnectionState.Disconnected, mgr.GetConnectionStatus().State);

        var reconnected = await mgr.ReconnectAsync();
        Assert.True(
            reconnected.State == TallyConnectionState.Connected || reconnected.State == TallyConnectionState.ConnectedUnknownProduct,
            $"Expected Connected or ConnectedUnknownProduct on reconnect, got {reconnected.State}");
        _output.WriteLine($"Connected state: {status.State}, DetectedProduct: {status.DetectedProduct}, LoadedCompanies: {companies.Count} [{string.Join(", ", companies.Select(c => c.Name))}]");
    }

    [LivePhase3Fact]
    public async Task Live_Phase3_Diagnostic_RawVersionProbe()
    {
        var reqXml = TdlDefinitions.BuildVersionProbeRequest();
        _output.WriteLine("=== REQUEST XML ===");
        _output.WriteLine(reqXml);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var content = new StringContent(reqXml, Encoding.UTF8, "application/xml");
        using var resp = await http.PostAsync("http://127.0.0.1:9000", content);
        var raw = await resp.Content.ReadAsStringAsync();
        var truncated = raw.Length > 20480 ? raw[..20480] + "\n...[TRUNCATED]" : raw;

        _output.WriteLine($"=== HTTP STATUS: {(int)resp.StatusCode} {resp.ReasonPhrase} ===");
        _output.WriteLine("=== RESPONSE XML ===");
        _output.WriteLine(truncated);

        var doc = TallyXmlClient.ParseSafe(raw);
        _output.WriteLine($"Root: <{doc.Root?.Name.LocalName}>");
        foreach (var el in doc.Root?.Elements() ?? [])
        {
            _output.WriteLine($"Child: <{el.Name.LocalName}> = {el.Value}");
        }
    }

    [LivePhase3Fact]
    public async Task Live_Phase3_Diagnostic_ProbeMatrix()
    {
        var probes = new (string Name, string Xml)[]
        {
            ("A_CompanyCollection", TdlDefinitions.BuildCompanyListRequest()),
            ("B_ExportData_Const", """
                <ENVELOPE>
                  <HEADER><TALLYREQUEST>Export Data</TALLYREQUEST></HEADER>
                  <BODY>
                    <EXPORTDATA>
                      <REQUESTDESC>
                        <REPORTNAME>FSS_ConstTest</REPORTNAME>
                        <STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT></STATICVARIABLES>
                      </REQUESTDESC>
                      <REQUESTDATA>
                        <TDL><TDLMESSAGE>
                          <REPORT NAME="FSS_ConstTest"><FORMS>FSS_ConstForm</FORMS></REPORT>
                          <FORM NAME="FSS_ConstForm"><PARTS>FSS_ConstPart</PARTS></FORM>
                          <PART NAME="FSS_ConstPart"><LINES>FSS_ConstLine</LINES></PART>
                          <LINE NAME="FSS_ConstLine"><FIELDS>FSS_ConstField</FIELDS></LINE>
                          <FIELD NAME="FSS_ConstField"><SET>"HELLO"</SET><XMLTAG>FSS_CONST</XMLTAG></FIELD>
                        </TDLMESSAGE></TDL>
                      </REQUESTDATA>
                    </EXPORTDATA>
                  </BODY>
                </ENVELOPE>
                """),
            ("C_ExportData_SysInfo", """
                <ENVELOPE>
                  <HEADER><TALLYREQUEST>Export Data</TALLYREQUEST></HEADER>
                  <BODY>
                    <EXPORTDATA>
                      <REQUESTDESC>
                        <REPORTNAME>FSS_SysInfoTest</REPORTNAME>
                        <STATICVARIABLES><SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT></STATICVARIABLES>
                      </REQUESTDESC>
                      <REQUESTDATA>
                        <TDL><TDLMESSAGE>
                          <REPORT NAME="FSS_SysInfoTest"><FORMS>FSS_SysInfoForm</FORMS></REPORT>
                          <FORM NAME="FSS_SysInfoForm"><PARTS>FSS_SysInfoPart</PARTS></FORM>
                          <PART NAME="FSS_SysInfoPart"><LINES>FSS_SysInfoLine</LINES></PART>
                          <LINE NAME="FSS_SysInfoLine"><FIELDS>FSS_SysInfoField</FIELDS></LINE>
                          <FIELD NAME="FSS_SysInfoField"><SET>$$SysInfo:ProductName</SET><XMLTAG>FSS_PRODUCTNAME</XMLTAG></FIELD>
                        </TDLMESSAGE></TDL>
                      </REQUESTDATA>
                    </EXPORTDATA>
                  </BODY>
                </ENVELOPE>
                """)
        };

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        foreach (var (name, xml) in probes)
        {
            using var content = new StringContent(xml, Encoding.UTF8, "application/xml");
            using var resp = await http.PostAsync("http://127.0.0.1:9000", content);
            var raw = await resp.Content.ReadAsStringAsync();
            var snippet = raw.Length > 1000 ? raw[..1000] + "..." : raw;
            _output.WriteLine($"=== {name} | HTTP {(int)resp.StatusCode} ===");
            _output.WriteLine(snippet);
        }
    }
}

using FSS.Connector.Core.Interfaces;
using FSS.Connector.Core.Models;
using FSS.Tally.ERP9;
using FSS.Tally.Prime;
using FSS.Tally.TDL;
using FSS.Tally.XML;

namespace FSS.Tally.Discovery;

public class TallyConnectionManager : IDisposable
{
    private readonly TallyXmlClient _xmlClient;
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private ITallyAdapter? _activeAdapter;
    private TallyConnectionStatus _status;

    public TallyConnectionManager(TallyXmlClient? xmlClient = null)
    {
        _xmlClient = xmlClient ?? new TallyXmlClient();
        _status = new TallyConnectionStatus(
            TallyConnectionState.Disconnected, "127.0.0.1", 9000,
            TallyVersion.Unknown, null, null, null, null, 0);
    }

    public TallyConnectionStatus GetConnectionStatus() => _status;
    public ITallyAdapter? ActiveAdapter => _activeAdapter;

    public async Task<TallyConnectionStatus> ConnectAsync(
        string host = "127.0.0.1",
        int port = 9000,
        int maxRetries = 1,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new TallyAdapterException(ErrorCodes.TallyConnectionFailed, "Host cannot be empty.", "Tally", "Connect");
        if (port is < 1 or > 65535)
            throw new TallyAdapterException(ErrorCodes.TallyConnectionFailed, $"Invalid port: {port}. Must be 1-65535.", "Tally", "Connect");

        var lockAcquired = false;
        try
        {
            await _connectLock.WaitAsync(cancellationToken);
            lockAcquired = true;
            _status = _status with { State = TallyConnectionState.Connecting, Host = host, Port = port, LastErrorCode = null, ErrorMessage = null };

            Exception? lastEx = null;
            for (var attempt = 0; attempt <= maxRetries; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var probeXml = await _xmlClient.SendXmlAsync(host, port, TdlDefinitions.BuildVersionProbeRequest(), "Tally", "DetectProduct", cancellationToken);
                    var doc = TallyXmlClient.ParseSafe(probeXml);
                    var lineError = doc.Descendants("LINEERROR").FirstOrDefault()?.Value;
                    if (!string.IsNullOrWhiteSpace(lineError))
                    {
                        _activeAdapter = null;
                        _status = new TallyConnectionStatus(
                            TallyConnectionState.Faulted, host, port, TallyVersion.Unknown,
                            null, _status.LastSuccessfulConnectionUtc,
                            ErrorCodes.TallyApplicationError,
                            $"Tally returned application error: {lineError}", 0);
                        return _status;
                    }

                    var rawUpper = doc.ToString().ToUpperInvariant();
                    ITallyAdapter? adapter = null;
                    var detected = TallyVersion.Unknown;
                    if (rawUpper.Contains("TALLYPRIME"))
                    {
                        detected = TallyVersion.TallyPrime;
                        adapter = new TallyPrimeAdapter(_xmlClient);
                    }
                    else if (rawUpper.Contains("ERP 9") || rawUpper.Contains("TALLY.ERP 9"))
                    {
                        detected = TallyVersion.TallyERP9;
                        adapter = new TallyErp9Adapter(_xmlClient);
                    }

                    if (adapter == null)
                    {
                        // Endpoint responded with valid XML, but product identification was inconclusive.
                        _activeAdapter = null;
                        var companyXml = await _xmlClient.SendXmlAsync(host, port, TdlDefinitions.BuildCompanyListRequest(), "Tally", "DiscoverCompanies", cancellationToken);
                        var companies = TallyXmlParser.ParseCompanies(companyXml);
                        _status = new TallyConnectionStatus(
                            TallyConnectionState.ConnectedUnknownProduct, host, port, TallyVersion.Unknown,
                            null, DateTime.UtcNow,
                            ErrorCodes.TallyVersionDetectionFailed,
                            "XML endpoint is responding, but product identification is inconclusive.", companies.Count);
                        return _status;
                    }

                    await adapter.ConnectAsync(host, port, cancellationToken);
                    _activeAdapter = adapter;

                    var loadedCompanies = await adapter.GetCompaniesAsync(cancellationToken);
                    _status = new TallyConnectionStatus(
                        TallyConnectionState.Connected, host, port, detected,
                        detected.ToString(), DateTime.UtcNow, null, null, loadedCompanies.Count);
                    return _status;
                }
                catch (TallyAdapterException ex)
                {
                    lastEx = ex;
                    if (ex.ErrorCode == ErrorCodes.TallyCancelled) break;
                }
                catch (OperationCanceledException ex)
                {
                    lastEx = new TallyAdapterException(ErrorCodes.TallyCancelled, "Connection cancelled.", "Tally", "Connect", ex);
                    break;
                }
            }

            var errCode = (lastEx as TallyAdapterException)?.ErrorCode ?? ErrorCodes.TallyConnectionFailed;
            _status = new TallyConnectionStatus(
                TallyConnectionState.Faulted, host, port, TallyVersion.Unknown,
                null, _status.LastSuccessfulConnectionUtc, errCode, lastEx?.Message ?? "Connection failed.", 0);
            return _status;
        }
        catch (OperationCanceledException)
        {
            _activeAdapter = null;
            _status = new TallyConnectionStatus(
                TallyConnectionState.Faulted, host, port, TallyVersion.Unknown,
                null, _status.LastSuccessfulConnectionUtc, ErrorCodes.TallyCancelled, "Connection cancelled.", 0);
            return _status;
        }
        finally
        {
            if (lockAcquired) _connectLock.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        if (_activeAdapter != null)
            await _activeAdapter.DisconnectAsync(cancellationToken);
        _activeAdapter = null;
        _status = _status with
        {
            State = TallyConnectionState.Disconnected,
            LoadedCompaniesCount = 0,
            SelectedProduct = TallyVersion.Unknown
        };
    }

    public async Task<TallyConnectionStatus> SelectProductAsync(TallyVersion selectedProduct, CancellationToken cancellationToken = default)
    {
        if (_status.State != TallyConnectionState.Connected && _status.State != TallyConnectionState.ConnectedUnknownProduct)
            throw new TallyAdapterException(ErrorCodes.TallyNotRunning, "Connect to Tally before selecting a product.", "Tally", "SelectProduct");
        if (selectedProduct == TallyVersion.Unknown)
            throw new TallyAdapterException(ErrorCodes.TallyOperationUnsupported, "Selected product must be TallyPrime or TallyERP9.", "Tally", "SelectProduct");

        ITallyAdapter candidate = selectedProduct == TallyVersion.TallyPrime
            ? new TallyPrimeAdapter(_xmlClient)
            : new TallyErp9Adapter(_xmlClient);

        var ok = await candidate.ConnectAsync(_status.Host, _status.Port, cancellationToken);
        if (!ok)
        {
            _activeAdapter = null;
            _status = _status with
            {
                SelectedProduct = TallyVersion.Unknown,
                LastErrorCode = ErrorCodes.TallyConnectionFailed,
                ErrorMessage = $"Selected adapter ({selectedProduct}) failed validation."
            };
            return _status;
        }

        _activeAdapter = candidate;
        _status = _status with
        {
            SelectedProduct = selectedProduct,
            LastErrorCode = null,
            ErrorMessage = $"User confirmed product: {selectedProduct} (DetectedProduct remains {_status.DetectedProduct})."
        };
        return _status;
    }

    public Task<TallyConnectionStatus> ReconnectAsync(int maxRetries = 1, CancellationToken cancellationToken = default)
        => ConnectAsync(_status.Host, _status.Port, maxRetries, cancellationToken);

    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
        => _activeAdapter != null && await _activeAdapter.TestConnectionAsync(cancellationToken);

    public async Task<IReadOnlyList<TallyCompanyInfo>> DiscoverLoadedCompaniesAsync(CancellationToken cancellationToken = default)
    {
        if (_status.State != TallyConnectionState.Connected && _status.State != TallyConnectionState.ConnectedUnknownProduct)
            throw new TallyAdapterException(ErrorCodes.TallyNotRunning, "Not connected to a Tally instance.", "Tally", "DiscoverLoadedCompanies");

        IReadOnlyList<TallyCompany> companies;
        if (_activeAdapter != null)
        {
            companies = await _activeAdapter.GetCompaniesAsync(cancellationToken);
        }
        else
        {
            var resp = await _xmlClient.SendXmlAsync(_status.Host, _status.Port, TdlDefinitions.BuildCompanyListRequest(), "Tally", "DiscoverLoadedCompanies", cancellationToken);
            companies = TallyXmlParser.ParseCompanies(resp);
        }

        var result = companies.Select(c => new TallyCompanyInfo(
            Name: c.Name,
            Identifier: string.Equals(c.Guid, c.Name, StringComparison.Ordinal) ? null : c.Guid,
            ProductVersion: _activeAdapter?.SupportedVersion ?? TallyVersion.Unknown,
            IsLoaded: true,
            BooksFrom: c.BooksFrom,
            Gstin: c.Gstin
        )).ToList();

        _status = _status with { LoadedCompaniesCount = result.Count };
        return result;
    }

    public void Dispose() => _connectLock.Dispose();
}

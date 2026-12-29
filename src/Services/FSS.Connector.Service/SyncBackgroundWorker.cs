using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using FSS.Connector.Core.Models;
using FSS.Infrastructure.API;
using FSS.Infrastructure.Logging;
using FSS.Sync.Engine;
using FSS.Sync.Engine.Models;
using FSS.Tally.Discovery;
using Microsoft.Extensions.Hosting;

using System.Runtime.CompilerServices;
[assembly: InternalsVisibleTo("FSS.Connector.Tests")]

namespace FSS.Connector.Service;

public class SyncBackgroundWorker : BackgroundService
{
    private readonly Serilog.ILogger _logger = ConnectorLoggerFactory.CreateLogger();
    private readonly ConnectorConfigStore _configStore;
    private readonly SyncHistoryStore _historyStore;
    private readonly AutomaticReverseSyncCoordinator? _reverseSyncCoordinator;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private readonly SemaphoreSlim _tokenRefreshLock = new(1, 1);

    public SyncBackgroundWorker(
        ConnectorConfigStore configStore,
        SyncHistoryStore historyStore,
        AutomaticReverseSyncCoordinator reverseSyncCoordinator)
    {
        _configStore = configStore ?? throw new ArgumentNullException(nameof(configStore));
        _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
        _reverseSyncCoordinator = reverseSyncCoordinator ?? throw new ArgumentNullException(nameof(reverseSyncCoordinator));
        if (!System.Diagnostics.Trace.Listeners.OfType<SerilogTraceListener>().Any())
        {
            System.Diagnostics.Trace.Listeners.Add(new SerilogTraceListener(_logger));
        }
    }

    private sealed class SerilogTraceListener(Serilog.ILogger logger) : System.Diagnostics.TraceListener
    {
        public override void Write(string? message) { }
        public override void WriteLine(string? message)
        {
            if (!string.IsNullOrWhiteSpace(message))
                logger.Information("{TraceMessage}", message);
        }
    }

    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var cfg = _configStore.Load();
        if (!cfg.AutoSyncEnabled)
        {
            _logger.Information("Auto-sync skipped: disabled.");
            return false;
        }

        if (_reverseSyncCoordinator is not null && !string.IsNullOrWhiteSpace(cfg.CustomerApiBaseUrl))
        {
            try
            {
                var apiCfg = _configStore.BuildCustomerApiConfig(cfg, requireHttps: false);
                if (apiCfg is null)
                {
                    _logger.Warning("Automatic reverse sync skipped: Customer API configuration incomplete.");
                }
                else
                {
                    var revResult = await _reverseSyncCoordinator.RunIncrementalCycleAsync(
                        apiCfg, cfg.SelectedCompany ?? string.Empty, 1, cancellationToken);
                    _logger.Information("Automatic reverse sync cycle completed: {Status} (Ledgers={Ledgers}, Vouchers={Vouchers})",
                        revResult.Status, revResult.LedgersPushed, revResult.VouchersPushed);
                }
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Automatic reverse sync cycle failed; continuing.");
            }
        }

        return await ExecuteSyncCoreAsync(cfg, cancellationToken);
    }

    public async Task<(bool Started, bool Succeeded, string Message)> RunManualOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!await _syncLock.WaitAsync(0, cancellationToken))
        {
            return (false, false, "SYNC_BUSY");
        }
        try
        {
            var cfg = _configStore.Load();
            var ok = await ExecuteSyncCoreAsync(cfg, cancellationToken, bypassLock: true);
            return (true, ok, ok ? "SYNC_COMPLETED" : "SYNC_FAILED");
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task<bool> ExecuteSyncCoreAsync(ConnectorSettings cfg, CancellationToken cancellationToken, bool bypassLock = false)
    {
        if (!bypassLock && !await _syncLock.WaitAsync(0, cancellationToken))
        {
            _logger.Information("Sync skipped: another execution is already in progress.");
            return false;
        }
        try
        {
            if (string.IsNullOrWhiteSpace(cfg.SelectedCompany) || cfg.SelectedProduct == TallyVersion.Unknown)
            {
                _logger.Information("Sync skipped: company or Tally product not configured.");
                return false;
            }

        using var mgr = new TallyConnectionManager();
        var conn = await mgr.ConnectAsync("127.0.0.1", 9000, 1, cancellationToken);
        if (conn.State == TallyConnectionState.ConnectedUnknownProduct)
            await mgr.SelectProductAsync(cfg.SelectedProduct, cancellationToken);

        if (mgr.ActiveAdapter == null)
        {
            _logger.Warning("Auto-sync skipped: Tally adapter not active ({Code}).", conn.LastErrorCode);
            return false;
        }

        var api = new CloudApiClient(cfg.ApiBaseUrl);
        var customerApi = new CustomerDataApiClient();
        var token = _configStore.GetDecryptedToken(cfg);
        if (!string.IsNullOrEmpty(token)) api.SetBearerToken(token);

        var orchestrator = new SyncOrchestrator(
            mgr,
            api,
            customerDataApi: customerApi,
            customerConfigResolver: () => _configStore.BuildCustomerApiConfig(cfg));
            var result = await ExecuteWithRefreshAsync(
                api,
                cfg,
                token,
                () => orchestrator.ExecuteAsync(cfg.SelectedCompany, cfg.Direction, cancellationToken: cancellationToken),
                cancellationToken);

            _historyStore.Append(result);
            _logger.Information("Sync {JobId} finished with status {Status}.", result.JobId, result.Status);
            return result.Status == SyncStatus.Completed;
        }
        finally
        {
            if (!bypassLock) _syncLock.Release();
        }
    }

    internal async Task<SyncJobResult> ExecuteWithRefreshAsync(
        CloudApiClient api,
        ConnectorSettings cfg,
        string? initialToken,
        Func<Task<SyncJobResult>> executeSync,
        CancellationToken cancellationToken = default)
    {
        var result = await executeSync();
        if (result.Status == SyncStatus.Failed &&
            (result.ErrorMessage?.Contains("401", StringComparison.OrdinalIgnoreCase) == true ||
             result.ErrorMessage?.Contains("authentication failed", StringComparison.OrdinalIgnoreCase) == true) &&
            result.ErrorMessage?.Contains("Customer", StringComparison.OrdinalIgnoreCase) != true)
        {
            string? renewedToken = null;
            await _tokenRefreshLock.WaitAsync(cancellationToken);
            try
            {
                var latestCfg = _configStore.Load();
                var latestAccess = _configStore.GetDecryptedToken(latestCfg);
                if (!string.IsNullOrWhiteSpace(latestAccess) && !string.Equals(latestAccess, initialToken, StringComparison.Ordinal))
                {
                    renewedToken = latestAccess;
                }
                else
                {
                    var refreshToken = _configStore.GetDecryptedRefreshToken(latestCfg);
                    if (string.IsNullOrWhiteSpace(refreshToken))
                    {
                        _logger.Warning("Platform token refresh skipped: RELOGIN_REQUIRED (no refresh token).");
                    }
                    else
                    {
                        var refreshed = await api.RefreshSessionAsync(refreshToken, cancellationToken);
                        if (refreshed is null)
                        {
                            _logger.Warning("Platform token refresh failed: RELOGIN_REQUIRED.");
                        }
                        else
                        {
                            _configStore.SavePlatformSession(refreshed.Value.AccessToken, refreshed.Value.RefreshToken);
                            renewedToken = refreshed.Value.AccessToken;
                        }
                    }
                }
            }
            finally
            {
                _tokenRefreshLock.Release();
            }

            if (!string.IsNullOrWhiteSpace(renewedToken))
            {
                api.SetBearerToken(renewedToken);
                result = await executeSync();
            }
        }

        return result;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.Information("FSS Tally Connector Background Service started.");
        _ = Task.Run(() => RunIpcServerAsync(stoppingToken), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in background sync cycle.");
            }

            var delay = ResolveAutoSyncDelay(_configStore.Load());
            _logger.Information("Next auto-sync cycle scheduled in {DelaySeconds}s.", (int)delay.TotalSeconds);
            await Task.Delay(delay, stoppingToken);
        }
        _logger.Information("FSS Tally Connector Background Service stopped.");
    }

    internal static TimeSpan ResolveAutoSyncDelay(ConnectorSettings cfg)
    {
        if (cfg.IntervalSeconds is > 0)
        {
            return TimeSpan.FromSeconds(Math.Max(10, cfg.IntervalSeconds.Value));
        }
        return TimeSpan.FromMinutes(Math.Max(1, cfg.IntervalMinutes));
    }

    public static string CheckAuthStatus(ConnectorConfigStore configStore)
    {
        try
        {
            var cfg = configStore.Load();
            if (string.IsNullOrWhiteSpace(cfg.EncryptedAccessToken))
            {
                return "AUTH_CHECK|TOKEN_MISSING";
            }

            var token = configStore.GetDecryptedToken(cfg);
            return string.IsNullOrWhiteSpace(token)
                ? "AUTH_CHECK|DECRYPTION_FAILED"
                : "AUTH_CHECK|TOKEN_DECRYPTED";
        }
        catch
        {
            return "AUTH_CHECK|DECRYPTION_FAILED";
        }
    }

    public async Task<string> RunBootstrapOnlyAsync(CancellationToken cancellationToken = default)
    {
        var cfg = _configStore.Load();
        if (string.IsNullOrWhiteSpace(cfg.SelectedCompany))
        {
            return "BOOTSTRAP_ONLY|FAILED|REASON=NOT_CONFIGURED";
        }

        var result = await _reverseSyncCoordinator!.BootstrapOnlyAsync(cfg.SelectedCompany, cancellationToken);
        if (!result.Succeeded)
        {
            return $"BOOTSTRAP_ONLY|FAILED|REASON={result.Status}";
        }
        return $"BOOTSTRAP_ONLY|{result.Status}|WRITES=0";
    }

    public async Task<string> RunDryRunAsync(CancellationToken cancellationToken = default)
    {
        var cfg = _configStore.Load();
        if (string.IsNullOrWhiteSpace(cfg.SelectedCompany))
        {
            return "DRY_RUN|NOT_CONFIGURED|WRITES=0";
        }
        var customerCfg = _configStore.BuildCustomerApiConfig(cfg);
        if (customerCfg == null)
        {
            return $"DRY_RUN|COMPANY={cfg.SelectedCompany}|API=NOT_CONFIGURED|WRITES=0";
        }
        var api = new CustomerDataApiClient();
        var status = await api.ValidateConnectionAsync(customerCfg, cancellationToken);
        return $"DRY_RUN|COMPANY={cfg.SelectedCompany}|API={status.Status}|AUTO={cfg.AutoSyncEnabled}|WRITES=0";
    }

    private async Task RunIpcServerAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var ps = new PipeSecurity();
                ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));

                using var server = NamedPipeServerStreamAcl.Create(
                    "FSSTallyConnectorService_IPC",
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    4096, 4096, ps);

                await server.WaitForConnectionAsync(stoppingToken);
                var connId = Guid.NewGuid().ToString("N")[..8];
                _logger.Information("IPC[{ConnId}] client connected.", connId);
                using var reqCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                reqCts.CancelAfter(TimeSpan.FromSeconds(5));
                var buf = new byte[4096];
                var bytesRead = await server.ReadAsync(buf, reqCts.Token);
                var cmd = Encoding.UTF8.GetString(buf, 0, bytesRead).Trim('\uFEFF', ' ', '\r', '\n', '\t');
                if (cmd.Length > 256) cmd = cmd[..256];
                cmd = cmd.ToUpperInvariant();
                _logger.Information("IPC[{ConnId}] command={Cmd}", connId, cmd);

                string reply;
                if (cmd == "STATUS")
                {
                    var cfg = _configStore.Load();
                    var busy = _syncLock.CurrentCount == 0;
                    reply = $"STATUS|RUNNING|AUTO={cfg.AutoSyncEnabled}|BUSY={busy}";
                }
                else if (cmd == "HISTORY")
                {
                    var latest = _historyStore.LoadAll().FirstOrDefault();
                    reply = latest == null ? "HISTORY|NONE" : $"HISTORY|{latest.JobId}|{latest.Status}|{latest.CompletedAtUtc:O}";
                }
                else if (cmd == "BOOTSTRAP_ONLY")
                {
                    reply = await RunBootstrapOnlyAsync(stoppingToken);
                }
                else if (cmd == "SYNC_NOW")
                {
                    var (_, _, msg) = await RunManualOnceAsync(stoppingToken);
                    reply = msg;
                }
                else if (cmd == "DRY_RUN")
                {
                    reply = await RunDryRunAsync(reqCts.Token);
                }
                else if (cmd == "AUTH_CHECK")
                {
                    reply = CheckAuthStatus(_configStore);
                }
                else
                {
                    reply = "INVALID_COMMAND";
                }
                var outBytes = Encoding.UTF8.GetBytes(reply + "\n");
                await server.WriteAsync(outBytes, reqCts.Token);
                await server.FlushAsync(reqCts.Token);
                _logger.Information("IPC[{ConnId}] response written and flushed.", connId);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Warning("IPC server error: {Message}", ex.Message);
            }
        }
    }
}

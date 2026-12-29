using System.Collections.Concurrent;
using System.Text.Json;
using FSS.Connector.Core.Models;
using FSS.Infrastructure.API;
using FSS.Sync.Engine.Models;
using FSS.Tally.Discovery;
using FSS.Tally.XML;

namespace FSS.Sync.Engine;

public class SyncOrchestrator
{
    private readonly TallyConnectionManager _connectionManager;
    private readonly CloudApiClient _apiClient;
    private readonly ICustomerDataApiProvider? _customerDataApi;
    private readonly Func<CustomerApiConfig?>? _customerConfigResolver;
    private readonly MasterDataExtractionService _masterExtractor;
    private readonly VoucherExtractionService _voucherExtractor;
    private readonly MasterImportService _masterImporter;
    private readonly VoucherImportService _voucherImporter;
    private readonly SyncRetryPolicy _retryPolicy;
    private readonly string _checkpointPath;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _companyLocks = new(StringComparer.OrdinalIgnoreCase);
    public bool IsPaused { get; private set; }

    public void Pause() => IsPaused = true;
    public void Resume() => IsPaused = false;

    public SyncOrchestrator(
        TallyConnectionManager connectionManager,
        CloudApiClient apiClient,
        TallyXmlClient? xmlClient = null,
        SyncRetryPolicy? retryPolicy = null,
        string? checkpointPath = null,
        ICustomerDataApiProvider? customerDataApi = null,
        Func<CustomerApiConfig?>? customerConfigResolver = null)
    {
        _connectionManager = connectionManager;
        _apiClient = apiClient;
        _customerDataApi = customerDataApi;
        _customerConfigResolver = customerConfigResolver;
        _masterExtractor = new MasterDataExtractionService(connectionManager, xmlClient);
        _voucherExtractor = new VoucherExtractionService(connectionManager, xmlClient);
        _masterImporter = new MasterImportService(connectionManager, _masterExtractor, xmlClient);
        _voucherImporter = new VoucherImportService(connectionManager, _voucherExtractor, xmlClient);
        _retryPolicy = retryPolicy ?? new SyncRetryPolicy();
        _checkpointPath = checkpointPath ?? Path.Combine(@"C:\ProgramData\FSS\TallyConnector", "sync_checkpoints.json");
    }

    public async Task<SyncJobResult> ExecuteAsync(
        string companyName,
        SyncDirection direction,
        SyncEntityType entityType = SyncEntityType.All,
        DuplicatePolicy duplicatePolicy = DuplicatePolicy.SkipExisting,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var jobId = $"sync-{Guid.NewGuid():N}";
        var started = DateTime.UtcNow;

        if (IsPaused)
            return new SyncJobResult(jobId, companyName, direction, SyncStatus.Pending, 0, 0, 0, 0, 0, [],
                null, "Synchronization is paused.", started, DateTime.UtcNow);

        if (string.IsNullOrWhiteSpace(companyName))
            return new SyncJobResult(jobId, companyName, direction, SyncStatus.Failed, 0, 0, 0, 0, 1, [],
                ErrorCodes.CompanyNotLoaded, "Company name is required.", started, DateTime.UtcNow);

        if (_connectionManager.ActiveAdapter == null)
            return new SyncJobResult(jobId, companyName, direction, SyncStatus.Failed, 0, 0, 0, 0, 1, [],
                ErrorCodes.TallyOperationUnsupported, "Active Tally adapter is not confirmed.", started, DateTime.UtcNow);

        var companyLock = _companyLocks.GetOrAdd(companyName, _ => new SemaphoreSlim(1, 1));
        var lockAcquired = false;
        CrossProcessCompanyLock? crossProcessLock = null;
        try
        {
            await companyLock.WaitAsync(cancellationToken);
            lockAcquired = true;
            crossProcessLock = new CrossProcessCompanyLock(companyName);
            if (!crossProcessLock.TryAcquire(TimeSpan.FromSeconds(5)))
            {
                return new SyncJobResult(jobId, companyName, direction, SyncStatus.Failed, 0, 0, 0, 0, 1, [],
                    ErrorCodes.SyncConflict, "Another process is already synchronizing this company.", started, DateTime.UtcNow);
            }
            int exported = 0, imported = 0, skipped = 0, conflictsCount = 0, failed = 0;
            var conflicts = new List<SyncConflict>();

            var from = fromDate ?? DateTime.Today.AddMonths(-1);
            var to = toDate ?? DateTime.Today;

            if (direction is SyncDirection.TallyToCloud or SyncDirection.Bidirectional)
            {
                if (entityType is SyncEntityType.Masters or SyncEntityType.All)
                {
                    var groupsRes = await _masterExtractor.ExtractAsync(new MasterDataRequest(companyName, MasterDataType.Groups), cancellationToken);
                    var ledgersRes = await _masterExtractor.ExtractAsync(new MasterDataRequest(companyName, MasterDataType.Ledgers), cancellationToken);
                    var unitsRes = await _masterExtractor.ExtractAsync(new MasterDataRequest(companyName, MasterDataType.Units), cancellationToken);
                    var itemsRes = await _masterExtractor.ExtractAsync(new MasterDataRequest(companyName, MasterDataType.StockItems), cancellationToken);

                    var bundle = new TallyMasterBundle(
                        groupsRes.Records.OfType<TallyGroup>().ToList(),
                        ledgersRes.Records.OfType<TallyLedger>().ToList(),
                        unitsRes.Records.OfType<TallyUnit>().ToList(),
                        itemsRes.Records.OfType<TallyStockItem>().ToList());

                    var customerCfg = _customerConfigResolver?.Invoke();
                    if (_customerDataApi != null && customerCfg == null)
                    {
                        throw new InvalidOperationException("Customer Data API is not configured. Configure it in Settings.");
                    }
                    var companyGuid = (await _connectionManager.DiscoverLoadedCompaniesAsync(cancellationToken))
                        .FirstOrDefault(c => string.Equals(c.Name, companyName, StringComparison.OrdinalIgnoreCase))?.Identifier;
                    var pushed = _customerDataApi != null && customerCfg != null
                        ? await ExecuteWithRetryAsync(() => _customerDataApi.PushMastersAsync(customerCfg, new { companyName, companyGuid, bundle }, cancellationToken), cancellationToken)
                        : await ExecuteWithRetryAsync(() => _apiClient.PushMastersAsync(bundle, cancellationToken), cancellationToken);
                    if (pushed)
                        exported += bundle.Groups.Count + bundle.Ledgers.Count + bundle.Units.Count + bundle.StockItems.Count;
                    else
                        failed++;
                }

                if (entityType is SyncEntityType.Vouchers or SyncEntityType.All)
                {
                    var vRes = await _voucherExtractor.ExtractAsync(new VoucherExtractionRequest(companyName, from, to), cancellationToken);
                    if (vRes.Success && vRes.Vouchers.Count > 0)
                    {
                        var customerCfg = _customerConfigResolver?.Invoke();
                        var companyGuid = (await _connectionManager.DiscoverLoadedCompaniesAsync(cancellationToken))
                            .FirstOrDefault(c => string.Equals(c.Name, companyName, StringComparison.OrdinalIgnoreCase))?.Identifier;
                        var pushed = _customerDataApi != null && customerCfg != null
                            ? await ExecuteWithRetryAsync(() => _customerDataApi.PushVouchersAsync(customerCfg, new { companyName, companyGuid, vouchers = vRes.Vouchers }, cancellationToken), cancellationToken)
                            : await ExecuteWithRetryAsync(() => _apiClient.PushVouchersAsync(vRes.Vouchers, cancellationToken), cancellationToken);
                        if (pushed) exported += vRes.Vouchers.Count;
                        else failed += vRes.Vouchers.Count;
                    }
                    else if (!vRes.Success)
                    {
                        failed++;
                    }
                }
            }

            if (direction is SyncDirection.CloudToTally or SyncDirection.Bidirectional)
            {
                if (entityType is SyncEntityType.Masters or SyncEntityType.All)
                {
                    System.Diagnostics.Trace.TraceInformation($"Pulling pending masters for company {companyName}.");
                    var cloudMasters = await _apiClient.PullMastersAsync(companyName, 1, 100, cancellationToken);
                    System.Diagnostics.Trace.TraceInformation($"PullMastersAsync returned {cloudMasters.Count} record(s) for company {companyName}.");
                    if (cloudMasters.Count > 0)
                    {
                        var mRes = await _masterImporter.ImportAsync(new MasterImportRequest(companyName, cloudMasters, duplicatePolicy), cancellationToken);
                        System.Diagnostics.Trace.TraceInformation($"MasterImporter result: Imported={mRes.ImportedCount}, Skipped={mRes.SkippedCount}, Conflict={mRes.ConflictCount}, Failed={mRes.FailedCount}.");
                        imported += mRes.ImportedCount;
                        skipped += mRes.SkippedCount;
                        conflictsCount += mRes.ConflictCount;
                        failed += mRes.FailedCount;
                        conflicts.AddRange(mRes.Items.Where(i => i.Status == "Conflict")
                            .Select(i => new SyncConflict(i.MasterType.ToString(), i.ApiRecordId, i.ErrorMessage ?? "Conflict", DateTime.UtcNow)));
                    }
                }

                if (entityType is SyncEntityType.Vouchers or SyncEntityType.All)
                {
                    var cloudVouchers = await _apiClient.PullVouchersAsync(companyName, 1, 100, cancellationToken);
                    if (cloudVouchers.Count > 0)
                    {
                        var vRes = await _voucherImporter.ImportAsync(new VoucherImportRequest(companyName, cloudVouchers, duplicatePolicy), cancellationToken);
                        imported += vRes.ImportedCount;
                        skipped += vRes.SkippedCount;
                        conflictsCount += vRes.ConflictCount;
                        failed += vRes.FailedCount;
                        conflicts.AddRange(vRes.Items.Where(i => i.Status == "Conflict")
                            .Select(i => new SyncConflict(i.VoucherType, i.ApiVoucherId, i.ErrorMessage ?? "Conflict", DateTime.UtcNow)));
                    }
                }
            }

            SaveCheckpoint(new SyncCheckpoint(companyName, direction, DateTime.UtcNow, exported, imported));

            var finalStatus = failed > 0 ? SyncStatus.Failed : (conflictsCount > 0 ? SyncStatus.Conflict : SyncStatus.Completed);
            return new SyncJobResult(jobId, companyName, direction, finalStatus, exported, imported, skipped, conflictsCount, failed, conflicts,
                null, null, started, DateTime.UtcNow);
        }
        catch (OperationCanceledException ex)
        {
            return new SyncJobResult(jobId, companyName, direction, SyncStatus.Failed, 0, 0, 0, 0, 1, [],
                ErrorCodes.TallyCancelled, ex.Message, started, DateTime.UtcNow);
        }
        catch (TallyAdapterException ex)
        {
            return new SyncJobResult(jobId, companyName, direction, SyncStatus.Failed, 0, 0, 0, 0, 1, [],
                ex.ErrorCode, ex.Message, started, DateTime.UtcNow);
        }
        finally
        {
            crossProcessLock?.Dispose();
            if (lockAcquired) companyLock.Release();
        }
    }

    private async Task<bool> ExecuteWithRetryAsync(Func<Task<bool>> action, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt <= _retryPolicy.MaxRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await action()) return true;
            }
            catch (HttpRequestException) when (attempt < _retryPolicy.MaxRetries) { }

            if (attempt < _retryPolicy.MaxRetries)
                await Task.Delay(_retryPolicy.BaseDelayMs * (1 << attempt), cancellationToken);
        }
        return false;
    }

    private void SaveCheckpoint(SyncCheckpoint checkpoint)
    {
        try
        {
            var dir = Path.GetDirectoryName(_checkpointPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_checkpointPath, JsonSerializer.Serialize(checkpoint));
        }
        catch { /* non-fatal checkpoint write */ }
    }
}

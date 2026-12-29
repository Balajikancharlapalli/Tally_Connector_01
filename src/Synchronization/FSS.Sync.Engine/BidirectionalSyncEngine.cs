using System.Collections.Concurrent;
using System.Text.Json;
using FSS.Connector.Core.Interfaces;
using FSS.Connector.Core.Models;
using FSS.Infrastructure.API;

namespace FSS.Sync.Engine;

public class BidirectionalSyncEngine
{
    private readonly ITallyAdapter _tallyAdapter;
    private readonly CloudApiClient _apiClient;
    private readonly string _queueFilePath;
    private readonly ConcurrentDictionary<string, SyncRecord> _records = new();
    private readonly SemaphoreSlim _companyLock = new(1, 1);

    public bool IsPaused { get; private set; }

    public BidirectionalSyncEngine(
        ITallyAdapter tallyAdapter,
        CloudApiClient apiClient,
        string? queueFilePath = null)
    {
        _tallyAdapter = tallyAdapter;
        _apiClient = apiClient;
        _queueFilePath = queueFilePath ?? Path.Combine(
            @"C:\ProgramData\FSS\TallyConnector",
            "sync_queue.json");
        LoadQueue();
    }

    public void Pause() => IsPaused = true;
    public void Resume() => IsPaused = false;

    public async Task<SyncDashboardSnapshot> RunTallyToCloudAsync(
        string customerId,
        string companyName,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default)
    {
        if (IsPaused)
            return GetSnapshot(companyName, true, false);

        await _companyLock.WaitAsync(cancellationToken);
        try
        {
            var masters = await _tallyAdapter.ExportMastersAsync(companyName, null, cancellationToken);
            await _apiClient.PushMastersAsync(masters, cancellationToken);

            var vouchers = await _tallyAdapter.ExportVouchersAsync(companyName, fromDate, toDate, null, cancellationToken);
            foreach (var v in vouchers)
            {
                var integrationId = $"{customerId}:{companyName}:VOUCHER:{v.Guid}";
                if (_records.ContainsKey(integrationId)) continue; // Duplicate prevention

                _records[integrationId] = new SyncRecord
                {
                    CustomerId = customerId,
                    CompanyId = companyName,
                    IntegrationId = integrationId,
                    SourceSystem = "TALLY",
                    SourceRecordId = v.Guid,
                    RecordType = "VOUCHER",
                    OperationType = OperationType.Create,
                    SyncStatus = SyncStatus.Completed
                };
            }

            if (vouchers.Count > 0)
                await _apiClient.PushVouchersAsync(vouchers, cancellationToken);

            PersistQueue();
            return GetSnapshot(companyName, true, true);
        }
        finally
        {
            _companyLock.Release();
        }
    }

    public SyncDashboardSnapshot GetSnapshot(string? companyName, bool tallyConnected, bool apiConnected)
    {
        var all = _records.Values.ToList();
        return new SyncDashboardSnapshot(
            TallyConnected: tallyConnected,
            TallyVersion: _tallyAdapter.SupportedVersion,
            SelectedCompany: companyName,
            ApiConnected: apiConnected,
            DatabaseConnected: apiConnected,
            LastSuccessfulSyncUtc: all.Where(r => r.SyncStatus == SyncStatus.Completed).Select(r => (DateTime?)r.ModifiedTimestamp).Max(),
            NextScheduledSyncUtc: IsPaused ? null : DateTime.UtcNow.AddMinutes(5),
            TotalExportedRecords: all.Count(r => r.SourceSystem == "TALLY" && r.SyncStatus == SyncStatus.Completed),
            TotalImportedRecords: all.Count(r => r.SourceSystem == "CLOUD" && r.SyncStatus == SyncStatus.Completed),
            PendingRecords: all.Count(r => r.SyncStatus == SyncStatus.Pending),
            FailedRecords: all.Count(r => r.SyncStatus == SyncStatus.Failed),
            IsPaused: IsPaused
        );
    }

    private void LoadQueue()
    {
        if (!File.Exists(_queueFilePath)) return;
        try
        {
            var json = File.ReadAllText(_queueFilePath);
            var items = JsonSerializer.Deserialize<List<SyncRecord>>(json);
            if (items == null) return;
            foreach (var item in items)
                _records[item.IntegrationId] = item;
        }
        catch { /* ignore corrupt queue on startup */ }
    }

    private void PersistQueue()
    {
        var dir = Path.GetDirectoryName(_queueFilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_queueFilePath, JsonSerializer.Serialize(_records.Values.ToList()));
    }
}

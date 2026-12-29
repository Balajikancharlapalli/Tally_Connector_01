using FSS.Infrastructure.API;

namespace FSS.Sync.Engine;

public sealed record ReverseLedgerCandidate(
    string Name,
    string TallyGuid,
    string Parent,
    decimal OpeningBalance,
    long AlterId,
    string SourceSystem = "TALLY");

public sealed record ReverseVoucherCandidate(
    string VoucherNumber,
    string VoucherType,
    string Date,
    string TallyGuid,
    decimal TotalAmount,
    long AlterId,
    IReadOnlyList<object> Entries,
    string SourceSystem = "TALLY");

public sealed record ReverseSyncCycleResult(
    bool Succeeded,
    int LedgersPushed,
    int VouchersPushed,
    int SkippedOrConflicted,
    string Status,
    string? ErrorMessage = null);

public interface ITallyReverseSource
{
    Task<(string CompanyName, string CompanyGuid)> GetActiveCompanyAsync(CancellationToken ct = default);
    Task<long> GetMaxLedgerAlterIdAsync(string companyName, CancellationToken ct = default);
    Task<long> GetMaxVoucherAlterIdAsync(string companyName, CancellationToken ct = default);
    Task<IReadOnlyList<ReverseLedgerCandidate>> GetChangedLedgersAsync(string companyName, long afterAlterId, CancellationToken ct = default);
    Task<IReadOnlyList<ReverseVoucherCandidate>> GetChangedVouchersAsync(string companyName, long afterAlterId, CancellationToken ct = default);
}

public interface IReverseCustomerApiClient
{
    Task<bool> PushMastersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default);
    Task<bool> PushVouchersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default);
}

public sealed class CustomerDataApiReverseAdapter : IReverseCustomerApiClient
{
    private readonly CustomerDataApiClient _inner;
    public CustomerDataApiReverseAdapter(CustomerDataApiClient inner) => _inner = inner;
    public Task<bool> PushMastersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default)
        => _inner.PushMastersAsync(config, payload, ct);
    public Task<bool> PushVouchersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default)
        => _inner.PushVouchersAsync(config, payload, ct);
}

public sealed class AutomaticReverseSyncCoordinator
{
    private readonly ITallyReverseSource _tallySource;
    private readonly IReverseCustomerApiClient _customerApi;
    private readonly ReverseSyncCheckpointStore _checkpointStore;
    private readonly SemaphoreSlim _cycleLock = new(1, 1);

    public AutomaticReverseSyncCoordinator(
        ITallyReverseSource tallySource,
        IReverseCustomerApiClient customerApi,
        ReverseSyncCheckpointStore checkpointStore)
    {
        _tallySource = tallySource;
        _customerApi = customerApi;
        _checkpointStore = checkpointStore;
    }

    public async Task<ReverseSyncCycleResult> BootstrapOnlyAsync(
        string expectedCompanyName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(expectedCompanyName))
        {
            return new ReverseSyncCycleResult(false, 0, 0, 0, "NOT_CONFIGURED", "SelectedCompany is empty.");
        }

        await _cycleLock.WaitAsync(ct);
        try
        {
            var (activeName, activeGuid) = await _tallySource.GetActiveCompanyAsync(ct);
            if (!string.Equals(activeName, expectedCompanyName, StringComparison.OrdinalIgnoreCase))
            {
                return new ReverseSyncCycleResult(false, 0, 0, 0, "COMPANY_MISMATCH", "Active Tally company mismatch.");
            }

            var cpKey = string.IsNullOrWhiteSpace(activeGuid) ? activeName : activeGuid;
            var cp = _checkpointStore.GetCheckpoint(cpKey);
            if (cp.IsInitialized)
            {
                return new ReverseSyncCycleResult(true, 0, 0, 0, "ALREADY_INITIALIZED");
            }

            cp.CompanyName = activeName;
            cp.CompanyGuid = activeGuid;
            var maxLedger = await _tallySource.GetMaxLedgerAlterIdAsync(activeName, ct);
            var maxVoucher = await _tallySource.GetMaxVoucherAlterIdAsync(activeName, ct);
            cp.LastLedgerAlterId = maxLedger;
            cp.LastVoucherAlterId = maxVoucher;
            cp.IsInitialized = true;
            cp.LastSyncedAtUtc = DateTimeOffset.UtcNow;
            _checkpointStore.SaveCheckpoint(cpKey, cp);
            return new ReverseSyncCycleResult(true, 0, 0, 0, "BOOTSTRAPPED");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new ReverseSyncCycleResult(false, 0, 0, 0, "BOOTSTRAP_ERROR", "Bootstrap failed.");
        }
        finally
        {
            _cycleLock.Release();
        }
    }

    public async Task<ReverseSyncCycleResult> RunIncrementalCycleAsync(
        CustomerApiConfig apiConfig,
        string expectedCompanyName,
        long companyId,
        CancellationToken ct = default)
    {
        await _cycleLock.WaitAsync(ct);
        try
        {
            var (activeName, activeGuid) = await _tallySource.GetActiveCompanyAsync(ct);
            if (!string.Equals(activeName, expectedCompanyName, StringComparison.OrdinalIgnoreCase))
            {
                return new ReverseSyncCycleResult(
                    false, 0, 0, 0, "COMPANY_MISMATCH",
                    $"Active Tally company '{activeName}' does not match configured '{expectedCompanyName}'.");
            }

            var cpKey = string.IsNullOrWhiteSpace(activeGuid) ? activeName : activeGuid;
            var cp = _checkpointStore.GetCheckpoint(cpKey);
            cp.CompanyName = activeName;
            cp.CompanyGuid = activeGuid;

            if (!cp.IsInitialized)
            {
                var maxLedger = await _tallySource.GetMaxLedgerAlterIdAsync(activeName, ct);
                var maxVoucher = await _tallySource.GetMaxVoucherAlterIdAsync(activeName, ct);
                cp.LastLedgerAlterId = maxLedger;
                cp.LastVoucherAlterId = maxVoucher;
                cp.IsInitialized = true;
                cp.LastSyncedAtUtc = DateTimeOffset.UtcNow;
                _checkpointStore.SaveCheckpoint(cpKey, cp);
                return new ReverseSyncCycleResult(true, 0, 0, 0, "BOOTSTRAPPED");
            }

        int ledgersPushed = 0;
        int vouchersPushed = 0;
        int skipped = 0;

        var changedLedgers = await _tallySource.GetChangedLedgersAsync(activeName, cp.LastLedgerAlterId, ct);
        var eligibleLedgers = changedLedgers
            .Where(l => l.AlterId > cp.LastLedgerAlterId)
            .Where(l => !string.Equals(l.SourceSystem, "tally-web", StringComparison.OrdinalIgnoreCase))
            .OrderBy(l => l.AlterId)
            .ToList();

        if (eligibleLedgers.Count > 0)
        {
            var payload = new
            {
                companyId,
                companyName = activeName,
                companyGuid = activeGuid,
                ledgers = eligibleLedgers.Select(l => new
                {
                    name = l.Name,
                    tallyGuid = l.TallyGuid,
                    parent = l.Parent,
                    openingBalance = l.OpeningBalance
                }).ToList()
            };

            try
            {
                var ok = await _customerApi.PushMastersAsync(apiConfig, payload, ct);
                if (!ok)
                {
                    return new ReverseSyncCycleResult(false, 0, 0, skipped, "AUTH_OR_API_FAILED", "Customer API rejected master push.");
                }
                ledgersPushed = eligibleLedgers.Count;
                cp.LastLedgerAlterId = eligibleLedgers.Max(l => l.AlterId);
                cp.LastSyncedAtUtc = DateTimeOffset.UtcNow;
                _checkpointStore.SaveCheckpoint(cpKey, cp);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                skipped += eligibleLedgers.Count;
                cp.LastLedgerAlterId = eligibleLedgers.Max(l => l.AlterId);
                _checkpointStore.SaveCheckpoint(cpKey, cp);
            }
            catch (Exception ex)
            {
                return new ReverseSyncCycleResult(false, 0, 0, skipped, "LEDGER_PUSH_FAILED", ex.Message);
            }
        }

        var changedVouchers = await _tallySource.GetChangedVouchersAsync(activeName, cp.LastVoucherAlterId, ct);
        var eligibleVouchers = changedVouchers
            .Where(v => v.AlterId > cp.LastVoucherAlterId)
            .Where(v => !string.Equals(v.SourceSystem, "tally-web", StringComparison.OrdinalIgnoreCase))
            .OrderBy(v => v.AlterId)
            .ToList();

        if (eligibleVouchers.Count > 0)
        {
            var payload = new
            {
                companyId,
                companyName = activeName,
                companyGuid = activeGuid,
                vouchers = eligibleVouchers.Select(v => new
                {
                    voucherNumber = v.VoucherNumber,
                    voucherType = v.VoucherType,
                    date = v.Date,
                    tallyGuid = v.TallyGuid,
                    totalAmount = v.TotalAmount,
                    entries = v.Entries
                }).ToList()
            };

            try
            {
                var ok = await _customerApi.PushVouchersAsync(apiConfig, payload, ct);
                if (!ok)
                {
                    return new ReverseSyncCycleResult(false, ledgersPushed, 0, skipped, "AUTH_OR_API_FAILED", "Customer API rejected voucher push.");
                }
                vouchersPushed = eligibleVouchers.Count;
                cp.LastVoucherAlterId = eligibleVouchers.Max(v => v.AlterId);
                cp.LastSyncedAtUtc = DateTimeOffset.UtcNow;
                _checkpointStore.SaveCheckpoint(cpKey, cp);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                skipped += eligibleVouchers.Count;
                cp.LastVoucherAlterId = eligibleVouchers.Max(v => v.AlterId);
                _checkpointStore.SaveCheckpoint(cpKey, cp);
            }
            catch (Exception ex)
            {
                return new ReverseSyncCycleResult(false, ledgersPushed, 0, skipped, "VOUCHER_PUSH_FAILED", ex.Message);
            }
        }

        return new ReverseSyncCycleResult(true, ledgersPushed, vouchersPushed, skipped, "OK");
        }
        finally
        {
            _cycleLock.Release();
        }
    }
}

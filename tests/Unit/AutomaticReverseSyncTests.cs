using System.Net;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using Xunit;

namespace FSS.Connector.Tests;

public sealed class AutomaticReverseSyncTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _checkpointPath;

    public AutomaticReverseSyncTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "fss_rev_sync_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _checkpointPath = Path.Combine(_tempDir, "checkpoint.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeTallyReverseSource : ITallyReverseSource
    {
        public string ActiveCompany { get; set; } = "Balaji Softwaren Limited";
        public string ActiveGuid { get; set; } = "comp-guid-1";
        public List<ReverseLedgerCandidate> Ledgers { get; } = new();
        public List<ReverseVoucherCandidate> Vouchers { get; } = new();

        public Task<(string CompanyName, string CompanyGuid)> GetActiveCompanyAsync(CancellationToken ct = default)
            => Task.FromResult((ActiveCompany, ActiveGuid));

        public bool ThrowOnMaxLedger { get; set; }
        public bool ThrowOnMaxVoucher { get; set; }

        public Task<long> GetMaxLedgerAlterIdAsync(string companyName, CancellationToken ct = default)
        {
            if (ThrowOnMaxLedger) throw new InvalidOperationException("Tally ledger query failed");
            return Task.FromResult(Ledgers.Count > 0 ? Ledgers.Max(l => l.AlterId) : 0L);
        }

        public Task<long> GetMaxVoucherAlterIdAsync(string companyName, CancellationToken ct = default)
        {
            if (ThrowOnMaxVoucher) throw new InvalidOperationException("Tally voucher query failed");
            return Task.FromResult(Vouchers.Count > 0 ? Vouchers.Max(v => v.AlterId) : 0L);
        }

        public Task<IReadOnlyList<ReverseLedgerCandidate>> GetChangedLedgersAsync(string companyName, long afterAlterId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ReverseLedgerCandidate>>(Ledgers.Where(l => l.AlterId > afterAlterId).ToList());

        public Task<IReadOnlyList<ReverseVoucherCandidate>> GetChangedVouchersAsync(string companyName, long afterAlterId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ReverseVoucherCandidate>>(Vouchers.Where(v => v.AlterId > afterAlterId).ToList());
    }

    private sealed class FakeCustomerDataApiClient : IReverseCustomerApiClient
    {
        public int MasterPushCount { get; private set; }
        public int VoucherPushCount { get; private set; }
        public bool ReturnAuthFailure { get; set; }
        public bool ThrowTransientErrorOnce { get; set; }
        public bool ThrowConflictOnVoucher { get; set; }

        public Task<bool> PushMastersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default)
        {
            if (ThrowTransientErrorOnce)
            {
                ThrowTransientErrorOnce = false;
                throw new HttpRequestException("Temporary network failure");
            }
            if (ReturnAuthFailure)
            {
                return Task.FromResult(false);
            }
            MasterPushCount++;
            return Task.FromResult(true);
        }

        public Task<bool> PushVouchersAsync(CustomerApiConfig config, object payload, CancellationToken ct = default)
        {
            if (ThrowConflictOnVoucher)
            {
                throw new HttpRequestException("Conflict", null, HttpStatusCode.Conflict);
            }
            if (ReturnAuthFailure)
            {
                return Task.FromResult(false);
            }
            VoucherPushCount++;
            return Task.FromResult(true);
        }
    }

    private static CustomerApiConfig DefaultApiConfig() => new(
        "http://127.0.0.1:4200",
        CustomerApiAuthType.Bearer,
        "test-key");

    [Fact]
    public async Task NewAndModifiedLedger_AreDetectedAndPushed_AndDuplicatesPrevented()
    {
        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("L1", "g1", "Sundry Debtors", 0m, 10));
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        store.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r1 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r1.Succeeded);
        Assert.Equal(1, r1.LedgersPushed);
        Assert.Equal(1, api.MasterPushCount);

        // Duplicate prevention on second poll with no changes
        var r2 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r2.Succeeded);
        Assert.Equal(0, r2.LedgersPushed);
        Assert.Equal(1, api.MasterPushCount);

        // Modified ledger increments AlterId
        tally.Ledgers.Add(new ReverseLedgerCandidate("L1", "g1", "Sundry Debtors", 500m, 11));
        var r3 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r3.Succeeded);
        Assert.Equal(1, r3.LedgersPushed);
        Assert.Equal(2, api.MasterPushCount);
    }

    [Fact]
    public async Task NewAndModifiedVoucher_AreDetectedAndPushed()
    {
        var tally = new FakeTallyReverseSource();
        tally.Vouchers.Add(new ReverseVoucherCandidate("V1", "Payment", "2026-12-19", "vg1", 100m, 20, Array.Empty<object>()));
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        store.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r1 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r1.Succeeded);
        Assert.Equal(1, r1.VouchersPushed);

        tally.Vouchers.Add(new ReverseVoucherCandidate("V1", "Payment", "2026-12-19", "vg1", 200m, 21, Array.Empty<object>()));
        var r2 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r2.Succeeded);
        Assert.Equal(1, r2.VouchersPushed);
        Assert.Equal(2, api.VoucherPushCount);
    }

    [Fact]
    public async Task TransientNetworkFailure_DoesNotAdvanceCheckpoint_AndRetriesSuccessfully()
    {
        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("L_RETRY", "g_retry", "Sundry Debtors", 0m, 30));
        var api = new FakeCustomerDataApiClient { ThrowTransientErrorOnce = true };
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        store.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r1 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.False(r1.Succeeded);
        Assert.Equal("LEDGER_PUSH_FAILED", r1.Status);
        Assert.Equal(0, store.GetCheckpoint("comp-guid-1").LastLedgerAlterId);

        var r2 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r2.Succeeded);
        Assert.Equal(1, r2.LedgersPushed);
        Assert.Equal(30, store.GetCheckpoint("comp-guid-1").LastLedgerAlterId);
    }

    [Fact]
    public async Task ServiceRestart_RecoversDurableCheckpoint()
    {
        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("L_PERSIST", "g_p", "Sundry Debtors", 0m, 40));
        var api = new FakeCustomerDataApiClient();

        var store1 = new ReverseSyncCheckpointStore(_checkpointPath);
        store1.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord1 = new AutomaticReverseSyncCoordinator(tally, api, store1);
        await coord1.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);

        // Simulate service restart with new store and coordinator instance
        var coord2 = new AutomaticReverseSyncCoordinator(tally, api, new ReverseSyncCheckpointStore(_checkpointPath));
        var r2 = await coord2.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r2.Succeeded);
        Assert.Equal(0, r2.LedgersPushed);
        Assert.Equal(1, api.MasterPushCount);
    }

    [Fact]
    public async Task CompanyIsolation_RejectsMismatchedActiveCompany()
    {
        var tally = new FakeTallyReverseSource { ActiveCompany = "Other Company", ActiveGuid = "other-guid" };
        tally.Ledgers.Add(new ReverseLedgerCandidate("L_OTHER", "g_o", "Sundry Debtors", 0m, 50));
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        store.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.False(r.Succeeded);
        Assert.Equal("COMPANY_MISMATCH", r.Status);
        Assert.Equal(0, api.MasterPushCount);
    }

    [Fact]
    public async Task ConflictProtection_SkipsConflictingVoucherWithoutFailingCycle()
    {
        var tally = new FakeTallyReverseSource();
        tally.Vouchers.Add(new ReverseVoucherCandidate("V_CONFLICT", "Payment", "2026-12-19", "vg_c", 100m, 60, Array.Empty<object>()));
        var api = new FakeCustomerDataApiClient { ThrowConflictOnVoucher = true };
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        store.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r.Succeeded);
        Assert.Equal(0, r.VouchersPushed);
        Assert.Equal(1, r.SkippedOrConflicted);
    }

    [Fact]
    public async Task CustomerApiAuthFailure_ReturnsAuthFailedWithoutAdvancingCheckpoint()
    {
        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("L_AUTH", "g_a", "Sundry Debtors", 0m, 70));
        var api = new FakeCustomerDataApiClient { ReturnAuthFailure = true };
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        store.SaveCheckpoint("comp-guid-1", new CompanyReverseCheckpoint { CompanyGuid = "comp-guid-1", IsInitialized = true });
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.False(r.Succeeded);
        Assert.Equal("AUTH_OR_API_FAILED", r.Status);
        Assert.Equal(0, store.GetCheckpoint("comp-guid-1").LastLedgerAlterId);
    }

    [Fact]
    public async Task FirstRunBootstrap_SetsBaselineWithoutPushingHistoricalRecords()
    {
        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("HIST_L", "g_h", "Sundry Debtors", 0m, 248));
        tally.Vouchers.Add(new ReverseVoucherCandidate("24", "Payment", "2026-12-31", "vg_h", 100m, 24, Array.Empty<object>()));
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r1 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r1.Succeeded);
        Assert.Equal("BOOTSTRAPPED", r1.Status);
        Assert.Equal(0, r1.LedgersPushed);
        Assert.Equal(0, r1.VouchersPushed);
        Assert.Equal(0, api.MasterPushCount);
        Assert.Equal(0, api.VoucherPushCount);

        var cp = store.GetCheckpoint("comp-guid-1");
        Assert.True(cp.IsInitialized);
        Assert.Equal(248, cp.LastLedgerAlterId);
        Assert.Equal(24, cp.LastVoucherAlterId);

        // New ledger after baseline IS pushed
        tally.Ledgers.Add(new ReverseLedgerCandidate("NEW_L", "g_n", "Sundry Debtors", 0m, 249));
        var r2 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r2.Succeeded);
        Assert.Equal(1, r2.LedgersPushed);
        Assert.Equal(1, api.MasterPushCount);
    }

    [Fact]
    public async Task FirstRunBootstrap_EmptyCompany_InitializesWithZeroAndDoesNotReBootstrap()
    {
        var tally = new FakeTallyReverseSource();
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r1 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.Equal("BOOTSTRAPPED", r1.Status);
        Assert.True(store.GetCheckpoint("comp-guid-1").IsInitialized);

        var r2 = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.Equal("OK", r2.Status);
    }

    [Fact]
    public async Task FirstRunBootstrap_FailedQuery_DoesNotCreateInitializedCheckpoint()
    {
        var tally = new FakeTallyReverseSource { ThrowOnMaxVoucher = true };
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1));
        Assert.False(store.GetCheckpoint("comp-guid-1").IsInitialized);
    }

    [Fact]
    public async Task LegacyCheckpoint_WithoutIsInitialized_PreservesNonZeroAndZeroEntries()
    {
        File.WriteAllText(_checkpointPath, """
            {
              "comp-guid-1": { "CompanyName": "Balaji Softwaren Limited", "CompanyGuid": "comp-guid-1", "LastLedgerAlterId": 100, "LastVoucherAlterId": 20 },
              "comp-guid-zero": { "CompanyName": "Zero Co", "CompanyGuid": "comp-guid-zero", "LastLedgerAlterId": 0, "LastVoucherAlterId": 0 }
            }
            """);

        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("L_NEW", "g_new", "Sundry Debtors", 0m, 101));
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.True(r.Succeeded);
        Assert.Equal("OK", r.Status);
        Assert.Equal(1, r.LedgersPushed);
        Assert.True(store.GetCheckpoint("comp-guid-1").IsInitialized);
        Assert.True(store.GetCheckpoint("comp-guid-zero").IsInitialized);
        Assert.Equal(0, store.GetCheckpoint("comp-guid-zero").LastLedgerAlterId);
    }

    [Fact]
    public async Task CorruptCheckpointJson_FailsClosedAndPreservesFile()
    {
        const string corrupt = "{ not valid json";
        File.WriteAllText(_checkpointPath, corrupt);

        var tally = new FakeTallyReverseSource();
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        await Assert.ThrowsAnyAsync<System.Text.Json.JsonException>(() =>
            coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1));
        Assert.Equal(0, api.MasterPushCount);
        Assert.Equal(0, api.VoucherPushCount);
        Assert.Equal(corrupt, File.ReadAllText(_checkpointPath));
    }

    [Fact]
    public async Task ValidEmptyJsonDictionary_BootstrapsSafely()
    {
        File.WriteAllText(_checkpointPath, "{}");
        var tally = new FakeTallyReverseSource();
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r = await coord.RunIncrementalCycleAsync(DefaultApiConfig(), "Balaji Softwaren Limited", 1);
        Assert.Equal("BOOTSTRAPPED", r.Status);
        Assert.True(store.GetCheckpoint("comp-guid-1").IsInitialized);
    }

    [Fact]
    public async Task BootstrapOnlyAsync_FirstRunAndAlreadyInitialized_ZeroApiCalls()
    {
        var tally = new FakeTallyReverseSource();
        tally.Ledgers.Add(new ReverseLedgerCandidate("L_OLD", "g_o", "Sundry Debtors", 0m, 248));
        tally.Vouchers.Add(new ReverseVoucherCandidate("24", "Payment", "2026-12-31", "vg_o", 100m, 24, Array.Empty<object>()));
        var api = new FakeCustomerDataApiClient();
        var store = new ReverseSyncCheckpointStore(_checkpointPath);
        var coord = new AutomaticReverseSyncCoordinator(tally, api, store);

        var r1 = await coord.BootstrapOnlyAsync("Balaji Softwaren Limited");
        Assert.True(r1.Succeeded);
        Assert.Equal("BOOTSTRAPPED", r1.Status);
        Assert.Equal(0, api.MasterPushCount);
        Assert.Equal(0, api.VoucherPushCount);

        var r2 = await coord.BootstrapOnlyAsync("Balaji Softwaren Limited");
        Assert.True(r2.Succeeded);
        Assert.Equal("ALREADY_INITIALIZED", r2.Status);
        Assert.Equal(0, api.MasterPushCount);
        Assert.Equal(0, api.VoucherPushCount);
    }
}

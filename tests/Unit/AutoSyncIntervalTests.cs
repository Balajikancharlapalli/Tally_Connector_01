using FSS.Connector.Service;
using FSS.Sync.Engine;
using Xunit;

namespace FSS.Connector.Tests;

public class AutoSyncIntervalTests
{
    [Fact]
    public void ResolveAutoSyncDelay_UsesIntervalSeconds_WhenPositive()
    {
        var cfg = new ConnectorSettings(IntervalMinutes: 15, IntervalSeconds: 30);
        Assert.Equal(TimeSpan.FromSeconds(30), SyncBackgroundWorker.ResolveAutoSyncDelay(cfg));
    }

    [Fact]
    public void ResolveAutoSyncDelay_ClampsIntervalSeconds_ToMinimumTenSeconds()
    {
        var cfg = new ConnectorSettings(IntervalMinutes: 15, IntervalSeconds: 3);
        Assert.Equal(TimeSpan.FromSeconds(10), SyncBackgroundWorker.ResolveAutoSyncDelay(cfg));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    public void ResolveAutoSyncDelay_FallsBackToIntervalMinutes_WhenIntervalSecondsMissingOrNonPositive(int? seconds)
    {
        var cfg = new ConnectorSettings(IntervalMinutes: 15, IntervalSeconds: seconds);
        Assert.Equal(TimeSpan.FromMinutes(15), SyncBackgroundWorker.ResolveAutoSyncDelay(cfg));
    }

    [Fact]
    public void ConnectorConfigStore_DeserializesLegacyJsonWithoutIntervalSeconds()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cfg_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{"AutoSyncEnabled":true,"IntervalMinutes":15}""");
            var store = new ConnectorConfigStore(path);
            var cfg = store.Load();
            Assert.True(cfg.AutoSyncEnabled);
            Assert.Equal(15, cfg.IntervalMinutes);
            Assert.Null(cfg.IntervalSeconds);
            Assert.Equal(TimeSpan.FromMinutes(15), SyncBackgroundWorker.ResolveAutoSyncDelay(cfg));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}

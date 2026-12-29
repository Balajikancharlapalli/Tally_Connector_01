using FSS.Infrastructure.API;
using FSS.Infrastructure.Security;
using FSS.Sync.Engine;
using Xunit;

namespace FSS.Connector.Tests;

public class Phase11_86_SharedSessionTests
{
    [Fact]
    public void SavePlatformSession_PersistsEncryptedTokenWithoutPlaintextAndPreservesSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_p1186_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(path);
            store.Save(new ConnectorSettings(
                CustomerApiBaseUrl: "http://127.0.0.1:4200",
                CustomerApiAuthType: CustomerApiAuthType.ApiKeyHeader,
                AutoSyncEnabled: false));

            var saved = store.SavePlatformSession("jwt-secret-token-123");
            Assert.True(saved);

            var raw = File.ReadAllText(path);
            Assert.DoesNotContain("jwt-secret-token-123", raw);

            var loaded = store.Load();
            Assert.False(string.IsNullOrWhiteSpace(loaded.EncryptedAccessToken));
            Assert.Equal("jwt-secret-token-123", DpapiSecretProtector.Unprotect(loaded.EncryptedAccessToken!));
            Assert.False(loaded.AutoSyncEnabled);
            Assert.Equal("http://127.0.0.1:4200", loaded.CustomerApiBaseUrl);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SavePlatformSession_EmptyOrWhitespace_DoesNotEraseExistingSession()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_p1186_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(path);
            Assert.True(store.SavePlatformSession("valid-jwt-abc"));
            Assert.False(store.SavePlatformSession("   "));
            Assert.False(store.SavePlatformSession(null));

            var loaded = store.Load();
            Assert.Equal("valid-jwt-abc", DpapiSecretProtector.Unprotect(loaded.EncryptedAccessToken!));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}

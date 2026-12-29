using FSS.Sync.Engine;
using Xunit;

namespace FSS.Connector.Tests;

public class Phase11_96_AuthCheckTests
{
    [Fact]
    public void CheckAuthStatus_MissingToken_ReturnsTokenMissing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_p1196_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(path);
            store.Save(new ConnectorSettings());
            Assert.Equal("AUTH_CHECK|TOKEN_MISSING", CheckAuth(store));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void CheckAuthStatus_ValidEncryptedToken_ReturnsTokenDecryptedWithoutExposingToken()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_p1196_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(path);
            store.SavePlatformSession("secret-jwt-value-999");
            var res = CheckAuth(store);
            Assert.Equal("AUTH_CHECK|TOKEN_DECRYPTED", res);
            Assert.DoesNotContain("secret-jwt-value-999", res);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void CheckAuthStatus_CorruptEncryptedToken_ReturnsDecryptionFailed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fss_p1196_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConnectorConfigStore(path);
            store.Save(new ConnectorSettings(EncryptedAccessToken: "not-valid-base64-dpapi"));
            Assert.Equal("AUTH_CHECK|DECRYPTION_FAILED", CheckAuth(store));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static string CheckAuth(ConnectorConfigStore store)
    {
        var cfg = store.Load();
        if (string.IsNullOrWhiteSpace(cfg.EncryptedAccessToken)) return "AUTH_CHECK|TOKEN_MISSING";
        try
        {
            var tok = store.GetDecryptedToken(cfg);
            return string.IsNullOrWhiteSpace(tok) ? "AUTH_CHECK|DECRYPTION_FAILED" : "AUTH_CHECK|TOKEN_DECRYPTED";
        }
        catch { return "AUTH_CHECK|DECRYPTION_FAILED"; }
    }
}

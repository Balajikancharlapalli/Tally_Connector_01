using System.Text.Json;
using FSS.Connector.Core.Models;
using FSS.Infrastructure.API;
using FSS.Infrastructure.Security;

namespace FSS.Sync.Engine;

public record ConnectorSettings(
    string ApiBaseUrl = "https://fssconnector.friendssoftwaresolutions.in/v1",
    TallyVersion SelectedProduct = TallyVersion.Unknown,
    string? SelectedCompany = null,
    SyncDirection Direction = SyncDirection.Bidirectional,
    int IntervalMinutes = 15,
    bool AutoSyncEnabled = false,
    string? EncryptedAccessToken = null,
    string? EncryptedRefreshToken = null,
    string? CustomerApiBaseUrl = null,
    CustomerApiAuthType CustomerApiAuthType = CustomerApiAuthType.None,
    string? EncryptedCustomerCredential = null,
    string? CustomerTenantId = null,
    string? CustomerCompanyId = null,
    int? IntervalSeconds = null
);

public class ConnectorConfigStore
{
    private readonly string _configPath;

    public ConnectorConfigStore(string? configPath = null)
    {
        var envPath = Environment.GetEnvironmentVariable("FSS_TEST_CONFIG_PATH");
        _configPath = configPath
            ?? (!string.IsNullOrWhiteSpace(envPath) ? envPath : Path.Combine(@"C:\ProgramData\FSS\TallyConnector", "connector_config.json"));
    }

    public ConnectorSettings Load()
    {
        if (!File.Exists(_configPath)) return new ConnectorSettings();
        try
        {
            var json = File.ReadAllText(_configPath);
            return JsonSerializer.Deserialize<ConnectorSettings>(json) ?? new ConnectorSettings();
        }
        catch
        {
            return new ConnectorSettings();
        }
    }

    public bool SavePlatformSession(string? plainAccessToken, string? plainRefreshToken = null)
    {
        if (string.IsNullOrWhiteSpace(plainAccessToken))
            return false;

        var current = Load();
        Save(current, plainAccessToken, plainRefreshToken);
        return true;
    }

    public void Save(ConnectorSettings settings, string? plainAccessToken = null, string? plainRefreshToken = null)
    {
        var toSave = settings;
        if (!string.IsNullOrEmpty(plainAccessToken) && OperatingSystem.IsWindows())
        {
            toSave = toSave with { EncryptedAccessToken = DpapiSecretProtector.Protect(plainAccessToken) };
        }
        if (!string.IsNullOrEmpty(plainRefreshToken) && OperatingSystem.IsWindows())
        {
            toSave = toSave with { EncryptedRefreshToken = DpapiSecretProtector.Protect(plainRefreshToken) };
        }

        var dir = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_configPath, JsonSerializer.Serialize(toSave, new JsonSerializerOptions { WriteIndented = true }));
    }

    public string? GetDecryptedRefreshToken(ConnectorSettings? settings = null)
    {
        var s = settings ?? Load();
        if (string.IsNullOrEmpty(s.EncryptedRefreshToken) || !OperatingSystem.IsWindows())
            return null;
        try
        {
            return DpapiSecretProtector.Unprotect(s.EncryptedRefreshToken);
        }
        catch
        {
            return null;
        }
    }

    public string? GetDecryptedToken(ConnectorSettings settings)
    {
        if (string.IsNullOrEmpty(settings.EncryptedAccessToken) || !OperatingSystem.IsWindows())
            return null;
        try
        {
            return DpapiSecretProtector.Unprotect(settings.EncryptedAccessToken);
        }
        catch
        {
            return null;
        }
    }

    public void SaveCustomerApiSettings(
        string baseUrl,
        CustomerApiAuthType authType,
        string? plainCredential,
        string? tenantId,
        string? companyId)
    {
        var current = Load();
        var encryptedCred = current.EncryptedCustomerCredential;
        if (!string.IsNullOrEmpty(plainCredential) && OperatingSystem.IsWindows())
        {
            encryptedCred = DpapiSecretProtector.Protect(plainCredential);
        }
        else if (authType == CustomerApiAuthType.None)
        {
            encryptedCred = null;
        }

        var updated = current with
        {
            CustomerApiBaseUrl = baseUrl.Trim().TrimEnd('/'),
            CustomerApiAuthType = authType,
            EncryptedCustomerCredential = encryptedCred,
            CustomerTenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId.Trim(),
            CustomerCompanyId = string.IsNullOrWhiteSpace(companyId) ? null : companyId.Trim()
        };
        Save(updated);
    }

    public string? GetDecryptedCustomerCredential(ConnectorSettings settings)
    {
        if (string.IsNullOrEmpty(settings.EncryptedCustomerCredential) || !OperatingSystem.IsWindows())
            return null;
        try
        {
            return DpapiSecretProtector.Unprotect(settings.EncryptedCustomerCredential);
        }
        catch
        {
            return null;
        }
    }

    public CustomerApiConfig? BuildCustomerApiConfig(ConnectorSettings? settings = null, bool requireHttps = true)
    {
        var s = settings ?? Load();
        if (string.IsNullOrWhiteSpace(s.CustomerApiBaseUrl)) return null;
        return new CustomerApiConfig(
            s.CustomerApiBaseUrl,
            s.CustomerApiAuthType,
            GetDecryptedCustomerCredential(s),
            s.CustomerTenantId,
            s.CustomerCompanyId,
            requireHttps);
    }
}

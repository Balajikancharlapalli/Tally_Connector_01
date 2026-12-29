using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace FSS.Infrastructure.API;

public enum CustomerApiAuthType
{
    None,
    Bearer,
    ApiKeyHeader,
    Basic
}

public enum CustomerApiConnectionStatus
{
    Disconnected,
    Connected,
    AuthenticationFailed,
    InvalidApi,
    ServerUnavailable,
    IncompatibleApi
}

public sealed record CustomerApiConfig(
    string BaseUrl,
    CustomerApiAuthType AuthType = CustomerApiAuthType.None,
    string? Credential = null,
    string? TenantId = null,
    string? CompanyIdentifier = null,
    bool RequireHttps = true);

public sealed record CustomerApiValidationResult(
    bool IsValid,
    CustomerApiConnectionStatus Status,
    string Message,
    IReadOnlyList<string>? MissingOperations = null);

public interface ICustomerDataApiProvider
{
    Task<CustomerApiValidationResult> ValidateConnectionAsync(CustomerApiConfig config, CancellationToken cancellationToken = default);
    Task<bool> PushMastersAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default);
    Task<bool> PushVouchersAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default);
    Task<bool> PushReportAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default);
    Task<string> PullMastersJsonAsync(CustomerApiConfig config, CancellationToken cancellationToken = default);
    Task<string> PullVouchersJsonAsync(CustomerApiConfig config, CancellationToken cancellationToken = default);
    Task<bool> AcknowledgeAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default);
    Task<bool> ReportFailureAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default);
}

public sealed class CustomerDataApiClient : ICustomerDataApiProvider
{
    private readonly HttpClient _httpClient;

    public CustomerDataApiClient(HttpClient? httpClient = null)
    {
        if (httpClient != null)
        {
            _httpClient = httpClient;
        }
        else
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false // Prevent credential leakage across redirects
            };
            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(15)
            };
        }
    }

    public static CustomerApiValidationResult ValidateUrl(string? baseUrl, bool requireHttps = true)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.InvalidApi, "Customer API URL is required.");
        }
        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri))
        {
            return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.InvalidApi, "Customer API URL is not a valid URL.");
        }
        if (uri.Scheme != Uri.UriSchemeHttps &&
            !(uri.Scheme == Uri.UriSchemeHttp && (!requireHttps || uri.IsLoopback)))
        {
            return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.InvalidApi,
                requireHttps ? "HTTPS is required for non-local Customer API URLs." : "Only HTTP/HTTPS URLs are supported.");
        }
        if (uri.AbsolutePath.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
        {
            return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.InvalidApi, "URL points to a static script, not a REST API.");
        }
        return new CustomerApiValidationResult(true, CustomerApiConnectionStatus.Connected, "URL is valid.");
    }

    public async Task<CustomerApiValidationResult> ValidateConnectionAsync(CustomerApiConfig config, CancellationToken cancellationToken = default)
    {
        var urlCheck = ValidateUrl(config.BaseUrl, config.RequireHttps);
        if (!urlCheck.IsValid) return urlCheck;

        var baseUri = config.BaseUrl.Trim().TrimEnd('/');
        try
        {
            using var healthReq = BuildRequest(HttpMethod.Get, $"{baseUri}/health", config);
            using var healthResp = await _httpClient.SendAsync(healthReq, cancellationToken);

            if (healthResp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.AuthenticationFailed, "Authentication failed.");
            if (!healthResp.IsSuccessStatusCode)
                return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.ServerUnavailable, $"Health check failed (HTTP {(int)healthResp.StatusCode}).");

            var body = await healthResp.Content.ReadAsStringAsync(cancellationToken);
            if (!TryIsJsonObject(body))
                return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.InvalidApi, "Health endpoint did not return JSON.");

            // Verify sync contract endpoint (/v1/sync/status or /sync/status)
            using var statusReq = BuildRequest(HttpMethod.Get, $"{baseUri}/v1/sync/status", config);
            using var statusResp = await _httpClient.SendAsync(statusReq, cancellationToken);
            if (statusResp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.AuthenticationFailed, "Authentication failed on sync endpoint.");
            if (statusResp.StatusCode == HttpStatusCode.NotFound)
                return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.IncompatibleApi, "Missing required /v1/sync/status endpoint.", new[] { "/v1/sync/status" });
            if (!statusResp.IsSuccessStatusCode)
                return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.IncompatibleApi, $"Sync status check failed (HTTP {(int)statusResp.StatusCode}).");

            return new CustomerApiValidationResult(true, CustomerApiConnectionStatus.Connected, "Connected and compatible.");
        }
        catch (OperationCanceledException)
        {
            return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.ServerUnavailable, "Request timed out or was cancelled.");
        }
        catch (HttpRequestException)
        {
            return new CustomerApiValidationResult(false, CustomerApiConnectionStatus.ServerUnavailable, "Unable to reach Customer API.");
        }
    }

    private static void ValidateReverseSyncPayload(object payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var elem = JsonSerializer.SerializeToElement(payload);
        if (elem.ValueKind != JsonValueKind.Object ||
            !elem.TryGetProperty("companyName", out var compProp) ||
            compProp.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(compProp.GetString()))
        {
            throw new ArgumentException("companyName is required and cannot be empty or whitespace.", nameof(payload));
        }

        if (!elem.TryGetProperty("companyGuid", out var guidProp) ||
            guidProp.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(guidProp.GetString()))
        {
            throw new ArgumentException("companyGuid is required and cannot be empty or whitespace.", nameof(payload));
        }
    }

    public Task<bool> PushMastersAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default)
    {
        ValidateReverseSyncPayload(payload);
        return SendJsonWithRetryAsync(config, HttpMethod.Post, "/v1/sync/push/masters", payload, cancellationToken);
    }

    public Task<bool> PushVouchersAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default)
    {
        ValidateReverseSyncPayload(payload);
        return SendJsonWithRetryAsync(config, HttpMethod.Post, "/v1/sync/push/vouchers", payload, cancellationToken);
    }

    public Task<bool> PushReportAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default) =>
        SendJsonWithRetryAsync(config, HttpMethod.Post, "/v1/sync/push/reports", payload, cancellationToken);

    public Task<string> PullMastersJsonAsync(CustomerApiConfig config, CancellationToken cancellationToken = default) =>
        GetStringAsync(config, "/v1/sync/pull/masters", cancellationToken);

    public Task<string> PullVouchersJsonAsync(CustomerApiConfig config, CancellationToken cancellationToken = default) =>
        GetStringAsync(config, "/v1/sync/pull/vouchers", cancellationToken);

    public Task<bool> AcknowledgeAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default) =>
        SendJsonWithRetryAsync(config, HttpMethod.Post, "/v1/sync/acknowledge", payload, cancellationToken);

    public Task<bool> ReportFailureAsync(CustomerApiConfig config, object payload, CancellationToken cancellationToken = default) =>
        SendJsonWithRetryAsync(config, HttpMethod.Post, "/v1/sync/failures", payload, cancellationToken);

    private async Task<string> GetStringAsync(CustomerApiConfig config, string path, CancellationToken cancellationToken)
    {
        var baseUri = config.BaseUrl.Trim().TrimEnd('/');
        using var req = BuildRequest(HttpMethod.Get, $"{baseUri}{path}", config);
        using var resp = await _httpClient.SendAsync(req, cancellationToken);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(cancellationToken);
    }

    private async Task<bool> SendJsonWithRetryAsync(CustomerApiConfig config, HttpMethod method, string path, object payload, CancellationToken cancellationToken)
    {
        var baseUri = config.BaseUrl.Trim().TrimEnd('/');
        var json = JsonSerializer.Serialize(payload);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                using var req = BuildRequest(method, $"{baseUri}{path}", config);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await _httpClient.SendAsync(req, cancellationToken);
                if (resp.IsSuccessStatusCode) return true;
                var errBody = await resp.Content.ReadAsStringAsync(cancellationToken);
                var snippet = string.IsNullOrWhiteSpace(errBody)
                    ? "(empty)"
                    : (errBody.Length > 300 ? errBody[..300] : errBody).Replace("\r", " ").Replace("\n", " ");
                System.Diagnostics.Trace.TraceInformation(
                    $"CustomerDataApi {method} {path} attempt {attempt + 1} returned HTTP {(int)resp.StatusCode}: {snippet}");
                if ((int)resp.StatusCode < 500 && resp.StatusCode != HttpStatusCode.TooManyRequests) return false;
            }
            catch (HttpRequestException) when (attempt == 0)
            {
                await Task.Delay(250, cancellationToken);
            }
        }
        return false;
    }

    private static HttpRequestMessage BuildRequest(HttpMethod method, string url, CustomerApiConfig config)
    {
        var req = new HttpRequestMessage(method, url);
        if (!string.IsNullOrWhiteSpace(config.TenantId))
            req.Headers.TryAddWithoutValidation("X-Tenant-Id", config.TenantId.Trim());
        if (!string.IsNullOrWhiteSpace(config.CompanyIdentifier))
            req.Headers.TryAddWithoutValidation("X-Company-Id", config.CompanyIdentifier.Trim());

        if (!string.IsNullOrEmpty(config.Credential))
        {
            switch (config.AuthType)
            {
                case CustomerApiAuthType.Bearer:
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.Credential);
                    break;
                case CustomerApiAuthType.ApiKeyHeader:
                    req.Headers.TryAddWithoutValidation("X-API-Key", config.Credential);
                    break;
                case CustomerApiAuthType.Basic:
                    var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(config.Credential));
                    req.Headers.Authorization = new AuthenticationHeaderValue("Basic", encoded);
                    break;
            }
        }
        return req;
    }

    private static bool TryIsJsonObject(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch
        {
            return false;
        }
    }
}

using System.Net.Http.Headers;
using System.Net.Http.Json;
using FSS.Connector.Core.Models;

namespace FSS.Infrastructure.API;

public class CloudApiClient
{
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string? _accessToken;

    public CloudApiClient(string baseUrl = "https://api.yourdomain.com/v1", HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/") };
    }

    public void SetBearerToken(string token)
    {
        _accessToken = token;
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<(string AccessToken, string RefreshToken)?> RefreshSessionAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return null;
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var resp = await _httpClient.PostAsJsonAsync("auth/refresh", new { refreshToken }, cancellationToken);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadFromJsonAsync<RefreshResponse>(cancellationToken: cancellationToken);
            if (json is null || string.IsNullOrWhiteSpace(json.AccessToken) || string.IsNullOrWhiteSpace(json.RefreshToken))
                return null;
            SetBearerToken(json.AccessToken);
            return (json.AccessToken, json.RefreshToken);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private sealed record RefreshResponse(string AccessToken, string RefreshToken);

    public async Task<bool> PushMastersAsync(TallyMasterBundle bundle, CancellationToken cancellationToken = default)
    {
        var resp = await _httpClient.PostAsJsonAsync("sync/push/masters", bundle, cancellationToken);
        return resp.IsSuccessStatusCode;
    }

    public async Task<bool> PushVouchersAsync(IReadOnlyList<TallyVoucher> vouchers, CancellationToken cancellationToken = default)
    {
        var resp = await _httpClient.PostAsJsonAsync("sync/push/vouchers", new { vouchers }, cancellationToken);
        return resp.IsSuccessStatusCode;
    }

    public async Task<bool> PushReportAsync(TallyReportData report, CancellationToken cancellationToken = default)
    {
        var resp = await _httpClient.PostAsJsonAsync("sync/push/reports", report, cancellationToken);
        return resp.IsSuccessStatusCode;
    }

    public async Task<IReadOnlyList<MasterImportRecord>> PullMastersAsync(
        string companyName,
        int page = 1,
        int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var url = $"sync/pull/masters?company={Uri.EscapeDataString(companyName)}&page={page}&pageSize={pageSize}";
        using var resp = await _httpClient.GetAsync(url, cancellationToken);
        if (resp.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        {
            throw new TallyAdapterException(
                ErrorCodes.ApiUnauthorized,
                $"Cloud API authentication failed (HTTP {(int)resp.StatusCode}). Please sign in again.",
                "CloudAPI",
                "PullMasters");
        }
        if (!resp.IsSuccessStatusCode)
        {
            throw new TallyAdapterException(
                ErrorCodes.ApiUnavailable,
                $"Cloud API returned HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}).",
                "CloudAPI",
                "PullMasters");
        }

        var payload = await resp.Content.ReadFromJsonAsync<PullMastersResponse>(cancellationToken: cancellationToken);
        return payload?.Items ?? [];
    }

    private sealed record PullMastersResponse(long CustomerId, IReadOnlyList<MasterImportRecord> Items);

    public async Task<IReadOnlyList<VoucherImportRecord>> PullVouchersAsync(
        string companyName,
        int page = 1,
        int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var url = $"sync/pull/vouchers?company={Uri.EscapeDataString(companyName)}&page={page}&pageSize={pageSize}";
        using var resp = await _httpClient.GetAsync(url, cancellationToken);
        if (resp.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        {
            throw new TallyAdapterException(
                ErrorCodes.ApiUnauthorized,
                $"Cloud API authentication failed (HTTP {(int)resp.StatusCode}). Please sign in again.",
                "CloudAPI",
                "PullMasters");
        }
        if (!resp.IsSuccessStatusCode)
        {
            throw new TallyAdapterException(
                ErrorCodes.ApiUnavailable,
                $"Cloud API returned HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}).",
                "CloudAPI",
                "PullVouchers");
        }

        var payload = await resp.Content.ReadFromJsonAsync<PullVouchersResponse>(cancellationToken: cancellationToken);
        return payload?.Items ?? [];
    }

    private sealed record PullVouchersResponse(long CustomerId, IReadOnlyList<VoucherImportRecord> Items);
}

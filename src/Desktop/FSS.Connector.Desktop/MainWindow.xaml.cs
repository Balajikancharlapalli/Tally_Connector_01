using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FSS.Connector.Core.Interfaces;
using FSS.Connector.Core.Models;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using FSS.Tally.Discovery;

namespace FSS.Connector.Desktop;

public partial class MainWindow : Window
{
    private readonly TallyConnectionManager _connectionManager = new();
    private readonly MasterDataExtractionService _masterExtractor;
    private readonly VoucherExtractionService _voucherExtractor;
    private readonly CloudApiClient _apiClient = new();
    private readonly SyncOrchestrator _orchestrator;
    private readonly SyncHistoryStore _historyStore = new();
    private string? _selectedCompany;
    private string? _sessionToken;
    private string _configuredApiUrl = "https://fssconnector.friendssoftwaresolutions.in";

    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    private static readonly string ConfigDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FSS",
        "TallyConnector");
    private static readonly string ApiConfigPath = Path.Combine(ConfigDirectory, "api-config.json");
    private static readonly string SessionPath = Path.Combine(ConfigDirectory, "session.dat");

    private sealed record LogEntry(string Timestamp, string Severity, string Category, string Message);
    private sealed record SavedSession(string Token, string Email, string CompanyName, string ConnectorId);

    private readonly ObservableCollection<LogEntry> _allLogs = new();
    private readonly ObservableCollection<LogEntry> _filteredLogs = new();

    public MainWindow()
    {
        InitializeComponent();
        StartTallyAutoConnect();
        _masterExtractor = new MasterDataExtractionService(_connectionManager);
        _voucherExtractor = new VoucherExtractionService(_connectionManager);
        _orchestrator = new SyncOrchestrator(_connectionManager, _apiClient);
        LogsListView.ItemsSource = _filteredLogs;
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        LoadSavedApiUrl();
        var savedCfg = _configStore.Load();
        if (!string.IsNullOrWhiteSpace(savedCfg.CustomerApiBaseUrl))
        {
            TxtCustomerApiUrl.Text = savedCfg.CustomerApiBaseUrl;
        }
        AddLog("INFO", "Application", "FSS Tally Connector initialized.");
        await ValidateSavedSessionOnStartupAsync();
    }

    private async Task ValidateSavedSessionOnStartupAsync()
    {
        var saved = LoadSavedSession();
        var baseUrl = GetApiBaseUrl();
        if (saved == null || string.IsNullOrWhiteSpace(saved.Token))
        {
            ClearSavedSession();
            ShowAuthGate("Register");
            return;
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/v1/sessions/me");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saved.Token);
            using var resp = await _httpClient.SendAsync(req);
            if (resp.IsSuccessStatusCode)
            {
                _sessionToken = saved.Token;
                ShowMainConnector(saved.CompanyName, saved.Email, saved.ConnectorId);
                SetConnectionStatus(true);
                AddLog("INFO", "Account", "Saved customer session validated.");
                return;
            }
        }
        catch
        {
            // Fall through to login screen on network/validation failure
        }

        ClearSavedSession();
        ShowAuthGate("Login");
        AddLog("WARN", "Account", "Saved session invalid or expired. Login required.");
    }

    private void ShowAuthGate(string screen = "Register")
    {
        _sessionToken = null;
        MainConnectorView.Visibility = Visibility.Collapsed;
        AuthGateView.Visibility = Visibility.Visible;
        ShowAuthScreen(screen);
    }

    private void ShowAuthScreen(string screen)
    {
        TxtAuthStatus.Text = string.Empty;
        RegScreen.Visibility = screen == "Register" ? Visibility.Visible : Visibility.Collapsed;
        VerifyScreen.Visibility = screen == "Verify" ? Visibility.Visible : Visibility.Collapsed;
        PasswordSetupScreen.Visibility = screen == "PasswordSetup" ? Visibility.Visible : Visibility.Collapsed;
        LoginScreen.Visibility = screen == "Login" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void GoToRegister_Click(object sender, RoutedEventArgs e) => ShowAuthScreen("Register");
    private void GoToVerify_Click(object sender, RoutedEventArgs e) => ShowAuthScreen("Verify");
    private void GoToLogin_Click(object sender, RoutedEventArgs e) => ShowAuthScreen("Login");

    private void ShowMainConnector(string companyName, string email, string connectorId)
    {
        TxtAccountCustomer.Text = string.IsNullOrWhiteSpace(companyName) ? "Activated Customer" : companyName;
        TxtAccountEmail.Text = string.IsNullOrWhiteSpace(email) ? "-" : email;
        TxtAccountLicence.Text = "Active";
        TxtAccountActivation.Text = "Activated";
        TxtAccountConnectorId.Text = string.IsNullOrWhiteSpace(connectorId) ? "-" : connectorId;

        AuthGateView.Visibility = Visibility.Collapsed;
        MainConnectorView.Visibility = Visibility.Visible;
    }

    private static void SaveSessionSecurely(SavedSession session)
    {
        Directory.CreateDirectory(ConfigDirectory);
        var json = JsonSerializer.SerializeToUtf8Bytes(session);
        var protectedBytes = ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(SessionPath, protectedBytes);
    }

    private static SavedSession? LoadSavedSession()
    {
        try
        {
            if (!File.Exists(SessionPath)) return null;
            var protectedBytes = File.ReadAllBytes(SessionPath);
            var json = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<SavedSession>(json);
        }
        catch
        {
            return null;
        }
    }

    private static void ClearSavedSession()
    {
        try
        {
            if (File.Exists(SessionPath)) File.Delete(SessionPath);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NavList.SelectedItem is not ListBoxItem item || PageTitle == null) return;
        var section = item.Tag?.ToString() ?? "Dashboard";
        PageTitle.Text = section;

        if (DashboardPanel != null) DashboardPanel.Visibility = section == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
        if (LogsPanel != null) LogsPanel.Visibility = section == "Logs" ? Visibility.Visible : Visibility.Collapsed;
        if (SettingsPanel != null) SettingsPanel.Visibility = section == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        if (AccountPanel != null) AccountPanel.Visibility = section == "Account" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddLog(string severity, string category, string message)
    {
        var entry = new LogEntry(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), severity, category, message);
        _allLogs.Insert(0, entry);
        ApplyLogFilter();
    }

    private void ApplyLogFilter()
    {
        if (LogsListView == null) return;
        var search = TxtLogSearch?.Text?.Trim() ?? string.Empty;
        var severity = (CmbLogSeverity?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All";

        _filteredLogs.Clear();
        foreach (var log in _allLogs)
        {
            if (severity != "All" && !string.Equals(log.Severity, severity, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrEmpty(search) &&
                !log.Message.Contains(search, StringComparison.OrdinalIgnoreCase) &&
                !log.Category.Contains(search, StringComparison.OrdinalIgnoreCase))
                continue;
            _filteredLogs.Add(log);
        }
    }

    private void LogFilter_Changed(object sender, RoutedEventArgs e) => ApplyLogFilter();
    private void RefreshLogs_Click(object sender, RoutedEventArgs e) => ApplyLogFilter();

    private void ClearLogs_Click(object sender, RoutedEventArgs e)
    {
        _allLogs.Clear();
        _filteredLogs.Clear();
    }

    private void LoadSavedApiUrl()
    {
        try
        {
            if (!File.Exists(ApiConfigPath)) return;
            var json = File.ReadAllText(ApiConfigPath);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("cloudApiUrl", out var prop))
            {
                var savedUrl = prop.GetString();
                if (TryNormalizeApiUrl(savedUrl, out var uri) && uri != null)
                {
                    _configuredApiUrl = uri.ToString().TrimEnd('/');
                    TxtCloudApiUrl.Text = FixedFssPlatformBaseUrl;
                }
            }
        }
        catch
        {
            AddLog("WARN", "Settings", "Unable to read saved Cloud API URL configuration.");
        }
    }

    private static bool TryNormalizeApiUrl(string? rawUrl, out Uri? normalizedUri)
    {
        normalizedUri = null;
        if (string.IsNullOrWhiteSpace(rawUrl)) return false;
        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        normalizedUri = uri;
        return true;
    }

    private const string FixedFssPlatformBaseUrl = "https://fssconnector.friendssoftwaresolutions.in";

    private string GetApiBaseUrl()
    {
        return FixedFssPlatformBaseUrl;
    }

    private static void SaveApiUrlToDisk(string normalizedUrl)
    {
        Directory.CreateDirectory(ConfigDirectory);
        var payload = JsonSerializer.Serialize(new { cloudApiUrl = normalizedUrl });
        File.WriteAllText(ApiConfigPath, payload);
    }

    private void SetConnectionStatus(bool connected)
    {
        var text = connected ? "Connected" : "Disconnected";
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(connected ? "#16A34A" : "#64748B"));

        TxtApiStatus.Text = text;
        TxtApiStatus.Foreground = brush;
        TxtDashApiStatus.Text = text;
        TxtDashApiStatus.Foreground = brush;
    }

    private async void SaveAndConnect_Click(object sender, RoutedEventArgs e)
    {
        if (!TryNormalizeApiUrl(TxtCloudApiUrl.Text, out var baseUri) || baseUri == null)
        {
            SetConnectionStatus(false);
            AddLog("WARN", "Connection", "Invalid Cloud API URL entered.");
            MessageBox.Show("Please enter a valid http:// or https:// Cloud API URL.", "Invalid URL", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var normalized = baseUri.ToString().TrimEnd('/');
            SaveApiUrlToDisk(normalized);

            using var response = await _httpClient.GetAsync(new Uri(normalized + "/health"));
            var ok = response.IsSuccessStatusCode;
            SetConnectionStatus(ok);
            AddLog(ok ? "INFO" : "WARN", "Connection", ok ? "Cloud API health check succeeded." : "Cloud API health check returned non-success status.");
        }
        catch
        {
            SetConnectionStatus(false);
            AddLog("ERROR", "Connection", "Cloud API health check failed.");
        }
    }

    private string? _lastRegisteredEmail;
    private string? _pendingSetupToken;
    private readonly CustomerDataApiClient _customerDataApiClient = new();
    private readonly ConnectorConfigStore _configStore = new();
    private System.Windows.Threading.DispatcherTimer? _tallyAutoConnectTimer;
    private bool _isAutoConnectingTally;
    private bool _manualTallyDisconnect;

    private async void Register_Click(object sender, RoutedEventArgs e)
    {
        var contactName = TxtRegContactName.Text?.Trim();
        var phone = TxtRegPhone.Text?.Trim();
        var email = TxtRegEmail.Text?.Trim();
        var companyName = TxtRegCompany.Text?.Trim();
        var location = TxtRegLocation.Text?.Trim();

        if (string.IsNullOrWhiteSpace(contactName) || string.IsNullOrWhiteSpace(phone) ||
            string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(companyName) ||
            string.IsNullOrWhiteSpace(location))
        {
            TxtAuthStatus.Text = "All five registration fields are required.";
            return;
        }

        BtnRegister.IsEnabled = false;
        try
        {
            var baseUrl = GetApiBaseUrl();
            var body = new StringContent(
                JsonSerializer.Serialize(new { contactName, phone, email, companyName, location }),
                Encoding.UTF8,
                "application/json");
            using var resp = await _httpClient.PostAsync($"{baseUrl}/v1/onboarding/register", body);
            if (resp.IsSuccessStatusCode)
            {
                _lastRegisteredEmail = email;
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var emailStatus = doc.RootElement.TryGetProperty("emailStatus", out var es) ? es.GetString() : "UNKNOWN";

                TxtVerifySerial.Clear();
                ShowAuthScreen("Verify");
                if (emailStatus == "ACCEPTED_BY_SMTP")
                {
                    BtnResendWelcome.Visibility = Visibility.Collapsed;
                    TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
                    TxtAuthStatus.Text = "Registration saved. Welcome Email accepted by mail server.";
                }
                else
                {
                    BtnResendWelcome.Visibility = Visibility.Visible;
                    TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309"));
                    TxtAuthStatus.Text = "Registration saved, but Welcome Email failed to send. Click 'Resend Welcome Email' to retry.";
                }
                AddLog("INFO", "Account", $"Customer registration submitted (emailStatus={emailStatus}).");
            }
            else
            {
                var errBody = await resp.Content.ReadAsStringAsync();
                string? apiError = null;
                try
                {
                    using var errDoc = JsonDocument.Parse(errBody);
                    if (errDoc.RootElement.TryGetProperty("error", out var ep))
                        apiError = ep.GetString();
                }
                catch { }

                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
                TxtAuthStatus.Text = (int)resp.StatusCode switch
                {
                    404 => "Registration service is unavailable. Contact support.",
                    400 or 422 => string.IsNullOrWhiteSpace(apiError)
                        ? "Invalid registration details. Please check your email, phone, and required fields."
                        : $"Invalid registration details ({apiError}).",
                    409 => apiError == "DUPLICATE_EMAIL"
                        ? "Email already registered."
                        : "An account with these registration details already exists.",
                    503 => "Database temporarily unavailable. Please try again shortly.",
                    >= 500 => apiError == "EMAIL_DELIVERY_FAILED"
                        ? "Email delivery failed. Please try again later."
                        : "Server unavailable. Please try again later.",
                    _ => $"Registration rejected (HTTP {(int)resp.StatusCode})."
                };
                AddLog("WARN", "Account", $"Registration failed (POST /v1/onboarding/register -> HTTP {(int)resp.StatusCode}): {TxtAuthStatus.Text}");
            }
        }
        catch (Exception ex)
        {
            TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
            TxtAuthStatus.Text = $"Cannot connect to cloud service ({GetApiBaseUrl()}): {ex.GetType().Name} - {ex.Message}";
            AddLog("ERROR", "Account", $"Cloud connection failed ({GetApiBaseUrl()}): {ex.GetType().Name}");
        }
        finally
        {
            BtnRegister.IsEnabled = true;
        }
    }

    private async void ResendWelcome_Click(object sender, RoutedEventArgs e)
    {
        var email = _lastRegisteredEmail ?? TxtRegEmail.Text?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            TxtAuthStatus.Text = "Enter your registered email on the Registration screen first.";
            return;
        }

        BtnResendWelcome.IsEnabled = false;
        try
        {
            var baseUrl = GetApiBaseUrl();
            var body = new StringContent(JsonSerializer.Serialize(new { email }), Encoding.UTF8, "application/json");
            using var resp = await _httpClient.PostAsync($"{baseUrl}/v1/onboarding/resend-welcome", body);
            if (resp.IsSuccessStatusCode)
            {
                BtnResendWelcome.Visibility = Visibility.Collapsed;
                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
                TxtAuthStatus.Text = "Welcome Email accepted by mail server. Check your inbox for the FSS Serial Number and Activation Key.";
            }
            else
            {
                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
                TxtAuthStatus.Text = $"Unable to resend Welcome Email (HTTP {(int)resp.StatusCode}).";
            }
        }
        catch (Exception ex)
        {
            TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
            TxtAuthStatus.Text = $"Cannot connect to cloud service: {ex.GetType().Name}";
        }
        finally
        {
            BtnResendWelcome.IsEnabled = true;
        }
    }

    private async void VerifySerial_Click(object sender, RoutedEventArgs e)
    {
        var serialNumber = TxtVerifySerial.Text?.Trim();
        var activationKey = TxtVerifyKey.Text?.Trim();
        if (string.IsNullOrWhiteSpace(serialNumber) || string.IsNullOrWhiteSpace(activationKey))
        {
            TxtAuthStatus.Text = "Enter both Tally Serial Number and Activation Key.";
            return;
        }

        BtnVerifySerial.IsEnabled = false;
        try
        {
            var baseUrl = GetApiBaseUrl();
            var body = new StringContent(
                JsonSerializer.Serialize(new { serialNumber, activationKey }),
                Encoding.UTF8,
                "application/json");
            using var resp = await _httpClient.PostAsync($"{baseUrl}/v1/onboarding/verify-serial", body);
            if (resp.IsSuccessStatusCode)
            {
                var okBody = await resp.Content.ReadAsStringAsync();
                try
                {
                    using var okDoc = JsonDocument.Parse(okBody);
                    if (okDoc.RootElement.TryGetProperty("setupToken", out var st))
                        _pendingSetupToken = st.GetString();
                }
                catch { }
                TxtVerifyKey.Clear();
                ShowAuthScreen("PasswordSetup");
                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
                TxtAuthStatus.Text = "Verification successful. Account activated successfully. Please set your password.";
                AddLog("INFO", "Account", "Serial number verified and account activated.");
            }
            else
            {
                var errBody = await resp.Content.ReadAsStringAsync();
                string? apiError = null;
                try
                {
                    using var errDoc = JsonDocument.Parse(errBody);
                    if (errDoc.RootElement.TryGetProperty("error", out var ep))
                        apiError = ep.GetString();
                }
                catch { }

                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
                TxtAuthStatus.Text = (int)resp.StatusCode switch
                {
                    401 or 404 => "Invalid serial number or activation key.",
                    410 => "Activation key expired.",
                    409 => "Activation key has already been used.",
                    403 => apiError switch
                    {
                        "DESKTOP_ACCESS_DISABLED" => "Desktop access disabled.",
                        "CUSTOMER_SUSPENDED" or "LICENCE_SUSPENDED_OR_REVOKED" or "LICENCE_EXPIRED_OR_INACTIVE" => "Licence suspended or revoked.",
                        _ => string.IsNullOrWhiteSpace(apiError)
                            ? "Verification denied (HTTP 403)."
                            : $"Verification denied ({apiError})."
                    },
                    _ => $"Serial verification rejected (HTTP {(int)resp.StatusCode})."
                };
            }
        }
        catch
        {
            TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
            TxtAuthStatus.Text = "Unable to reach Cloud API.";
        }
        finally
        {
            BtnVerifySerial.IsEnabled = true;
        }
    }

    private async void SetPassword_Click(object sender, RoutedEventArgs e)
    {
        var token = _pendingSetupToken ?? string.Empty;
        var pwd = PwdNewPassword.Password;
        var confirm = PwdConfirmPassword.Password;

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(pwd) || pwd.Length < 8)
        {
            TxtAuthStatus.Text = "Enter the setup token and a password of at least 8 characters.";
            return;
        }
        if (pwd != confirm)
        {
            TxtAuthStatus.Text = "Passwords do not match.";
            return;
        }

        BtnSetPassword.IsEnabled = false;
        try
        {
            var baseUrl = GetApiBaseUrl();
            var body = new StringContent(
                JsonSerializer.Serialize(new { token, password = pwd }),
                Encoding.UTF8,
                "application/json");
            using var resp = await _httpClient.PostAsync($"{baseUrl}/v1/onboarding/setup-password", body);
            if (resp.IsSuccessStatusCode)
            {
                _pendingSetupToken = null;
                PwdNewPassword.Clear();
                PwdConfirmPassword.Clear();
                ShowAuthScreen("Login");
                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
                TxtAuthStatus.Text = "Password configured. Please log in with your Connector ID (email) and password.";
                AddLog("INFO", "Account", "Customer password configured.");
            }
            else
            {
                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
                TxtAuthStatus.Text = $"Password setup failed (HTTP {(int)resp.StatusCode}).";
            }
        }
        catch
        {
            TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
            TxtAuthStatus.Text = "Unable to reach Cloud API.";
        }
        finally
        {
            BtnSetPassword.IsEnabled = true;
        }
    }

    private void ToggleLoginPassword_Click(object sender, RoutedEventArgs e)
    {
        if (TxtLoginPasswordVisible.Visibility == Visibility.Visible)
        {
            PwdLoginPassword.Password = TxtLoginPasswordVisible.Text;
            TxtLoginPasswordVisible.Visibility = Visibility.Collapsed;
            PwdLoginPassword.Visibility = Visibility.Visible;
            BtnToggleLoginPassword.Content = "👁";
        }
        else
        {
            TxtLoginPasswordVisible.Text = PwdLoginPassword.Password;
            PwdLoginPassword.Visibility = Visibility.Collapsed;
            TxtLoginPasswordVisible.Visibility = Visibility.Visible;
            BtnToggleLoginPassword.Content = "🙈";
        }
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        var connectorId = TxtLoginEmail.Text?.Trim();
        var password = TxtLoginPasswordVisible.Visibility == Visibility.Visible
            ? TxtLoginPasswordVisible.Text
            : PwdLoginPassword.Password;
        if (string.IsNullOrWhiteSpace(connectorId) || string.IsNullOrWhiteSpace(password))
        {
            TxtAuthStatus.Text = "Enter both Connector ID (email) and password.";
            return;
        }

        BtnLogin.IsEnabled = false;
        try
        {
            var baseUrl = GetApiBaseUrl();
            var body = new StringContent(
                JsonSerializer.Serialize(new { connectorId, password }),
                Encoding.UTF8,
                "application/json");
            using var resp = await _httpClient.PostAsync($"{baseUrl}/v1/onboarding/login", body);
            if (resp.IsSuccessStatusCode)
            {
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var token = doc.RootElement.TryGetProperty("token", out var tok) ? (tok.GetString() ?? string.Empty)
                    : (doc.RootElement.TryGetProperty("accessToken", out var atok) ? (atok.GetString() ?? string.Empty) : string.Empty);
                var refreshToken = doc.RootElement.TryGetProperty("refreshToken", out var rtok) ? rtok.GetString() : null;
                var companyName = doc.RootElement.TryGetProperty("companyName", out var comp) ? (comp.GetString() ?? "Activated Customer") : "Activated Customer";

                _sessionToken = token;
                SaveSessionSecurely(new SavedSession(token, connectorId, companyName, connectorId));
                _configStore.SavePlatformSession(token, refreshToken);
                PwdLoginPassword.Clear();
                TxtLoginPasswordVisible.Clear();
                TxtAuthStatus.Text = string.Empty;

                ShowMainConnector(companyName, connectorId, connectorId);
                SetConnectionStatus(true);
                AddLog("INFO", "Account", "Customer logged in.");
            }
            else
            {
                TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
                TxtAuthStatus.Text = $"Login rejected (HTTP {(int)resp.StatusCode}).";
            }
        }
        catch
        {
            TxtAuthStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
            TxtAuthStatus.Text = "Unable to reach Cloud API.";
        }
        finally
        {
            BtnLogin.IsEnabled = true;
        }
    }

    private void DeactivateAccount_Click(object sender, RoutedEventArgs e)
    {
        ClearSavedSession();
        ShowAuthGate("Login");
        AddLog("INFO", "Account", "Desktop Connector deactivated / signed out.");
    }

    private void StartTallyAutoConnect()
    {
        if (_tallyAutoConnectTimer == null)
        {
            _tallyAutoConnectTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(5)
            };
            _tallyAutoConnectTimer.Tick += async (_, _) => await TryAutoConnectTallyAsync();
        }
        _tallyAutoConnectTimer.Start();
        _ = TryAutoConnectTallyAsync();
    }

    private async Task TryAutoConnectTallyAsync()
    {
        if (_isAutoConnectingTally) return;

        if (TxtDashTallyStatus.Text == "Connected")
        {
            var alive = false;
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                using var cts = new System.Threading.CancellationTokenSource(1000);
                await tcp.ConnectAsync("127.0.0.1", 9000, cts.Token);
                alive = tcp.Connected;
            }
            catch
            {
                alive = false;
            }

            if (!alive)
            {
                await _connectionManager.DisconnectAsync();
                _selectedCompany = null;
                TxtDashTallyStatus.Text = "Disconnected";
                TxtDashCompany.Text = "None";
                TxtDashSyncOverview.Text = "Tally closed — disconnected automatically.";
                AddLog("INFO", "Connection", "Tally closed — disconnected automatically.");
            }
            return;
        }

        if (_manualTallyDisconnect) return;

        _isAutoConnectingTally = true;
        try
        {
            var status = await _connectionManager.ConnectAsync("127.0.0.1", 9000);
            if (status.State == TallyConnectionState.ConnectedUnknownProduct)
            {
                status = await _connectionManager.SelectProductAsync(TallyVersion.TallyPrime);
            }

            if (status.State == TallyConnectionState.Connected ||
                status.State == TallyConnectionState.ConnectedUnknownProduct)
            {
                TxtDashTallyStatus.Text = "Connected";
                TxtDashSyncOverview.Text = "Tally connected automatically.";
                AddLog("INFO", "Connection", "Tally connected automatically.");
            }
        }
        catch
        {
            // Tally not running yet; will retry on next tick.
        }
        finally
        {
            _isAutoConnectingTally = false;
        }
    }

    private async void ConnectTally_Click(object sender, RoutedEventArgs e)
    {
        _manualTallyDisconnect = false;
        var status = await _connectionManager.ConnectAsync("127.0.0.1", 9000);
        var userSelectedProduct = false;
        if (status.State == TallyConnectionState.ConnectedUnknownProduct)
        {
            var choice = MessageBox.Show(
                "Tally XML endpoint is responding, but product identification is inconclusive.\n\nClick YES for TallyPrime, NO for Tally.ERP 9, or CANCEL to keep Unknown.",
                "Select Tally Product",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.Yes)
            {
                userSelectedProduct = true;
                status = await _connectionManager.SelectProductAsync(TallyVersion.TallyPrime);
            }
            else if (choice == MessageBoxResult.No)
            {
                userSelectedProduct = true;
                status = await _connectionManager.SelectProductAsync(TallyVersion.TallyERP9);
            }
        }

        var connected = status.State == TallyConnectionState.Connected ||
                        (userSelectedProduct && status.State == TallyConnectionState.ConnectedUnknownProduct);
        TxtDashTallyStatus.Text = connected ? "Connected" : "Disconnected";
        if (connected && _connectionManager.ActiveAdapter != null)
        {
            var companies = await _connectionManager.ActiveAdapter.GetCompaniesAsync();
            if (companies.Count > 0)
            {
                _selectedCompany = companies[0].Name;
                var existing = _configStore.Load();
                _configStore.Save(existing with
                {
                    SelectedCompany = _selectedCompany,
                    SelectedProduct = status.DetectedProduct
                });
                TxtDashCompany.Text = _selectedCompany;
                TxtDashSyncOverview.Text = $"Tally connected ({_selectedCompany}).";
            }
            else
            {
                TxtDashSyncOverview.Text = "Tally connected, but no open company was found.";
            }
        }
        else
        {
            TxtDashSyncOverview.Text = status.ErrorMessage ?? "Tally connection failed.";
        }
        AddLog(connected ? "INFO" : "WARN", "Connection", TxtDashSyncOverview.Text);
    }

    private async void DisconnectTally_Click(object sender, RoutedEventArgs e)
    {
        _manualTallyDisconnect = true;
        await _connectionManager.DisconnectAsync();
        _selectedCompany = null;
        TxtDashTallyStatus.Text = "Disconnected";
        TxtDashCompany.Text = "None";
        TxtDashSyncOverview.Text = "Disconnected from Tally.";
        AddLog("INFO", "Connection", "Disconnected from Tally.");
    }

    private async void TestCustomerApi_Click(object sender, RoutedEventArgs e)
    {
        var cfg = BuildCustomerApiConfigFromInputs();
        var result = await _customerDataApiClient.ValidateConnectionAsync(cfg);
        UpdateCustomerApiStatus(result);
        AddLog(result.IsValid ? "INFO" : "WARN", "Settings", $"Customer API test: {result.Message}");
    }

    private async void BtnPreviewPendingData_Click(object sender, RoutedEventArgs e)
    {
        BtnPreviewPendingData.IsEnabled = false;
        TxtPreviewSummary.Text = "Loading pending masters and vouchers...";
        TxtPreviewDetails.Text = string.Empty;
        try
        {
            var cfg = BuildCustomerApiConfigFromInputs();
            var mastersJson = await _customerDataApiClient.PullMastersJsonAsync(cfg);
            var vouchersJson = await _customerDataApiClient.PullVouchersJsonAsync(cfg);
            using var mDoc = System.Text.Json.JsonDocument.Parse(mastersJson);
            using var vDoc = System.Text.Json.JsonDocument.Parse(vouchersJson);
            var mItems = mDoc.RootElement.GetProperty("items");
            var vItems = vDoc.RootElement.GetProperty("items");
            var lines = new List<string>();
            foreach (var m in mItems.EnumerateArray())
            {
                var id = m.TryGetProperty("id", out var idEl) ? idEl.ToString() : "?";
                var name = m.TryGetProperty("payload", out var p) && p.TryGetProperty("name", out var n) ? n.GetString() : "";
                lines.Add($"[MASTER #{id}] {name}");
            }
            foreach (var v in vItems.EnumerateArray())
            {
                var id = v.TryGetProperty("id", out var idEl) ? idEl.ToString() : "?";
                var p = v.TryGetProperty("payload", out var pEl) ? pEl : default;
                var num = p.ValueKind == System.Text.Json.JsonValueKind.Object && p.TryGetProperty("voucherNumber", out var n) ? n.GetString() : "";
                var vtype = p.ValueKind == System.Text.Json.JsonValueKind.Object && p.TryGetProperty("voucherType", out var t) ? t.GetString() : "";
                var vdate = p.ValueKind == System.Text.Json.JsonValueKind.Object && p.TryGetProperty("voucherDate", out var d) ? d.GetString() : "";
                lines.Add($"[VOUCHER #{id}] {vtype} {num} ({vdate})");
            }
            TxtPreviewSummary.Text = $"Pending Masters: {mItems.GetArrayLength()} | Pending Vouchers: {vItems.GetArrayLength()} (Read-Only)";
            TxtPreviewDetails.Text = lines.Count == 0 ? "No pending records." : string.Join(Environment.NewLine, lines);
        }
        catch (Exception ex)
        {
            TxtPreviewSummary.Text = $"Preview failed ({ex.GetType().Name}).";
        }
        finally
        {
            BtnPreviewPendingData.IsEnabled = true;
        }
    }

    private async void SaveCustomerApi_Click(object sender, RoutedEventArgs e)
    {
        var cfg = BuildCustomerApiConfigFromInputs();
        var result = await _customerDataApiClient.ValidateConnectionAsync(cfg);
        UpdateCustomerApiStatus(result);
        if (!result.IsValid)
        {
            AddLog("WARN", "Settings", $"Customer API not saved: {result.Message}");
            return;
        }
        _configStore.SaveCustomerApiSettings(
            cfg.BaseUrl,
            cfg.AuthType,
            string.IsNullOrEmpty(PwdCustomerCredential.Password) ? null : PwdCustomerCredential.Password,
            cfg.TenantId,
            cfg.CompanyIdentifier);
        PwdCustomerCredential.Clear();
        AddLog("INFO", "Settings", "Customer Data API configuration saved securely (DPAPI).");
    }

    private CustomerApiConfig BuildCustomerApiConfigFromInputs()
    {
        var saved = _configStore.Load();
        var authText = (CmbCustomerAuthType.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "None";
        Enum.TryParse<CustomerApiAuthType>(authText, out var authType);
        var cred = string.IsNullOrEmpty(PwdCustomerCredential.Password)
            ? _configStore.GetDecryptedCustomerCredential(saved)
            : PwdCustomerCredential.Password;
        if (authType == CustomerApiAuthType.None && !string.IsNullOrEmpty(cred))
        {
            authType = saved.CustomerApiAuthType != CustomerApiAuthType.None
                ? saved.CustomerApiAuthType
                : CustomerApiAuthType.ApiKeyHeader;
        }
        var url = TxtCustomerApiUrl.Text?.Trim() ?? string.Empty;
        var isLoopback = Uri.TryCreate(url, UriKind.Absolute, out var parsedUri) && parsedUri.IsLoopback;
        return new CustomerApiConfig(
            url,
            authType,
            cred,
            TxtCustomerTenantId.Text?.Trim(),
            TxtCustomerCompanyId.Text?.Trim(),
            RequireHttps: !isLoopback);
    }

    private void UpdateCustomerApiStatus(CustomerApiValidationResult result)
    {
        (TxtCustomerApiStatus.Text, var color) = result.Status switch
        {
            CustomerApiConnectionStatus.Connected => ("Connected", "#16A34A"),
            CustomerApiConnectionStatus.AuthenticationFailed => ("Authentication Failed", "#B91C1C"),
            CustomerApiConnectionStatus.InvalidApi => ("Invalid API", "#B91C1C"),
            CustomerApiConnectionStatus.IncompatibleApi => ("Incompatible API", "#B45309"),
            CustomerApiConnectionStatus.ServerUnavailable => ("Server Unavailable", "#B91C1C"),
            _ => ("Disconnected", "#64748B")
        };
        TxtCustomerApiStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    private async void SyncNow_Click(object sender, RoutedEventArgs e)
    {
        TxtDashSyncOverview.Text = "Requesting manual sync from FSSTallyConnectorService...";
        try
        {
            using var pipe = new System.IO.Pipes.NamedPipeClientStream(".", "FSSTallyConnectorService_IPC", System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.Asynchronous);
            await pipe.ConnectAsync(3000);
            using var writer = new System.IO.StreamWriter(pipe, System.Text.Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
            using var reader = new System.IO.StreamReader(pipe, System.Text.Encoding.UTF8, leaveOpen: true);
            await writer.WriteLineAsync("SYNC_NOW");
            var reply = await reader.ReadLineAsync() ?? "NO_RESPONSE";
            TxtDashSyncOverview.Text = reply switch
            {
                "SYNC_BUSY" => "Sync already in progress on service.",
                "SYNC_COMPLETED" => "Service synchronization completed.",
                _ => $"Service response: {reply}"
            };
            AddLog("INFO", "Synchronization", TxtDashSyncOverview.Text);
        }
        catch (Exception ex)
        {
            TxtDashSyncOverview.Text = $"Service unavailable ({ex.GetType().Name}).";
            AddLog("WARN", "Synchronization", TxtDashSyncOverview.Text);
        }
    }
}

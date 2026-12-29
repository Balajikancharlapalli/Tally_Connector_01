# Desktop Binary Verification Report — v1.0.0

## 1. Why `FSS.Connector.Desktop.exe` SHA-256 Was Unchanged
In .NET (`net10.0-windows`), `FSS.Connector.Desktop.exe` (`162,304 bytes`, SHA-256: `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE`) is the **native .NET apphost stub** that loads `FSS.Connector.Desktop.dll`. All compiled C# code—including `MainWindow.xaml.cs` and `GetApiBaseUrl()`—is compiled into **`FSS.Connector.Desktop.dll`**.

## 2. Compiled Assembly Verification (`publish\FSS.Connector.Desktop.dll`)
- **Path:** `src\Desktop\FSS.Connector.Desktop\bin\Release\net10.0-windows\win-x64\publish\FSS.Connector.Desktop.dll`
- **Size:** `67,584 bytes`
- **LastWriteTime:** `2026-12-11 13:02:14` (after the `MainWindow.xaml.cs` fix)
- **SHA-256:** `9FF06568D39231024F20B4F389FA16FC2357CBA193908DA6E1841D14E61953CC`

## 3. Installer Verification
- **Path:** `installer\output\FSS-Tally-Connector-Setup.exe`
- **Size:** `46,662,595 bytes`
- **SHA-256:** `B68B9E4327006750FAB0EC515D410BF35D97A8701BD29BFF2492362A313BCFAE`

## 4. Publish Command
```powershell
dotnet publish src\Desktop\FSS.Connector.Desktop\FSS.Connector.Desktop.csproj -c Release -r win-x64 --self-contained true --no-restore
```

## 5. Final Assembly & Source Verification
- `GetApiBaseUrl` symbol verified in `publish\FSS.Connector.Desktop.dll` (`UTF8_GetApiBaseUrl: True`).
- `GetApiBaseUrl()` in `MainWindow.xaml.cs` returns `FixedFssPlatformBaseUrl = "https://fssconnector.friendssoftwaresolutions.in"` for `/v1/onboarding/register`, `/v1/onboarding/verify-serial`, `/v1/onboarding/setup-password`, `/v1/onboarding/login`, and `/v1/sessions/me`.
- Stale `api_config.json` values cannot override `GetApiBaseUrl()`.
- Customer Data API configuration remains independently configurable via `CustomerDataApiClient` and `ConnectorConfigStore`.

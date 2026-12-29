# Phase 9 IPC / Cross-Process Lock Hang — Root-Cause Report

**Date:** 2026-12-04  
**Version:** 1.0.0-PROD  

## 1. Root Cause
In `ServiceIpcClient.SendCommandAsync` (`src/Synchronization/FSS.Sync.Engine/ServiceIpc.cs`), `client.ConnectAsync(timeoutMs)` had a timeout, but `writer.WriteLineAsync(command)` and `reader.ReadLineAsync()` had **no `CancellationToken` / timeout**. Additionally, `ServiceIpcServer` used `maxNumberOfServerInstances: 1`, so back-to-back client calls could race with pipe disposal/recreation and leave `reader.ReadLineAsync()` blocked indefinitely.

## 2. Fixes Applied
- **`ServiceIpc.cs`:**
  - Added `using var cts = new CancellationTokenSource(timeoutMs);` in `ServiceIpcClient.SendCommandAsync` and passed `cts.Token` to `ConnectAsync`, `WriteLineAsync`, and `ReadLineAsync`.
  - Increased `NamedPipeServerStream` `maxNumberOfServerInstances` from `1` to `4`.
- **`Phase9DesktopServiceTests.cs`:**
  - Split `ServiceIpc_ValidatesCommands_And_CrossProcessLockAcquires` into `ServiceIpc_ValidatesCommands_And_Responds` and `CrossProcessCompanyLock_AcquiresAndReleases` (using a unique per-test company name).

## 3. Verification Commands (Run in Normal Windows PowerShell)
```powershell
cd C:\Users\Balu\.gemini\antigravity\scratch\FSS-Tally-Connector
dotnet build FSS-Tally-Connector.sln --no-incremental
1..3 | ForEach-Object { dotnet test tests\Unit\FSS.Connector.Tests.csproj --no-build --filter "FullyQualifiedName~Phase9DesktopServiceTests" --logger "console;verbosity=normal" }
dotnet test tests\Unit\FSS.Connector.Tests.csproj --no-build --logger "console;verbosity=normal"
```

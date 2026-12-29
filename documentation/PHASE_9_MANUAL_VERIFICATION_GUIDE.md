# Phase 9 – Manual Production Verification Guide

**Date:** 2026-12-04  
**Version:** 1.0.0-PROD  
**Status:** **PASSED** (Both Windows Service lifecycle and Multi-Process IPC verified)  

## Check 1 – Windows Service Lifecycle (Elevated PowerShell)
```powershell
cd C:\Users\Balu\.gemini\antigravity\scratch\FSS-Tally-Connector
$svcName = "FSSTallyConnectorService"
$outDir = "C:\Temp\FSSService"
$exePath = "$outDir\FSS.Connector.Service.exe"

if (Get-Service -Name $svcName -ErrorAction SilentlyContinue) {
    throw "Service '$svcName' already exists. Aborting to avoid modifying an existing service."
}

dotnet publish src\Services\FSS.Connector.Service\FSS.Connector.Service.csproj -c Release -o $outDir
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exePath)) { throw "Publish failed or executable missing: $exePath" }

$created = $false
try {
    sc.exe create $svcName binPath= "`"$exePath`"" start= demand | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "sc.exe create failed with exit code $LASTEXITCODE" }
    $created = $true

    sc.exe start $svcName | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "sc.exe start failed with exit code $LASTEXITCODE" }

    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Service $svcName).Status -ne 'Running' -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
    if ((Get-Service $svcName).Status -ne 'Running') { throw "Service did not reach Running state." }
    Write-Host "PASS: Service is Running."

    $log = Get-ChildItem "C:\ProgramData\FSS\TallyConnector\logs\connector-*.log" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($log) { Get-Content $log.FullName -Tail 20 } else { Write-Host "No log file found yet." }

    sc.exe stop $svcName | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "sc.exe stop failed with exit code $LASTEXITCODE" }

    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Service $svcName).Status -ne 'Stopped' -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
    if ((Get-Service $svcName).Status -ne 'Stopped') { throw "Service did not reach Stopped state." }
    Write-Host "PASS: Service is Stopped."
}
finally {
    if ($created) {
        sc.exe stop $svcName 2>$null | Out-Null
        sc.exe delete $svcName | Out-Host
    }
}
```

## Check 2 – Multi-Process Named-Pipe IPC (`tests/ManualIpcHarness`)
- **Harness Files:** `tests/ManualIpcHarness/ManualIpcHarness.csproj`, `tests/ManualIpcHarness/Program.cs` (uses production `ServiceIpcServer` and `ServiceIpcClient` on `FSS.TallyConnector.IPC`).

1. **Build:** `dotnet build tests\ManualIpcHarness\ManualIpcHarness.csproj`
2. **Terminal 1 (Process A – Server):** `dotnet run --project tests\ManualIpcHarness\ManualIpcHarness.csproj -- server`
3. **Terminal 2 (Process B – Client):** `dotnet run --project tests\ManualIpcHarness\ManualIpcHarness.csproj -- client`
4. **Shutdown Test:** Press `Enter` in Terminal 1 to stop Process A, then re-run Terminal 2 to confirm bounded timeout (2000 ms, no hang).

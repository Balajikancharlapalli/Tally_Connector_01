# Phase 11.18 — Safe IPC Client Diagnostic Report

## 1. Diagnostic Client & Hard Timeout Mechanism
- **Standalone Client:** `IpcDiag.exe` (.NET 10, `NamedPipeClientStream(".", "FSSTallyConnectorService_IPC", PipeDirection.InOut, PipeOptions.Asynchronous)`), 4s `CancellationTokenSource` + `await using` async disposal, supervised by PowerShell `WaitForExit(5000)` + `Stop-Process -Force`.

## 2. Stage Timings & Results (`STATUS`, `HISTORY`, `BAD_CMD`)
- **`STATUS`:** Stage 1 (`4ms`) -> Stage 2 (`28ms`) -> **Stage 3 (`48ms`, Pipe connection established)** -> **Stage 4 (`pipe.WriteAsync`) timed out** (`OperationCanceledException` at 4s).
- **`HISTORY`:** Stage 1 (`7ms`) -> Stage 2 (`35ms`) -> **Stage 3 (`57ms`, Pipe connection established)** -> **Stage 4 (`pipe.WriteAsync`) timed out** (`OperationCanceledException` at 4s).
- **`BAD_CMD`:** Stage 1 (`5ms`) -> Stage 2 (`88ms`) -> **Stage 3 (`119ms`, Pipe connection established)** -> **Stage 4 (`pipe.WriteAsync`) timed out** (`OperationCanceledException` at 4s).

## 3. Exact Last Successful Stage & Root Cause
- **Last Successful Stage:** **Stage 3 — Pipe connection established** (`48ms`–`119ms`).
- **Root Cause:** `NamedPipeClientStream.ConnectAsync` succeeds, but `pipe.WriteAsync` blocks until cancelled, proving `FSSTallyConnectorService` has a listening pipe instance (`\\.\pipe\FSSTallyConnectorService_IPC`) that is **not** reading/draining incoming bytes (e.g. `RunIpcServerAsync` is blocked on an earlier connection or not advancing to `ReadLineAsync`).

## 4. Desktop Integration Audit
- `MainWindow.xaml.cs` `SyncNow_Click` uses `NamedPipeClientStream` (`FSSTallyConnectorService_IPC`, `SYNC_NOW`) and does **not** invoke `SyncOrchestrator` directly.

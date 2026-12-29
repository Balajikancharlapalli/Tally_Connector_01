# Phase 11.17 — IPC Server Lifecycle Diagnostic Report

## 1. Installed Service & Pipe Verification
- **Installed Service Executable:** `C:\Program Files\Friends Software Solutions\FSS Tally Connector\service\FSS.Connector.Service.exe`
  - **Installed SHA-256:** `4C4F20445AC799E5958365D84D3851517B508C563CD7E7950A846A88F0B34D8E`
  - **Release Publish SHA-256:** `4C4F20445AC799E5958365D84D3851517B508C563CD7E7950A846A88F0B34D8E` (**Exact match**)
- **Service State:** `Running` (`PID: 27652`, `StartMode: Auto`, `LocalSystem`)
- **Named Pipe Existence:** `\\.\pipe\FSSTallyConnectorService_IPC` **EXISTS** (`[System.IO.Directory]::GetFiles("\\.\pipe\")`).

## 2. Diagnostic Stage Results
- **Last Successful Stage:** Pipe creation & existence verified (`\\.\pipe\FSSTallyConnectorService_IPC` present).
- **Client Connection / Request / Response:** `task-1777` hung inside `Test-IpcBounded` and was terminated.
- **Why the 3-second timeout did not terminate `task-1777`:** Calling `$pipe.Dispose()` on a `NamedPipeClientStream` while an async `ReadLineAsync()` is still pending on the same handle blocks in `Dispose()` until the OS pipe I/O completes or is cancelled.
- **Root Cause Status:** **NOT YET ESTABLISHED** for the server-side response hang (pipe exists and service is running, but client read/dispose blocked).
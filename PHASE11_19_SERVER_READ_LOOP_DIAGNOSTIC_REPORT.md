# Phase 11.19 — Named-Pipe Server Read Loop Diagnostic & Fix Report

## 1. Exact Root Cause
In `src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs`:
1. `NamedPipeServerStreamAcl.Create` used `inBufferSize = 0, outBufferSize = 0`, which caused `NamedPipeClientStream.WriteAsync` to block waiting for the server to read.
2. `StreamReader.ReadLineAsync` on `PipeStream` could block across connections instead of using cancellable `server.ReadAsync(buf, reqCts.Token)`.

## 2. Fix & Files Changed
- **Modified:** `src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs` (backup: `SyncBackgroundWorker.cs.bak.phase11_19`)
  - Set `inBufferSize = 4096, outBufferSize = 4096`.
  - Replaced `StreamReader`/`StreamWriter` with direct `server.ReadAsync(buf, reqCts.Token)` and `server.WriteAsync(outBytes, reqCts.Token)` + `FlushAsync(reqCts.Token)`.
  - Added timestamped `IPC[{ConnId}]` stage logging.
- **Installer (`installer/output/FSS-Tally-Connector-Setup.exe`):** `SHA-256: D622B422000BC28814A10EE36DA95C24CEFF192241372232F8E7D7AB827E2C45`, `INSTALL_EXIT_CODE: 0`.

## 3. Live Installed Service Verification (`IpcDiag.exe`)
- **`STATUS`:** `EXIT_CODE: 0` -> `STATUS|RUNNING|AUTO=False|BUSY=False` (**25ms**)
- **`HISTORY`:** `EXIT_CODE: 0` -> `HISTORY|NONE` (**29ms**)
- **`BAD_CMD`:** `EXIT_CODE: 0` -> `INVALID_COMMAND` (**22ms**)

## 4. Regression & Restrictions
- `AutoSyncEnabled=false` preserved; no `SYNC_NOW` or live writes executed.
- **.NET Release (`dotnet test FSS-Tally-Connector.sln -c Release`):** **60 passed, 0 failed, 10 skipped**.

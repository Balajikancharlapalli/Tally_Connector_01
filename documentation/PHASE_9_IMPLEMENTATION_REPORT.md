# Phase 9 Implementation Report – Desktop Dashboard & Background Service

**Date:** 2026-12-04  
**Version:** 1.0.0-PROD  
**Organization:** Friends Software Solutions  

## 1. Files Modified / Created in Phase 9
- `src/Core/FSS.Connector.Core/Models/TallyEnums.cs` — Added `ErrorCodes.ApiUnauthorized` (`API_UNAUTHORIZED`).
- `src/Infrastructure/API/CloudApiClient.cs` — Mapped HTTP `401`/`403` to `ErrorCodes.ApiUnauthorized`.
- `src/Synchronization/FSS.Sync.Engine/ConnectorConfigStore.cs` — DPAPI-protected configuration persistence.
- `src/Synchronization/FSS.Sync.Engine/SyncHistoryStore.cs` — Sync job history persistence & filtering.
- `src/Synchronization/FSS.Sync.Engine/SyncOrchestrator.cs` — Added `Pause()`, `Resume()`, `IsPaused`.
- `src/Services/FSS.Connector.Service/SyncBackgroundWorker.cs` — Hosted background sync worker using `SyncOrchestrator`.
- `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs` — Wired sync buttons, pause/resume, and history recording.
- `src/Synchronization/FSS.Sync.Engine/CrossProcessCompanyLock.cs` — Named `Semaphore(1, 1)` cross-process company lock (thread-agnostic, safe across `async`/`await` continuations).
- `src/Synchronization/FSS.Sync.Engine/ServiceIpc.cs` — Named-pipe IPC (`PipeTransmissionMode.Byte`, `STATUS`/`PAUSE`/`RESUME`/`CANCEL`/`HISTORY`).
- `tests/Unit/Phase9DesktopServiceTests.cs` — Added DPAPI config, sync history, pause/resume, and in-process IPC/lock tests.

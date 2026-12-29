using FSS.Connector.Core.Models;

namespace FSS.Sync.Engine.Models;

public enum SyncEntityType
{
    Masters = 0,
    Vouchers = 1,
    All = 2
}

public record SyncRetryPolicy(int MaxRetries = 3, int BaseDelayMs = 200);

public record SyncCheckpoint(
    string CompanyName,
    SyncDirection Direction,
    DateTime LastSyncedAtUtc,
    int ExportedCount,
    int ImportedCount
);

public record SyncConflict(
    string RecordType,
    string SourceRecordId,
    string Reason,
    DateTime DetectedAtUtc
);

public record SyncJobResult(
    string JobId,
    string CompanyName,
    SyncDirection Direction,
    SyncStatus Status,
    int ExportedCount,
    int ImportedCount,
    int SkippedCount,
    int ConflictCount,
    int FailedCount,
    IReadOnlyList<SyncConflict> Conflicts,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    DateTime StartedAtUtc = default,
    DateTime CompletedAtUtc = default
);

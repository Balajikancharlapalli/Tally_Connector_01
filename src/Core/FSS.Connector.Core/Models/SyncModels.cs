namespace FSS.Connector.Core.Models;

public class SyncRecord
{
    public string CustomerId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public string IntegrationId { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = "TALLY";
    public string SourceRecordId { get; set; } = string.Empty;
    public string RecordType { get; set; } = string.Empty;
    public OperationType OperationType { get; set; }
    public DateTime CreatedTimestamp { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedTimestamp { get; set; } = DateTime.UtcNow;
    public SyncStatus SyncStatus { get; set; } = SyncStatus.Pending;
    public int RetryCount { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
}

public enum SyncScheduleInterval
{
    Manual = 0,
    Every1Minute = 1,
    Every5Minutes = 5,
    Every15Minutes = 15,
    Every30Minutes = 30,
    Every1Hour = 60,
    Custom = 99
}

public record SyncDashboardSnapshot(
    bool TallyConnected,
    TallyVersion TallyVersion,
    string? SelectedCompany,
    bool ApiConnected,
    bool DatabaseConnected,
    DateTime? LastSuccessfulSyncUtc,
    DateTime? NextScheduledSyncUtc,
    long TotalExportedRecords,
    long TotalImportedRecords,
    long PendingRecords,
    long FailedRecords,
    bool IsPaused
);

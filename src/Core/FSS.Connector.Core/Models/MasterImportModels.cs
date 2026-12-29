namespace FSS.Connector.Core.Models;

public enum DuplicatePolicy
{
    SkipExisting = 0,
    UpdateAuthorized = 1,
    ReportConflict = 2
}

public record MasterImportRecord(
    string ApiRecordId,
    MasterDataType MasterType,
    string Name,
    string? ParentName = null,
    string? Alias = null,
    string? BaseUnit = null,
    string? Gstin = null,
    string? StateName = null,
    decimal OpeningBalance = 0m,
    string? Category = null,
    string? Address = null
);

public record MasterImportRequest(
    string CompanyName,
    IReadOnlyList<MasterImportRecord> Records,
    DuplicatePolicy Policy = DuplicatePolicy.SkipExisting
);

public record MasterImportItemResult(
    string ApiRecordId,
    string Name,
    MasterDataType MasterType,
    string Status, // Imported, Skipped, Conflict, Failed
    string? TallyReference = null,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

public record MasterImportBatchResult(
    bool Success,
    int ImportedCount,
    int SkippedCount,
    int ConflictCount,
    int FailedCount,
    IReadOnlyList<MasterImportItemResult> Items,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

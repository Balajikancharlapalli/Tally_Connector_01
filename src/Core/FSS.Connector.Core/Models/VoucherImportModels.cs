namespace FSS.Connector.Core.Models;

public record VoucherImportRecord(
    string ApiVoucherId,
    string VoucherType,
    string VoucherNumber,
    DateTime VoucherDate,
    string? ReferenceNumber = null,
    string? PartyLedgerName = null,
    string? Narration = null,
    IReadOnlyList<TallyVoucherEntry>? LedgerEntries = null,
    IReadOnlyList<TallyInventoryEntry>? InventoryEntries = null
);

public record VoucherImportRequest(
    string CompanyName,
    IReadOnlyList<VoucherImportRecord> Vouchers,
    DuplicatePolicy Policy = DuplicatePolicy.SkipExisting
);

public record VoucherImportItemResult(
    string ApiVoucherId,
    string VoucherNumber,
    string VoucherType,
    string Status, // Imported, Skipped, Conflict, Failed
    string? TallyReference = null,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

public record VoucherImportBatchResult(
    bool Success,
    int ImportedCount,
    int SkippedCount,
    int ConflictCount,
    int FailedCount,
    IReadOnlyList<VoucherImportItemResult> Items,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

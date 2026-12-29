namespace FSS.Connector.Core.Models;

public record VoucherExtractionRequest(
    string CompanyName,
    DateTime FromDate,
    DateTime ToDate,
    string? VoucherTypeFilter = null,
    int MaxRecords = 500
);

public record VoucherExtractionResult(
    bool Success,
    string CompanyName,
    int TotalRecords,
    IReadOnlyList<TallyVoucher> Vouchers,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    DateTime ExtractedAtUtc = default
);

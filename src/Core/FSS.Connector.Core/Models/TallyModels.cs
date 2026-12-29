namespace FSS.Connector.Core.Models;

public record TallyInstanceInfo(
    string Host,
    int Port,
    TallyVersion Version,
    string? ProductName,
    string? BuildNumber,
    bool IsConnected
);

public record TallyCompany(
    string Guid,
    string Name,
    string? FormalName,
    DateTime? BooksFrom,
    DateTime? StartingFrom,
    string? Gstin,
    string? StateName,
    string? CountryName,
    string? CurrencySymbol,
    long LastAlterId
);

public record TallyGroup(
    string Guid,
    string Name,
    string? ParentName,
    bool IsRevenue,
    bool IsDeemedPositive,
    long AlterId
);

public record TallyLedger(
    string Guid,
    string Name,
    string? Alias,
    string ParentGroup,
    decimal OpeningBalance,
    decimal ClosingBalance,
    string? Gstin,
    string? GstRegistrationType,
    string? Pan,
    string? StateName,
    string? Email,
    string? Phone,
    long AlterId
);

public record TallyUnit(
    string Guid,
    string Symbol,
    string? FormalName,
    string? Uqc,
    int DecimalPlaces,
    long AlterId
);

public record TallyStockItem(
    string Guid,
    string Name,
    string? Alias,
    string? ParentGroup,
    string? Category,
    string? BaseUnit,
    string? HsnCode,
    decimal? GstRate,
    decimal OpeningBalance,
    decimal OpeningRate,
    decimal OpeningValue,
    long AlterId
);

public record TallyVoucherEntry(
    string LedgerName,
    bool IsDeemedPositive,
    decimal Amount,
    string? CostCentreName
);

public record TallyInventoryEntry(
    string StockItemName,
    string? GodownName,
    bool IsDeemedPositive,
    decimal ActualQty,
    decimal BilledQty,
    decimal Rate,
    decimal Amount,
    string? UnitSymbol
);

public record TallyVoucher(
    string Guid,
    long? MasterId,
    long AlterId,
    string VoucherNumber,
    string VoucherType,
    DateTime VoucherDate,
    string? ReferenceNumber,
    string? PartyLedgerName,
    string? Narration,
    decimal TotalAmount,
    bool IsCancelled,
    bool IsOptional,
    IReadOnlyList<TallyVoucherEntry> LedgerEntries,
    IReadOnlyList<TallyInventoryEntry> InventoryEntries
);

public record TallyMasterBundle(
    IReadOnlyList<TallyGroup> Groups,
    IReadOnlyList<TallyLedger> Ledgers,
    IReadOnlyList<TallyUnit> Units,
    IReadOnlyList<TallyStockItem> StockItems
);

public record TallyReportData(
    string ReportName,
    DateTime FromDate,
    DateTime ToDate,
    string RawXml,
    DateTime ExtractedAtUtc
);

public record ImportResult(
    bool Success,
    string? TallyReference,
    long? MasterId,
    long? AlterId,
    int CreatedCount,
    int AlteredCount,
    int ErrorsCount,
    string? ErrorCode,
    string? ErrorMessage,
    string RawResponseXml
);

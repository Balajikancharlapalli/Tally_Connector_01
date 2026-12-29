namespace FSS.Connector.Core.Models;

public enum MasterDataType
{
    Company = 0,
    Groups = 1,
    Ledgers = 2,
    StockGroups = 3,
    StockItems = 4,
    Units = 5,
    Godowns = 6,
    CostCentres = 7
}

public record MasterDataRequest(
    string CompanyName,
    MasterDataType MasterType,
    int MaxRecords = 5000
);

public record MasterDataResult(
    bool Success,
    MasterDataType MasterType,
    string CompanyName,
    int TotalRecords,
    IReadOnlyList<object> Records,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    DateTime ExtractedAtUtc = default
);

public record TallyStockGroup(
    string Guid,
    string Name,
    string? ParentName,
    long AlterId
);

public record TallyGodown(
    string Guid,
    string Name,
    string? ParentName,
    string? Address,
    long AlterId
);

public record TallyCostCentre(
    string Guid,
    string Name,
    string? Category,
    string? ParentName,
    long AlterId
);

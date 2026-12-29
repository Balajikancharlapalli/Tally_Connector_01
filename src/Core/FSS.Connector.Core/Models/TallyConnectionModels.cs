namespace FSS.Connector.Core.Models;

public enum TallyConnectionState
{
    Disconnected = 0,
    Connecting = 1,
    Connected = 2,
    Faulted = 3,
    ConnectedUnknownProduct = 4
}

public record TallyCompanyInfo(
    string Name,
    string? Identifier,
    TallyVersion ProductVersion,
    bool IsLoaded,
    DateTime? BooksFrom = null,
    string? Gstin = null
);

public record TallyConnectionStatus(
    TallyConnectionState State,
    string Host,
    int Port,
    TallyVersion DetectedProduct,
    string? ProductVersion,
    DateTime? LastSuccessfulConnectionUtc,
    string? LastErrorCode,
    string? ErrorMessage,
    int LoadedCompaniesCount,
    TallyVersion SelectedProduct = TallyVersion.Unknown
);

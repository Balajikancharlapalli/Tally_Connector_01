namespace FSS.Connector.Core.Models;

public enum TallyVersion
{
    Unknown = 0,
    TallyPrime = 1,
    TallyERP9 = 2
}

public enum SyncDirection
{
    TallyToCloud = 0,
    CloudToTally = 1,
    Bidirectional = 2
}

public enum SyncMode
{
    Full = 0,
    Incremental = 1,
    Manual = 2,
    Scheduled = 3
}

public enum SyncStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Failed = 3,
    Conflict = 4
}

public enum OperationType
{
    Create = 0,
    Update = 1,
    Delete = 2
}

public static class ErrorCodes
{
    public const string TallyNotRunning = "TALLY_NOT_RUNNING";
    public const string TallyConnectionFailed = "TALLY_CONNECTION_FAILED";
    public const string TallyTimeout = "TALLY_TIMEOUT";
    public const string TallyInvalidResponse = "TALLY_INVALID_RESPONSE";
    public const string TallyApplicationError = "TALLY_APPLICATION_ERROR";
    public const string TallyVersionDetectionFailed = "TALLY_VERSION_DETECTION_FAILED";
    public const string CompanyNotLoaded = "COMPANY_NOT_LOADED";
    public const string CompanyDiscoveryFailed = "COMPANY_DISCOVERY_FAILED";
    public const string CompanyMismatch = "COMPANY_MISMATCH";
    public const string TallyOperationUnsupported = "TALLY_OPERATION_UNSUPPORTED";
    public const string TallyRequestFailed = "TALLY_REQUEST_FAILED";
    public const string TallyCancelled = "TALLY_CANCELLED";
    public const string ApiUnavailable = "API_UNAVAILABLE";
    public const string ApiUnauthorized = "API_UNAUTHORIZED";
    public const string DatabaseUnavailable = "DATABASE_UNAVAILABLE";
    public const string InvalidXmlResponse = "INVALID_XML_RESPONSE";
    public const string InvalidLedgerReference = "INVALID_LEDGER_REFERENCE";
    public const string DuplicateTransaction = "DUPLICATE_TRANSACTION";
    public const string VoucherImportFailed = "VOUCHER_IMPORT_FAILED";
    public const string SyncConflict = "SYNC_CONFLICT";
    public const string LicenceExpired = "LICENCE_EXPIRED";
}

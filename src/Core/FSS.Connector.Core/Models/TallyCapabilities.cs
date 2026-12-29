namespace FSS.Connector.Core.Models;

public enum CapabilitySupportStatus
{
    Unsupported = 0,
    Planned = 1,
    ImplementedNotLiveTested = 2,
    ImplementedAndVerified = 3
}

public record TallyAdapterCapabilities(
    TallyVersion ProductType,
    string? DetectedVersion,
    CapabilitySupportStatus XmlCommunication,
    CapabilitySupportStatus TdlSupport,
    CapabilitySupportStatus CompanyDiscovery,
    CapabilitySupportStatus MasterExport,
    CapabilitySupportStatus VoucherExport,
    CapabilitySupportStatus MasterImport,
    CapabilitySupportStatus VoucherImport
);

public class TallyAdapterException : Exception
{
    public string ErrorCode { get; }
    public string Product { get; }
    public string Operation { get; }
    public DateTime TimestampUtc { get; }

    public TallyAdapterException(
        string errorCode,
        string message,
        string product,
        string operation,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        Product = product;
        Operation = operation;
        TimestampUtc = DateTime.UtcNow;
    }
}

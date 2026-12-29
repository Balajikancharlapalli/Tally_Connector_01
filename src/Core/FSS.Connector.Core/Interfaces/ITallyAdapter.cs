using FSS.Connector.Core.Models;

namespace FSS.Connector.Core.Interfaces;

public interface ITallyAdapter
{
    TallyVersion SupportedVersion { get; }
    Task<bool> ConnectAsync(string host, int port, CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);
    Task<TallyInstanceInfo> DetectVersionAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TallyCompany>> GetCompaniesAsync(CancellationToken cancellationToken = default);
    Task<bool> SelectCompanyAsync(string companyName, CancellationToken cancellationToken = default);
    Task<TallyMasterBundle> ExportMastersAsync(string companyName, long? fromAlterId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TallyVoucher>> ExportVouchersAsync(string companyName, DateTime fromDate, DateTime toDate, long? fromAlterId = null, CancellationToken cancellationToken = default);
    Task<TallyReportData> ExportReportsAsync(string companyName, string reportName, DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);
    Task<ImportResult> ImportLedgerAsync(string companyName, TallyLedger ledger, CancellationToken cancellationToken = default);
    Task<ImportResult> ImportStockItemAsync(string companyName, TallyStockItem stockItem, CancellationToken cancellationToken = default);
    Task<ImportResult> ImportVoucherAsync(string companyName, TallyVoucher voucher, CancellationToken cancellationToken = default);
    Task<ImportResult> GetImportResultAsync(string rawResponseXml, CancellationToken cancellationToken = default);
}

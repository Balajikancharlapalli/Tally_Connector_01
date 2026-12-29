using FSS.Connector.Core.Models;
using FSS.Tally.TDL;
using FSS.Tally.XML;

namespace FSS.Tally.Discovery;

public class VoucherExtractionService
{
    private readonly TallyConnectionManager _connectionManager;
    private readonly TallyXmlClient _xmlClient;

    public VoucherExtractionService(TallyConnectionManager connectionManager, TallyXmlClient? xmlClient = null)
    {
        _connectionManager = connectionManager;
        _xmlClient = xmlClient ?? new TallyXmlClient();
    }

    public async Task<VoucherExtractionResult> ExtractAsync(VoucherExtractionRequest request, CancellationToken cancellationToken = default)
    {
        var status = _connectionManager.GetConnectionStatus();
        if (status.State != TallyConnectionState.Connected && status.State != TallyConnectionState.ConnectedUnknownProduct)
        {
            return new VoucherExtractionResult(false, request.CompanyName, 0, [],
                ErrorCodes.TallyNotRunning, "Tally is not connected.", DateTime.UtcNow);
        }

        if (_connectionManager.ActiveAdapter == null)
        {
            return new VoucherExtractionResult(false, request.CompanyName, 0, [],
                ErrorCodes.TallyOperationUnsupported,
                "Product compatibility is unverified. Confirm TallyPrime or Tally.ERP 9 before extracting vouchers.",
                DateTime.UtcNow);
        }

        if (string.IsNullOrWhiteSpace(request.CompanyName))
        {
            return new VoucherExtractionResult(false, request.CompanyName, 0, [],
                ErrorCodes.CompanyNotLoaded, "Company name is required for voucher extraction.", DateTime.UtcNow);
        }

        try
        {
            var reqXml = TdlDefinitions.BuildVoucherCollectionRequest(
                request.CompanyName, request.FromDate, request.ToDate, request.VoucherTypeFilter);

            var respXml = await _xmlClient.SendXmlAsync(status.Host, status.Port, reqXml,
                _connectionManager.ActiveAdapter.SupportedVersion.ToString(), "ExtractVouchers", cancellationToken);

            var vouchers = TallyVoucherXmlParser.ParseVouchers(respXml, request.MaxRecords);
            return new VoucherExtractionResult(true, request.CompanyName, vouchers.Count, vouchers, null, null, DateTime.UtcNow);
        }
        catch (TallyAdapterException ex)
        {
            return new VoucherExtractionResult(false, request.CompanyName, 0, [], ex.ErrorCode, ex.Message, DateTime.UtcNow);
        }
    }
}

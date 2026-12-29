using System.Security;
using FSS.Connector.Core.Models;
using FSS.Tally.XML;

namespace FSS.Tally.Discovery;

public class VoucherImportService
{
    private readonly TallyConnectionManager _connectionManager;
    private readonly VoucherExtractionService _extractor;
    private readonly TallyXmlClient _xmlClient;

    public VoucherImportService(
        TallyConnectionManager connectionManager,
        VoucherExtractionService? extractor = null,
        TallyXmlClient? xmlClient = null)
    {
        _connectionManager = connectionManager;
        _xmlClient = xmlClient ?? new TallyXmlClient();
        _extractor = extractor ?? new VoucherExtractionService(connectionManager, _xmlClient);
    }

    public async Task<VoucherImportBatchResult> ImportAsync(VoucherImportRequest request, CancellationToken cancellationToken = default)
    {
        var status = _connectionManager.GetConnectionStatus();
        if (status.State != TallyConnectionState.Connected && status.State != TallyConnectionState.ConnectedUnknownProduct)
            return new VoucherImportBatchResult(false, 0, 0, 0, request.Vouchers.Count, [], ErrorCodes.TallyNotRunning, "Tally is not connected.");

        if (_connectionManager.ActiveAdapter == null)
            return new VoucherImportBatchResult(false, 0, 0, 0, request.Vouchers.Count, [], ErrorCodes.TallyOperationUnsupported,
                "Product compatibility is unverified. Confirm TallyPrime or Tally.ERP 9 before importing vouchers.");

        if (string.IsNullOrWhiteSpace(request.CompanyName))
            return new VoucherImportBatchResult(false, 0, 0, 0, request.Vouchers.Count, [], ErrorCodes.CompanyNotLoaded, "Company name is required.");

        var results = new List<VoucherImportItemResult>();
        var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (request.Vouchers.Count > 0)
        {
            var minDate = request.Vouchers.Min(v => v.VoucherDate).AddDays(-1);
            var maxDate = request.Vouchers.Max(v => v.VoucherDate).AddDays(1);
            var existing = await _extractor.ExtractAsync(new VoucherExtractionRequest(request.CompanyName, minDate, maxDate, "All", 5000), cancellationToken);
            if (existing.Success)
            {
                foreach (var v in existing.Vouchers)
                {
                    existingKeys.Add($"{v.VoucherType}|{v.VoucherNumber}|{v.VoucherDate:yyyyMMdd}");
                    if (!string.IsNullOrWhiteSpace(v.ReferenceNumber))
                        existingKeys.Add($"{v.VoucherType}|REF:{v.ReferenceNumber}|{v.VoucherDate:yyyyMMdd}");
                }
            }
        }

        foreach (var v in request.Vouchers)
        {
            if (string.IsNullOrWhiteSpace(v.VoucherType) || string.IsNullOrWhiteSpace(v.VoucherNumber) || v.VoucherDate <= new DateTime(1900, 1, 1))
            {
                results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Failed", null,
                    ErrorCodes.VoucherImportFailed, "Missing required voucher type, number, or valid date."));
                continue;
            }

            var entries = v.LedgerEntries ?? [];
            if (entries.Count < 2)
            {
                results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Failed", null,
                    ErrorCodes.VoucherImportFailed, "Voucher must contain at least 2 ledger entries."));
                continue;
            }

            if (Math.Abs(entries.Sum(e => e.Amount)) > 0.01m)
            {
                results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Failed", null,
                    ErrorCodes.VoucherImportFailed, "Voucher debit and credit totals do not balance."));
                continue;
            }

            var key = $"{v.VoucherType}|{v.VoucherNumber}|{v.VoucherDate:yyyyMMdd}";
            var refVal = v.ReferenceNumber ?? v.ApiVoucherId;
            var refKey = $"{v.VoucherType}|REF:{refVal}|{v.VoucherDate:yyyyMMdd}";
            var exists = existingKeys.Contains(key) || (!string.IsNullOrWhiteSpace(refVal) && existingKeys.Contains(refKey));
            if (exists)
            {
                if (request.Policy == DuplicatePolicy.SkipExisting)
                {
                    results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Skipped"));
                    continue;
                }
                if (request.Policy == DuplicatePolicy.ReportConflict)
                {
                    results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Conflict", null,
                        ErrorCodes.SyncConflict, $"Voucher '{v.VoucherType} #{v.VoucherNumber}' already exists in Tally."));
                    continue;
                }
            }

            var xml = BuildVoucherXml(request.CompanyName, v, exists && request.Policy == DuplicatePolicy.UpdateAuthorized ? "Alter" : "Create");
            try
            {
                var resp = await _xmlClient.SendXmlAsync(status.Host, status.Port, xml,
                    _connectionManager.ActiveAdapter.SupportedVersion.ToString(), $"ImportVoucher_{v.VoucherType}", cancellationToken);
                var importRes = TallyXmlParser.ParseImportResult(resp);
                if (importRes.Success)
                {
                    existingKeys.Add(key);
                    results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Imported", importRes.TallyReference));
                }
                else
                {
                    results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Failed", null,
                        importRes.ErrorCode ?? ErrorCodes.VoucherImportFailed, importRes.ErrorMessage));
                }
            }
            catch (TallyAdapterException ex)
            {
                results.Add(new VoucherImportItemResult(v.ApiVoucherId, v.VoucherNumber, v.VoucherType, "Failed", null, ex.ErrorCode, ex.Message));
            }
        }

        var imported = results.Count(r => r.Status == "Imported");
        var skipped = results.Count(r => r.Status == "Skipped");
        var conflicts = results.Count(r => r.Status == "Conflict");
        var failed = results.Count(r => r.Status == "Failed");

        return new VoucherImportBatchResult(failed == 0, imported, skipped, conflicts, failed, results);
    }

    public static string BuildVoucherXml(string companyName, VoucherImportRecord v, string action = "Create")
    {
        var entriesXml = string.Join("\n", (v.LedgerEntries ?? []).Select(e =>
        {
            var signedAmount = e.IsDeemedPositive ? -Math.Abs(e.Amount) : Math.Abs(e.Amount);
            return $"""
            <ALLLEDGERENTRIES.LIST>
              <LEDGERNAME>{SecurityElement.Escape(e.LedgerName)}</LEDGERNAME>
              <ISDEEMEDPOSITIVE>{(e.IsDeemedPositive ? "Yes" : "No")}</ISDEEMEDPOSITIVE>
              <AMOUNT>{signedAmount}</AMOUNT>
            </ALLLEDGERENTRIES.LIST>
            """;
        }));

        return $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
              <BODY>
                <IMPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>Vouchers</REPORTNAME>
                    <STATICVARIABLES><SVCURRENTCOMPANY>{SecurityElement.Escape(companyName)}</SVCURRENTCOMPANY></STATICVARIABLES>
                  </REQUESTDESC>
                  <REQUESTDATA>
                    <TALLYMESSAGE xmlns:UDF="TallyUDF">
                      <VOUCHER VCHTYPE="{SecurityElement.Escape(v.VoucherType)}" ACTION="{action}">
                        <DATE>{v.VoucherDate:yyyyMMdd}</DATE>
                        <VOUCHERTYPENAME>{SecurityElement.Escape(v.VoucherType)}</VOUCHERTYPENAME>
                        <VOUCHERNUMBER>{SecurityElement.Escape(v.VoucherNumber)}</VOUCHERNUMBER>
                        <REFERENCE>{SecurityElement.Escape(v.ReferenceNumber ?? v.ApiVoucherId)}</REFERENCE>
                        <NARRATION>{SecurityElement.Escape(v.Narration ?? string.Empty)}</NARRATION>
                        {entriesXml}
                      </VOUCHER>
                    </TALLYMESSAGE>
                  </REQUESTDATA>
                </IMPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
    }
}

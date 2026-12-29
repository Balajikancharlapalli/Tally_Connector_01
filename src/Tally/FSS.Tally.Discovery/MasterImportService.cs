using System.Security;
using FSS.Connector.Core.Models;
using FSS.Tally.XML;

namespace FSS.Tally.Discovery;

public class MasterImportService
{
    private readonly TallyConnectionManager _connectionManager;
    private readonly MasterDataExtractionService _extractor;
    private readonly TallyXmlClient _xmlClient;

    public MasterImportService(
        TallyConnectionManager connectionManager,
        MasterDataExtractionService? extractor = null,
        TallyXmlClient? xmlClient = null)
    {
        _connectionManager = connectionManager;
        _xmlClient = xmlClient ?? new TallyXmlClient();
        _extractor = extractor ?? new MasterDataExtractionService(connectionManager, _xmlClient);
    }

    public async Task<MasterImportBatchResult> ImportAsync(MasterImportRequest request, CancellationToken cancellationToken = default)
    {
        var status = _connectionManager.GetConnectionStatus();
        if (status.State != TallyConnectionState.Connected && status.State != TallyConnectionState.ConnectedUnknownProduct)
            return new MasterImportBatchResult(false, 0, 0, 0, request.Records.Count, [], ErrorCodes.TallyNotRunning, "Tally is not connected.");

        if (_connectionManager.ActiveAdapter == null)
            return new MasterImportBatchResult(false, 0, 0, 0, request.Records.Count, [], ErrorCodes.TallyOperationUnsupported,
                "Product compatibility is unverified. Confirm TallyPrime or Tally.ERP 9 before importing masters.");

        if (string.IsNullOrWhiteSpace(request.CompanyName))
            return new MasterImportBatchResult(false, 0, 0, 0, request.Records.Count, [], ErrorCodes.CompanyNotLoaded, "Company name is required.");

        var results = new List<MasterImportItemResult>();
        var existingCache = new Dictionary<MasterDataType, HashSet<string>>();

        foreach (var rec in request.Records)
        {
            if (rec.MasterType == MasterDataType.Company)
            {
                results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Failed", null,
                    ErrorCodes.TallyOperationUnsupported, "Company creation/overwrite is blocked for safety."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(rec.Name) || (rec.MasterType == MasterDataType.Ledgers && string.IsNullOrWhiteSpace(rec.ParentName)))
            {
                results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Failed", null,
                    ErrorCodes.InvalidLedgerReference, "Missing required master name or parent group."));
                continue;
            }

            if (!existingCache.TryGetValue(rec.MasterType, out var existingNames))
            {
                var extracted = await _extractor.ExtractAsync(new MasterDataRequest(request.CompanyName, rec.MasterType), cancellationToken);
                existingNames = extracted.Records.Select(GetRecordName).Where(n => !string.IsNullOrWhiteSpace(n)).ToHashSet(StringComparer.OrdinalIgnoreCase)!;
                existingCache[rec.MasterType] = existingNames;
            }

            var exists = existingNames.Contains(rec.Name);
            if (exists)
            {
                if (request.Policy == DuplicatePolicy.SkipExisting)
                {
                    results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Skipped"));
                    continue;
                }
                if (request.Policy == DuplicatePolicy.ReportConflict)
                {
                    results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Conflict", null,
                        ErrorCodes.SyncConflict, $"Master '{rec.Name}' already exists in Tally."));
                    continue;
                }
            }

            var action = exists && request.Policy == DuplicatePolicy.UpdateAuthorized ? "Alter" : "Create";
            var xml = BuildImportXml(request.CompanyName, rec, action);
            try
            {
                var resp = await _xmlClient.SendXmlAsync(status.Host, status.Port, xml,
                    _connectionManager.ActiveAdapter.SupportedVersion.ToString(), $"Import_{rec.MasterType}", cancellationToken);
                var importRes = TallyXmlParser.ParseImportResult(resp);
                if (importRes.Success)
                {
                    existingNames.Add(rec.Name);
                    results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Imported", importRes.TallyReference));
                }
                else
                {
                    results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Failed", null,
                        importRes.ErrorCode ?? ErrorCodes.TallyApplicationError, importRes.ErrorMessage));
                }
            }
            catch (TallyAdapterException ex)
            {
                results.Add(new MasterImportItemResult(rec.ApiRecordId, rec.Name, rec.MasterType, "Failed", null, ex.ErrorCode, ex.Message));
            }
        }

        var imported = results.Count(r => r.Status == "Imported");
        var skipped = results.Count(r => r.Status == "Skipped");
        var conflicts = results.Count(r => r.Status == "Conflict");
        var failed = results.Count(r => r.Status == "Failed");

        return new MasterImportBatchResult(failed == 0, imported, skipped, conflicts, failed, results);
    }

    private static string GetRecordName(object obj) => obj switch
    {
        TallyGroup g => g.Name,
        TallyLedger l => l.Name,
        TallyStockGroup sg => sg.Name,
        TallyStockItem si => si.Name,
        TallyUnit u => u.Symbol,
        TallyGodown gd => gd.Name,
        TallyCostCentre cc => cc.Name,
        _ => string.Empty
    };

    public static string BuildImportXml(string companyName, MasterImportRecord rec, string action = "Create")
    {
        var comp = SecurityElement.Escape(companyName);
        var name = SecurityElement.Escape(rec.Name);
        var parent = SecurityElement.Escape(rec.ParentName ?? "Primary");

        var inner = rec.MasterType switch
        {
            MasterDataType.Groups => $"""<GROUP NAME="{name}" ACTION="{action}"><NAME>{name}</NAME><PARENT>{parent}</PARENT></GROUP>""",
            MasterDataType.Ledgers => $"""<LEDGER NAME="{name}" ACTION="{action}"><NAME>{name}</NAME><PARENT>{parent}</PARENT><OPENINGBALANCE>{rec.OpeningBalance}</OPENINGBALANCE></LEDGER>""",
            MasterDataType.StockGroups => $"""<STOCKGROUP NAME="{name}" ACTION="{action}"><NAME>{name}</NAME><PARENT>{parent}</PARENT></STOCKGROUP>""",
            MasterDataType.StockItems => $"""<STOCKITEM NAME="{name}" ACTION="{action}"><NAME>{name}</NAME><PARENT>{parent}</PARENT><BASEUNITS>{SecurityElement.Escape(rec.BaseUnit ?? "Nos")}</BASEUNITS></STOCKITEM>""",
            MasterDataType.Units => $"""<UNIT NAME="{name}" ACTION="{action}"><NAME>{name}</NAME></UNIT>""",
            MasterDataType.Godowns => $"""<GODOWN NAME="{name}" ACTION="{action}"><NAME>{name}</NAME><PARENT>{parent}</PARENT></GODOWN>""",
            MasterDataType.CostCentres => $"""<COSTCENTRE NAME="{name}" ACTION="{action}"><NAME>{name}</NAME><CATEGORY>{SecurityElement.Escape(rec.Category ?? "Primary Cost Category")}</CATEGORY></COSTCENTRE>""",
            _ => string.Empty
        };

        return $"""
            <ENVELOPE>
              <HEADER><TALLYREQUEST>Import Data</TALLYREQUEST></HEADER>
              <BODY>
                <IMPORTDATA>
                  <REQUESTDESC>
                    <REPORTNAME>All Masters</REPORTNAME>
                    <STATICVARIABLES><SVCURRENTCOMPANY>{comp}</SVCURRENTCOMPANY></STATICVARIABLES>
                  </REQUESTDESC>
                  <REQUESTDATA>
                    <TALLYMESSAGE xmlns:UDF="TallyUDF">
                      {inner}
                    </TALLYMESSAGE>
                  </REQUESTDATA>
                </IMPORTDATA>
              </BODY>
            </ENVELOPE>
            """;
    }
}

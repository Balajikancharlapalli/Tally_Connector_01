using FSS.Connector.Core.Models;
using FSS.Tally.TDL;
using FSS.Tally.XML;

namespace FSS.Tally.Discovery;

public class MasterDataExtractionService
{
    private readonly TallyConnectionManager _connectionManager;
    private readonly TallyXmlClient _xmlClient;

    public MasterDataExtractionService(TallyConnectionManager connectionManager, TallyXmlClient? xmlClient = null)
    {
        _connectionManager = connectionManager;
        _xmlClient = xmlClient ?? new TallyXmlClient();
    }

    public async Task<MasterDataResult> ExtractAsync(MasterDataRequest request, CancellationToken cancellationToken = default)
    {
        var status = _connectionManager.GetConnectionStatus();
        if (status.State != TallyConnectionState.Connected && status.State != TallyConnectionState.ConnectedUnknownProduct)
        {
            return new MasterDataResult(false, request.MasterType, request.CompanyName, 0, [],
                ErrorCodes.TallyNotRunning, "Tally is not connected.", DateTime.UtcNow);
        }

        if (_connectionManager.ActiveAdapter == null)
        {
            return new MasterDataResult(false, request.MasterType, request.CompanyName, 0, [],
                ErrorCodes.TallyOperationUnsupported,
                "Product compatibility is unverified. Confirm TallyPrime or Tally.ERP 9 before extracting master data.",
                DateTime.UtcNow);
        }

        if (string.IsNullOrWhiteSpace(request.CompanyName))
        {
            return new MasterDataResult(false, request.MasterType, request.CompanyName, 0, [],
                ErrorCodes.CompanyNotLoaded, "Company name is required for master data extraction.", DateTime.UtcNow);
        }

        try
        {
            var (tallyType, fetchFields) = request.MasterType switch
            {
                MasterDataType.Company => ("Company", "NAME, GUID, FORMALNAME, BOOKSFROM, STARTINGFROM, GSTIN, STATENAME, COUNTRYNAME, CURRENCYSYMBOL, ALTERID"),
                MasterDataType.Groups => ("Group", "NAME, GUID, PARENT, ISREVENUE, ISDEEMEDPOSITIVE, ALTERID"),
                MasterDataType.Ledgers => ("Ledger", "NAME, GUID, ALIAS, PARENT, OPENINGBALANCE, CLOSINGBALANCE, PARTYGSTIN, GSTREGISTRATIONTYPE, INCOMETAXNUMBER, LEDSTATENAME, EMAIL, LEDGERPHONE, ALTERID"),
                MasterDataType.StockGroups => ("StockGroup", "NAME, GUID, PARENT, ALTERID"),
                MasterDataType.StockItems => ("StockItem", "NAME, GUID, ALIAS, PARENT, CATEGORY, BASEUNITS, HSNCODE, OPENINGBALANCE, OPENINGRATE, OPENINGVALUE, ALTERID"),
                MasterDataType.Units => ("Unit", "NAME, GUID, ORIGINALNAME, UQCNAME, DECIMALPLACES, ALTERID"),
                MasterDataType.Godowns => ("Godown", "NAME, GUID, PARENT, ADDRESS, ALTERID"),
                MasterDataType.CostCentres => ("CostCentre", "NAME, GUID, CATEGORY, PARENT, ALTERID"),
                _ => throw new TallyAdapterException(ErrorCodes.TallyOperationUnsupported, $"Unsupported master type: {request.MasterType}", "Tally", "ExtractMaster")
            };

            var reqXml = request.MasterType == MasterDataType.Company
                ? TdlDefinitions.BuildCompanyListRequest()
                : TdlDefinitions.BuildMasterCollectionRequest(request.CompanyName, tallyType, fetchFields);

            var respXml = await _xmlClient.SendXmlAsync(status.Host, status.Port, reqXml,
                _connectionManager.ActiveAdapter.SupportedVersion.ToString(), $"Extract_{request.MasterType}", cancellationToken);

            IReadOnlyList<object> records = request.MasterType switch
            {
                MasterDataType.Company => TallyXmlParser.ParseCompanies(respXml).Cast<object>().ToList(),
                MasterDataType.Groups => TallyMasterXmlParser.ParseGroups(respXml, request.MaxRecords).Cast<object>().ToList(),
                MasterDataType.Ledgers => TallyMasterXmlParser.ParseLedgers(respXml, request.MaxRecords).Cast<object>().ToList(),
                MasterDataType.StockGroups => TallyMasterXmlParser.ParseStockGroups(respXml, request.MaxRecords).Cast<object>().ToList(),
                MasterDataType.StockItems => TallyMasterXmlParser.ParseStockItems(respXml, request.MaxRecords).Cast<object>().ToList(),
                MasterDataType.Units => TallyMasterXmlParser.ParseUnits(respXml, request.MaxRecords).Cast<object>().ToList(),
                MasterDataType.Godowns => TallyMasterXmlParser.ParseGodowns(respXml, request.MaxRecords).Cast<object>().ToList(),
                MasterDataType.CostCentres => TallyMasterXmlParser.ParseCostCentres(respXml, request.MaxRecords).Cast<object>().ToList(),
                _ => []
            };

            return new MasterDataResult(true, request.MasterType, request.CompanyName, records.Count, records, null, null, DateTime.UtcNow);
        }
        catch (TallyAdapterException ex)
        {
            return new MasterDataResult(false, request.MasterType, request.CompanyName, 0, [], ex.ErrorCode, ex.Message, DateTime.UtcNow);
        }
    }
}

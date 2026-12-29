using System.Globalization;
using System.Xml.Linq;
using FSS.Connector.Core.Models;

namespace FSS.Tally.XML;

public static class TallyVoucherXmlParser
{
    public static IReadOnlyList<TallyVoucher> ParseVouchers(string xml, int maxRecords = 500)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        TallyMasterXmlParser.EnsureNoLineError(doc, "Tally", "ExtractVouchers");

        var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var vouchers = new List<TallyVoucher>();

        foreach (var v in doc.Descendants("VOUCHER"))
        {
            if (vouchers.Count >= maxRecords) break;

            var guid = v.Element("GUID")?.Value ?? v.Attribute("REMOTEID")?.Value ?? string.Empty;
            var vchNum = v.Element("VOUCHERNUMBER")?.Value ?? string.Empty;
            var vchType = v.Element("VOUCHERTYPENAME")?.Value ?? v.Attribute("VCHTYPE")?.Value ?? string.Empty;
            var rawDate = v.Element("DATE")?.Value;
            var masterId = long.TryParse(v.Element("MASTERID")?.Value, out var mid) ? mid : (long?)null;

            // Skip empty/template <VOUCHER> nodes that carry no voucher identity or data
            if (string.IsNullOrWhiteSpace(guid) && masterId == null && string.IsNullOrWhiteSpace(vchType) && string.IsNullOrWhiteSpace(rawDate))
                continue;

            if (!string.IsNullOrWhiteSpace(guid) && !seenGuids.Add(guid))
                continue; // Duplicate prevention

            var vchDate = TallyXmlParser.ParseTallyDate(rawDate)
                ?? throw new TallyAdapterException(ErrorCodes.InvalidXmlResponse, $"Voucher '{vchNum}' has missing or invalid DATE '{rawDate}'.", "Tally", "ExtractVouchers");
            var alterId = long.TryParse(v.Element("ALTERID")?.Value, out var aid) ? aid : 0;
            var isCancelled = string.Equals(v.Element("ISCANCELLED")?.Value, "Yes", StringComparison.OrdinalIgnoreCase);
            var isOptional = string.Equals(v.Element("ISOPTIONAL")?.Value, "Yes", StringComparison.OrdinalIgnoreCase);

            var ledgerEntries = v.Descendants("ALLLEDGERENTRIES.LIST")
                .Concat(v.Descendants("LEDGERENTRIES.LIST"))
                .Select(le => new TallyVoucherEntry(
                    LedgerName: le.Element("LEDGERNAME")?.Value ?? string.Empty,
                    IsDeemedPositive: string.Equals(le.Element("ISDEEMEDPOSITIVE")?.Value, "Yes", StringComparison.OrdinalIgnoreCase),
                    Amount: ParseDecimal(le.Element("AMOUNT")?.Value),
                    CostCentreName: le.Element("COSTCENTRENAME")?.Value
                ))
                .Where(le => !string.IsNullOrWhiteSpace(le.LedgerName))
                .ToList();

            var inventoryEntries = v.Descendants("ALLINVENTORYENTRIES.LIST")
                .Concat(v.Descendants("INVENTORYENTRIES.LIST"))
                .Select(ie => new TallyInventoryEntry(
                    StockItemName: ie.Element("STOCKITEMNAME")?.Value ?? string.Empty,
                    GodownName: ie.Element("GODOWNNAME")?.Value,
                    IsDeemedPositive: string.Equals(ie.Element("ISDEEMEDPOSITIVE")?.Value, "Yes", StringComparison.OrdinalIgnoreCase),
                    ActualQty: ParseDecimal(ie.Element("ACTUALQTY")?.Value),
                    BilledQty: ParseDecimal(ie.Element("BILLEDQTY")?.Value),
                    Rate: ParseDecimal(ie.Element("RATE")?.Value),
                    Amount: ParseDecimal(ie.Element("AMOUNT")?.Value),
                    UnitSymbol: null
                ))
                .Where(ie => !string.IsNullOrWhiteSpace(ie.StockItemName))
                .ToList();

            var totalAmount = ledgerEntries.Where(e => e.IsDeemedPositive).Sum(e => Math.Abs(e.Amount));

            vouchers.Add(new TallyVoucher(
                Guid: guid,
                MasterId: masterId,
                AlterId: alterId,
                VoucherNumber: vchNum,
                VoucherType: vchType,
                VoucherDate: vchDate,
                ReferenceNumber: v.Element("REFERENCE")?.Value,
                PartyLedgerName: v.Element("PARTYLEDGERNAME")?.Value,
                Narration: v.Element("NARRATION")?.Value,
                TotalAmount: totalAmount,
                IsCancelled: isCancelled,
                IsOptional: isOptional,
                LedgerEntries: ledgerEntries,
                InventoryEntries: inventoryEntries
            ));
        }

        return vouchers;
    }

    private static decimal ParseDecimal(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return 0m;
        var cleaned = new string(val.Where(c => char.IsDigit(c) || c == '.' || c == '-').ToArray());
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0m;
    }
}

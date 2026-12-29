using System.Globalization;
using System.Xml.Linq;
using FSS.Connector.Core.Models;

namespace FSS.Tally.XML;

public static class TallyMasterXmlParser
{
    public static void EnsureNoLineError(XDocument doc, string product = "Tally", string operation = "ExtractMaster")
    {
        var lineError = doc.Descendants("LINEERROR").FirstOrDefault()?.Value;
        if (!string.IsNullOrWhiteSpace(lineError))
            throw new TallyAdapterException(ErrorCodes.TallyApplicationError, lineError, product, operation);
    }

    public static IReadOnlyList<TallyGroup> ParseGroups(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("GROUP").Take(maxRecords).Select(g => new TallyGroup(
            Guid: g.Element("GUID")?.Value ?? g.Attribute("NAME")?.Value ?? string.Empty,
            Name: g.Element("NAME")?.Value ?? g.Attribute("NAME")?.Value ?? string.Empty,
            ParentName: g.Element("PARENT")?.Value,
            IsRevenue: string.Equals(g.Element("ISREVENUE")?.Value, "Yes", StringComparison.OrdinalIgnoreCase),
            IsDeemedPositive: string.Equals(g.Element("ISDEEMEDPOSITIVE")?.Value, "Yes", StringComparison.OrdinalIgnoreCase),
            AlterId: long.TryParse(g.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
    }

    public static IReadOnlyList<TallyLedger> ParseLedgers(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("LEDGER").Take(maxRecords).Select(l => new TallyLedger(
            Guid: l.Element("GUID")?.Value ?? l.Attribute("NAME")?.Value ?? string.Empty,
            Name: l.Element("NAME")?.Value ?? l.Attribute("NAME")?.Value ?? string.Empty,
            Alias: l.Element("ALIAS")?.Value,
            ParentGroup: l.Element("PARENT")?.Value ?? string.Empty,
            OpeningBalance: ParseDecimal(l.Element("OPENINGBALANCE")?.Value),
            ClosingBalance: ParseDecimal(l.Element("CLOSINGBALANCE")?.Value),
            Gstin: l.Element("PARTYGSTIN")?.Value ?? l.Element("GSTIN")?.Value,
            GstRegistrationType: l.Element("GSTREGISTRATIONTYPE")?.Value,
            Pan: l.Element("INCOMETAXNUMBER")?.Value,
            StateName: l.Element("LEDSTATENAME")?.Value ?? l.Element("STATENAME")?.Value,
            Email: l.Element("EMAIL")?.Value,
            Phone: l.Element("LEDGERPHONE")?.Value,
            AlterId: long.TryParse(l.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
    }

    public static IReadOnlyList<TallyStockGroup> ParseStockGroups(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("STOCKGROUP").Take(maxRecords).Select(s => new TallyStockGroup(
            Guid: s.Element("GUID")?.Value ?? s.Attribute("NAME")?.Value ?? string.Empty,
            Name: s.Element("NAME")?.Value ?? s.Attribute("NAME")?.Value ?? string.Empty,
            ParentName: s.Element("PARENT")?.Value,
            AlterId: long.TryParse(s.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
    }

    public static IReadOnlyList<TallyStockItem> ParseStockItems(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("STOCKITEM").Take(maxRecords).Select(i => new TallyStockItem(
            Guid: i.Element("GUID")?.Value ?? i.Attribute("NAME")?.Value ?? string.Empty,
            Name: i.Element("NAME")?.Value ?? i.Attribute("NAME")?.Value ?? string.Empty,
            Alias: i.Element("ALIAS")?.Value,
            ParentGroup: i.Element("PARENT")?.Value,
            Category: i.Element("CATEGORY")?.Value,
            BaseUnit: i.Element("BASEUNITS")?.Value,
            HsnCode: i.Element("HSNCODE")?.Value,
            GstRate: null,
            OpeningBalance: ParseDecimal(i.Element("OPENINGBALANCE")?.Value),
            OpeningRate: ParseDecimal(i.Element("OPENINGRATE")?.Value),
            OpeningValue: ParseDecimal(i.Element("OPENINGVALUE")?.Value),
            AlterId: long.TryParse(i.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
    }

    public static IReadOnlyList<TallyUnit> ParseUnits(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("UNIT").Take(maxRecords).Select(u => new TallyUnit(
            Guid: u.Element("GUID")?.Value ?? u.Attribute("NAME")?.Value ?? string.Empty,
            Symbol: u.Element("NAME")?.Value ?? u.Attribute("NAME")?.Value ?? string.Empty,
            FormalName: u.Element("ORIGINALNAME")?.Value,
            Uqc: u.Element("UQCNAME")?.Value,
            DecimalPlaces: int.TryParse(u.Element("DECIMALPLACES")?.Value, out var dp) ? dp : 2,
            AlterId: long.TryParse(u.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Symbol)).ToList();
    }

    public static IReadOnlyList<TallyGodown> ParseGodowns(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("GODOWN").Take(maxRecords).Select(g => new TallyGodown(
            Guid: g.Element("GUID")?.Value ?? g.Attribute("NAME")?.Value ?? string.Empty,
            Name: g.Element("NAME")?.Value ?? g.Attribute("NAME")?.Value ?? string.Empty,
            ParentName: g.Element("PARENT")?.Value,
            Address: g.Element("ADDRESS")?.Value,
            AlterId: long.TryParse(g.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
    }

    public static IReadOnlyList<TallyCostCentre> ParseCostCentres(string xml, int maxRecords = 5000)
    {
        var doc = TallyXmlClient.ParseSafe(xml);
        EnsureNoLineError(doc);
        return doc.Descendants("COSTCENTRE").Take(maxRecords).Select(c => new TallyCostCentre(
            Guid: c.Element("GUID")?.Value ?? c.Attribute("NAME")?.Value ?? string.Empty,
            Name: c.Element("NAME")?.Value ?? c.Attribute("NAME")?.Value ?? string.Empty,
            Category: c.Element("CATEGORY")?.Value,
            ParentName: c.Element("PARENT")?.Value,
            AlterId: long.TryParse(c.Element("ALTERID")?.Value, out var aid) ? aid : 0
        )).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
    }

    private static decimal ParseDecimal(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return 0m;
        var cleaned = new string(val.Where(c => char.IsDigit(c) || c == '.' || c == '-').ToArray());
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0m;
    }
}

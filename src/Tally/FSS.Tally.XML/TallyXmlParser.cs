using System.Globalization;
using System.Xml.Linq;
using FSS.Connector.Core.Models;

namespace FSS.Tally.XML;

public static class TallyXmlParser
{
    public static ImportResult ParseImportResult(string rawXml)
    {
        try
        {
            var doc = TallyXmlClient.ParseSafe(rawXml);
            var created = int.TryParse(doc.Descendants("CREATED").FirstOrDefault()?.Value, out var c) ? c : 0;
            var altered = int.TryParse(doc.Descendants("ALTERED").FirstOrDefault()?.Value, out var a) ? a : 0;
            var errors = int.TryParse(doc.Descendants("ERRORS").FirstOrDefault()?.Value, out var e) ? e : 0;
            var lastVchId = long.TryParse(doc.Descendants("LASTVCHID").FirstOrDefault()?.Value, out var v) ? v : (long?)null;
            var lineError = doc.Descendants("LINEERROR").FirstOrDefault()?.Value;

            var success = errors == 0 && (created > 0 || altered > 0) && string.IsNullOrWhiteSpace(lineError);

            return new ImportResult(
                Success: success,
                TallyReference: lastVchId?.ToString(CultureInfo.InvariantCulture),
                MasterId: lastVchId,
                AlterId: null,
                CreatedCount: created,
                AlteredCount: altered,
                ErrorsCount: errors,
                ErrorCode: success ? null : ErrorCodes.VoucherImportFailed,
                ErrorMessage: lineError ?? (success ? null : "Tally reported 0 created/altered or non-zero errors."),
                RawResponseXml: rawXml
            );
        }
        catch (Exception ex)
        {
            return new ImportResult(
                Success: false,
                TallyReference: null,
                MasterId: null,
                AlterId: null,
                CreatedCount: 0,
                AlteredCount: 0,
                ErrorsCount: 1,
                ErrorCode: ErrorCodes.InvalidXmlResponse,
                ErrorMessage: ex.Message,
                RawResponseXml: rawXml
            );
        }
    }

    public static IReadOnlyList<TallyCompany> ParseCompanies(string rawXml)
    {
        var doc = TallyXmlClient.ParseSafe(rawXml);
        var list = new List<TallyCompany>();
        foreach (var comp in doc.Descendants("COMPANY"))
        {
            var name = comp.Element("NAME")?.Value ?? comp.Attribute("NAME")?.Value ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            var guid = comp.Element("GUID")?.Value ?? name;
            var formalName = comp.Element("FORMALNAME")?.Value;
            var gstin = comp.Element("GSTIN")?.Value ?? comp.Element("PARTYGSTIN")?.Value;
            var state = comp.Element("STATENAME")?.Value;
            var country = comp.Element("COUNTRYNAME")?.Value;
            var currency = comp.Element("CURRENCYSYMBOL")?.Value;
            var alterId = long.TryParse(comp.Element("ALTERID")?.Value, out var aid) ? aid : 0;

            list.Add(new TallyCompany(
                Guid: guid,
                Name: name,
                FormalName: formalName,
                BooksFrom: ParseTallyDate(comp.Element("BOOKSFROM")?.Value),
                StartingFrom: ParseTallyDate(comp.Element("STARTINGFROM")?.Value),
                Gstin: gstin,
                StateName: state,
                CountryName: country,
                CurrencySymbol: currency,
                LastAlterId: alterId
            ));
        }
        return list;
    }

    public static DateTime? ParseTallyDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateTime.TryParseExact(value.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt;
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            return dt;
        return null;
    }
}

using FSS.Connector.Core.Models;
using FSS.Tally.XML;
using Xunit;

namespace FSS.Connector.Tests;

public class TallyXmlParserTests
{
    [Fact]
    public void ParseImportResult_ShouldReturnSuccess_WhenCreatedIsPositiveAndNoErrors()
    {
        var xml = "<RESPONSE><CREATED>1</CREATED><ALTERED>0</ALTERED><ERRORS>0</ERRORS><LASTVCHID>4501</LASTVCHID></RESPONSE>";
        var result = TallyXmlParser.ParseImportResult(xml);
        Assert.True(result.Success);
        Assert.Equal("4501", result.TallyReference);
        Assert.Equal(1, result.CreatedCount);
    }

    [Fact]
    public void ParseImportResult_ShouldReturnFailure_WhenLineErrorPresent()
    {
        var xml = "<RESPONSE><CREATED>0</CREATED><ERRORS>1</ERRORS><LINEERROR>Ledger does not exist</LINEERROR></RESPONSE>";
        var result = TallyXmlParser.ParseImportResult(xml);
        Assert.False(result.Success);
        Assert.Equal(ErrorCodes.VoucherImportFailed, result.ErrorCode);
    }

    [Fact]
    public void ParseCompanies_ShouldExtractCompanyList()
    {
        var xml = "<ENVELOPE><COMPANY><NAME>Acme Corp</NAME><GUID>guid-1</GUID><GSTIN>27ABCDE1234F1Z5</GSTIN></COMPANY></ENVELOPE>";
        var companies = TallyXmlParser.ParseCompanies(xml);
        Assert.Single(companies);
        Assert.Equal("Acme Corp", companies[0].Name);
        Assert.Equal("guid-1", companies[0].Guid);
    }
}

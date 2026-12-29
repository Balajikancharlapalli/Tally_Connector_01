using System.Net.Sockets;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using FSS.Connector.Core.Models;

namespace FSS.Tally.XML;

public class TallyXmlClient
{
    private readonly HttpClient _httpClient;
    private readonly int _maxResponseBytes;

    public TallyXmlClient(HttpClient? httpClient = null, TimeSpan? timeout = null, int maxResponseBytes = 10 * 1024 * 1024)
    {
        _httpClient = httpClient ?? new HttpClient();
        _httpClient.Timeout = timeout ?? TimeSpan.FromSeconds(30);
        _maxResponseBytes = maxResponseBytes;
    }

    public async Task<string> SendXmlAsync(
        string host,
        int port,
        string xmlPayload,
        string product = "Tally",
        string operation = "SendXml",
        CancellationToken cancellationToken = default)
    {
        var uri = $"http://{host}:{port}";
        try
        {
            using var content = new StringContent(xmlPayload, Encoding.UTF8, "application/xml");
            using var response = await _httpClient.PostAsync(uri, content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new TallyAdapterException(
                    ErrorCodes.TallyRequestFailed,
                    $"Tally returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                    product,
                    operation);
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0)
            {
                throw new TallyAdapterException(
                    ErrorCodes.TallyInvalidResponse,
                    "Tally returned an empty XML response.",
                    product,
                    operation);
            }

            if (bytes.Length > _maxResponseBytes)
            {
                throw new TallyAdapterException(
                    ErrorCodes.TallyInvalidResponse,
                    $"Tally response exceeded maximum allowed size of {_maxResponseBytes} bytes.",
                    product,
                    operation);
            }

            return Encoding.UTF8.GetString(bytes);
        }
        catch (TallyAdapterException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new TallyAdapterException(ErrorCodes.TallyCancelled, "Tally request was cancelled.", product, operation, ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new TallyAdapterException(ErrorCodes.TallyTimeout, "Tally request timed out.", product, operation, ex);
        }
        catch (HttpRequestException ex) when (ex.InnerException is SocketException se && se.SocketErrorCode == SocketError.ConnectionRefused)
        {
            throw new TallyAdapterException(ErrorCodes.TallyNotRunning, $"Tally is not running or port {port} refused connection.", product, operation, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new TallyAdapterException(ErrorCodes.TallyConnectionFailed, $"Failed to connect to Tally at {uri}: {ex.Message}", product, operation, ex);
        }
    }

    /// <summary>
    /// Backward-compatible overload.
    /// </summary>
    public Task<string> SendXmlAsync(string host, int port, string xmlPayload, CancellationToken cancellationToken = default)
        => SendXmlAsync(host, port, xmlPayload, "Tally", "SendXml", cancellationToken);

    /// <summary>
    /// Strips characters and numeric character references (e.g. &#4; / &#x04;) that are illegal in XML 1.0
    /// while preserving all valid XML 1.0 and Unicode characters.
    /// </summary>
    public static string SanitizeInvalidXml10Chars(string xml)
    {
        if (string.IsNullOrEmpty(xml)) return xml;

        // Remove invalid numeric character references such as &#4; or &#x04;
        var withoutInvalidEntities = System.Text.RegularExpressions.Regex.Replace(
            xml,
            @"&#(x[0-9a-fA-F]+|[0-9]+);",
            m =>
            {
                var raw = m.Groups[1].Value;
                var code = raw.StartsWith("x", StringComparison.OrdinalIgnoreCase)
                    ? int.Parse(raw[1..], System.Globalization.NumberStyles.HexNumber)
                    : int.Parse(raw);
                var valid = code == 0x09 || code == 0x0A || code == 0x0D || (code >= 0x20 && code <= 0xD7FF) || (code >= 0xE000 && code <= 0x10FFFF);
                return valid ? m.Value : string.Empty;
            });

        var sb = new StringBuilder(withoutInvalidEntities.Length);
        foreach (var ch in withoutInvalidEntities)
        {
            if (ch == 0x09 || ch == 0x0A || ch == 0x0D || (ch >= 0x20 && ch <= 0xD7FF) || (ch >= 0xE000 && ch <= 0xFFFD))
                sb.Append(ch);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Parses XML safely with XXE protection (DTD processing prohibited, XmlResolver null).
    /// </summary>
    public static XDocument ParseSafe(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new TallyAdapterException(ErrorCodes.TallyInvalidResponse, "XML payload is empty.", "Tally", "ParseSafe");

        try
        {
            var sanitized = SanitizeInvalidXml10Chars(xml);
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersFromEntities = 0,
                IgnoreWhitespace = true
            };
            using var stringReader = new StringReader(sanitized);
            using var xmlReader = XmlReader.Create(stringReader, settings);
            return XDocument.Load(xmlReader);
        }
        catch (XmlException ex)
        {
            throw new TallyAdapterException(ErrorCodes.InvalidXmlResponse, $"Malformed XML response: {ex.Message}", "Tally", "ParseSafe", ex);
        }
    }
}

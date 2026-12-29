using FSS.Connector.Core.Models;
using FSS.Tally.ERP9;
using FSS.Tally.Prime;
using FSS.Tally.XML;

namespace FSS.Tally.Discovery;

public class TallyDiscoveryService
{
    private readonly TallyXmlClient _xmlClient;

    public TallyDiscoveryService(TallyXmlClient? xmlClient = null)
    {
        _xmlClient = xmlClient ?? new TallyXmlClient();
    }

    public async Task<IReadOnlyList<TallyInstanceInfo>> DiscoverInstancesAsync(
        string host = "localhost",
        IEnumerable<int>? ports = null,
        CancellationToken cancellationToken = default)
    {
        var portList = ports ?? [9000, 9001, 9002, 9999];
        var discovered = new List<TallyInstanceInfo>();

        foreach (var port in portList)
        {
            var prime = new TallyPrimeAdapter(_xmlClient);
            if (await prime.ConnectAsync(host, port, cancellationToken))
            {
                var info = await prime.DetectVersionAsync(cancellationToken);
                if (info.Version == TallyVersion.TallyPrime)
                {
                    discovered.Add(info);
                    continue;
                }

                var erp9 = new TallyErp9Adapter(_xmlClient);
                await erp9.ConnectAsync(host, port, cancellationToken);
                discovered.Add(await erp9.DetectVersionAsync(cancellationToken));
            }
        }

        return discovered;
    }
}

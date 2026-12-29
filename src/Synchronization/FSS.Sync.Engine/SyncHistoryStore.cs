using System.Text.Json;
using FSS.Connector.Core.Models;
using FSS.Sync.Engine.Models;

namespace FSS.Sync.Engine;

public class SyncHistoryStore
{
    private readonly string _historyPath;

    public SyncHistoryStore(string? historyPath = null)
    {
        _historyPath = historyPath ?? Path.Combine(@"C:\ProgramData\FSS\TallyConnector", "sync_history.json");
    }

    public IReadOnlyList<SyncJobResult> LoadAll()
    {
        if (!File.Exists(_historyPath)) return [];
        try
        {
            var json = File.ReadAllText(_historyPath);
            return JsonSerializer.Deserialize<List<SyncJobResult>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void Append(SyncJobResult job)
    {
        var list = LoadAll().ToList();
        list.Insert(0, job);
        if (list.Count > 200) list = list.Take(200).ToList();

        var dir = Path.GetDirectoryName(_historyPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_historyPath, JsonSerializer.Serialize(list));
    }

    public IReadOnlyList<SyncJobResult> Query(string? company = null, SyncDirection? direction = null, SyncStatus? status = null)
    {
        return LoadAll().Where(j =>
            (string.IsNullOrWhiteSpace(company) || string.Equals(j.CompanyName, company, StringComparison.OrdinalIgnoreCase)) &&
            (!direction.HasValue || j.Direction == direction.Value) &&
            (!status.HasValue || j.Status == status.Value)).ToList();
    }
}

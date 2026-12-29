using System.Text.Json;

namespace FSS.Sync.Engine;

public sealed class CompanyReverseCheckpoint
{
    public string CompanyName { get; set; } = string.Empty;
    public string CompanyGuid { get; set; } = string.Empty;
    public long LastLedgerAlterId { get; set; }
    public long LastVoucherAlterId { get; set; }
    public bool IsInitialized { get; set; }
    public DateTimeOffset? LastSyncedAtUtc { get; set; }
}

public sealed class ReverseSyncCheckpointStore
{
    private readonly string _filePath;
    private readonly object _gate = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public ReverseSyncCheckpointStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "FSS", "TallyConnector", "reverse_sync_checkpoint.json");
    }

    public CompanyReverseCheckpoint GetCheckpoint(string companyKey)
    {
        lock (_gate)
        {
            var all = LoadAllUnsafe();
            if (all.TryGetValue(companyKey, out var cp))
            {
                if (!cp.IsInitialized)
                {
                    cp.IsInitialized = true;
                    SaveAllUnsafe(all);
                }
                return cp;
            }
            return new CompanyReverseCheckpoint { CompanyGuid = companyKey, IsInitialized = false };
        }
    }

    public void SaveCheckpoint(string companyKey, CompanyReverseCheckpoint checkpoint)
    {
        lock (_gate)
        {
            var all = LoadAllUnsafe();
            all[companyKey] = checkpoint;
            SaveAllUnsafe(all);
        }
    }

    private void SaveAllUnsafe(Dictionary<string, CompanyReverseCheckpoint> all)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
        var tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(all, JsonOptions));
        File.Move(tmp, _filePath, overwrite: true);
    }

    private Dictionary<string, CompanyReverseCheckpoint> LoadAllUnsafe()
    {
        if (!File.Exists(_filePath))
        {
            return new Dictionary<string, CompanyReverseCheckpoint>(StringComparer.OrdinalIgnoreCase);
        }
        var json = File.ReadAllText(_filePath);
        return JsonSerializer.Deserialize<Dictionary<string, CompanyReverseCheckpoint>>(json)
            ?? throw new InvalidDataException("Reverse sync checkpoint file deserialized to null.");
    }
}

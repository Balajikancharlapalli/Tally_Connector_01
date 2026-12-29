namespace FSS.Sync.Engine;

public sealed class CrossProcessCompanyLock : IDisposable
{
    private readonly Semaphore _semaphore;
    private bool _acquired;

    public CrossProcessCompanyLock(string companyName)
    {
        var safeName = new string(companyName.Where(char.IsLetterOrDigit).ToArray());
        _semaphore = OperatingSystem.IsWindows()
            ? new Semaphore(1, 1, $"FSS_TallyConnector_Sync_{safeName}")
            : new Semaphore(1, 1);
    }

    public bool TryAcquire(TimeSpan timeout)
    {
        _acquired = _semaphore.WaitOne(timeout);
        return _acquired;
    }

    public void Dispose()
    {
        if (_acquired)
        {
            _semaphore.Release();
            _acquired = false;
        }
        _semaphore.Dispose();
    }
}

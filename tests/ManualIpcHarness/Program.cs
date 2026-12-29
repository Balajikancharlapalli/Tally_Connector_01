using FSS.Sync.Engine;

var mode = args.FirstOrDefault()?.ToLowerInvariant();
if (mode == "server")
{
    var exitTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        exitTcs.TrySetResult();
    };

    using var server = new ServiceIpcServer(cmd =>
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Handled command: {cmd}");
        return $"OK:{cmd}";
    });
    await server.StartAsync();
    Console.WriteLine($"[PID {Environment.ProcessId}] IPC Server listening on {ServiceIpcProtocol.DefaultPipeName}. Press Ctrl+C to stop.");

    await exitTcs.Task;
    Console.WriteLine($"[PID {Environment.ProcessId}] IPC Server shutting down (Ctrl+C).");
}
else if (mode == "client")
{
    foreach (var cmd in new[] { "STATUS", "PAUSE", "RESUME", "CANCEL", "HISTORY", "INVALID" })
    {
        try
        {
            var resp = await ServiceIpcClient.SendCommandAsync(cmd, ServiceIpcProtocol.DefaultPipeName, 2000);
            Console.WriteLine($"{cmd} -> {resp}");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine($"{cmd} -> TIMEOUT/CANCELLED (server unavailable within 2000 ms)");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"{cmd} -> ERROR: {ex.Message}");
        }
    }
}
else
{
    Console.WriteLine("Usage: ManualIpcHarness [server|client]");
}

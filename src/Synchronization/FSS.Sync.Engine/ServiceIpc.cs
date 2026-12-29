using System.IO.Pipes;
using System.Text;

namespace FSS.Sync.Engine;

public static class ServiceIpcProtocol
{
    public const string DefaultPipeName = "FSS.TallyConnector.IPC";
    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "STATUS", "PAUSE", "RESUME", "CANCEL", "HISTORY"
    };

    public static bool IsValidCommand(string? cmd) => !string.IsNullOrWhiteSpace(cmd) && AllowedCommands.Contains(cmd.Trim());
}

public class ServiceIpcServer : IDisposable
{
    private readonly string _pipeName;
    private readonly Func<string, string> _commandHandler;
    private readonly CancellationTokenSource _cts = new();

    public ServiceIpcServer(Func<string, string> commandHandler, string pipeName = ServiceIpcProtocol.DefaultPipeName)
    {
        _commandHandler = commandHandler;
        _pipeName = pipeName;
    }

    public Task StartAsync()
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        _pipeName, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    ready.TrySetResult();

                    await server.WaitForConnectionAsync(_cts.Token);

                    using var reqCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                    reqCts.CancelAfter(TimeSpan.FromSeconds(5));

                    var buffer = new byte[4096];
                    var bytesRead = await server.ReadAsync(buffer, reqCts.Token);
                    var cmd = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();

                    var response = ServiceIpcProtocol.IsValidCommand(cmd)
                        ? _commandHandler(cmd.ToUpperInvariant())
                        : "ERROR:INVALID_COMMAND";

                    var respBytes = Encoding.UTF8.GetBytes(response);
                    await server.WriteAsync(respBytes, reqCts.Token);
                    await server.FlushAsync(reqCts.Token);
                    server.Disconnect();
                }
                catch (OperationCanceledException) { break; }
                catch { /* keep listener alive */ }
            }
        });

        return ready.Task;
    }

    public void Dispose()
    {
        _cts.Cancel();
    }
}

public static class ServiceIpcClient
{
    public static async Task<string> SendCommandAsync(string command, string pipeName = ServiceIpcProtocol.DefaultPipeName, int timeoutMs = 2000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cts.Token);

        var reqBytes = Encoding.UTF8.GetBytes(command);
        await client.WriteAsync(reqBytes, cts.Token);
        await client.FlushAsync(cts.Token);

        var buffer = new byte[4096];
        var bytesRead = await client.ReadAsync(buffer, cts.Token);
        return Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
    }
}

using Serilog;

namespace FSS.Infrastructure.Logging;

public static class ConnectorLoggerFactory
{
    public static ILogger CreateLogger(string logDirectory = @"C:\ProgramData\FSS\TallyConnector\logs")
    {
        Directory.CreateDirectory(logDirectory);
        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logDirectory, "connector-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30)
            .CreateLogger();
    }
}

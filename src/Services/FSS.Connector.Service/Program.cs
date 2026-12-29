using FSS.Connector.Service;
using FSS.Infrastructure.API;
using FSS.Sync.Engine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "FSSTallyConnectorService";
});

builder.Services.AddSingleton<ConnectorConfigStore>();
builder.Services.AddSingleton<SyncHistoryStore>();
builder.Services.AddSingleton<CustomerDataApiClient>();
builder.Services.AddSingleton<IReverseCustomerApiClient, CustomerDataApiReverseAdapter>();
builder.Services.AddSingleton<ITallyReverseSource>(_ => new TallyXmlReverseSource());
builder.Services.AddSingleton<ReverseSyncCheckpointStore>();
builder.Services.AddSingleton<AutomaticReverseSyncCoordinator>();
builder.Services.AddHostedService<SyncBackgroundWorker>();

var host = builder.Build();
await host.RunAsync();

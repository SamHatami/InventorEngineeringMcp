using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    DisableDefaults = true, ContentRootPath = AppContext.BaseDirectory
});
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton<Catalog>();
builder.Services.AddMcpServer().WithStdioServerTransport()
    .WithTools<KnowledgeTools>().WithTools<InventorTools>().WithTools<MechanicalTools>()
    .WithTools<TimingTools>();
await builder.Build().RunAsync();

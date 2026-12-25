using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

if (args is ["--codex-hook"])
{
    PromptHook.Run();
    return;
}

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    DisableDefaults = true, ContentRootPath = AppContext.BaseDirectory
});
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton<Catalog>();
builder.Services.AddSingleton<ContributionStore>();
builder.Services.AddSingleton<Consultation>();
builder.Services.AddMcpServer(options => options.ServerInstructions = Procedure.Instructions)
    .WithStdioServerTransport()
    .WithTools<KnowledgeTools>().WithTools<InventorTools>().WithTools<MechanicalTools>()
    .WithTools<TimingTools>().WithTools<ContributionTools>();
await builder.Build().RunAsync();

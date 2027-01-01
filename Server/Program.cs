using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

if (args is ["--codex-hook"])
{
    PromptHook.Run();
    return;
}

if (args is ["--broker",var pid,var directory,..] && (args.Length==3 || args is [_,_,_,"--allow-writes"]))
{
    await LiveBroker.Run(int.Parse(pid),directory,args.Length==4);
    return;
}
if (args is ["--export-evidence" or "--import-evidence", var path])
{
    new ContributionStore().Exchange(args[0]=="--export-evidence",path);
    return;
}
if(args.Length!=0) throw new ArgumentException("Invalid arguments");
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    DisableDefaults = true, ContentRootPath = AppContext.BaseDirectory
});
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton<Catalog>();
builder.Services.AddSingleton<ContributionStore>();
builder.Services.AddSingleton<TeamSync>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<TeamSync>());
builder.Services.AddSingleton<Consultation>();
builder.Services.AddMcpServer(options => options.ServerInstructions = Procedure.Instructions)
    .WithStdioServerTransport()
    .WithRequestFilters(filters => filters.AddCallToolFilter(ToolErrors.Filter))
    .WithTools<KnowledgeTools>().WithTools<InventorTools>().WithTools<MechanicalTools>()
    .WithTools<LiveTools>().WithTools<TimingTools>().WithTools<ContributionTools>().WithTools<TeamTools>().WithTools<DrawingTools>().WithTools<ProfileTools>().WithTools<Adoption>().WithTools<ApiReference>();
await builder.Build().RunAsync();

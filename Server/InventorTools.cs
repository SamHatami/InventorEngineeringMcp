using System.ComponentModel;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class InventorTools(Consultation consultation)
{
    [McpServerTool(Name="inventor_versions",ReadOnly=true,OpenWorld=false)]
    [Description("Check local 2026 and 2027 Autodesk Inventor interop assembly versions. No COM activation or licence checkout.")]
    public string Versions() => string.Join("\n", new[]{2026,2027}.Select(year =>
        $"{year}: " + (File.Exists(Interop.FileFor(year)) ?
        Interop.For(year).Library.GetName().Version!.ToString() : "not installed")));

    [McpServerTool(Name="inspect_api",ReadOnly=true,OpenWorld=false)]
    [Description("Read methods, properties, events or enum constants on an exact Inventor type. Optional member is a substring. Choose year 2026 or 2027.")]
    public string Inspect(int year, string type, string member = "") =>
        Interop.For(year).Inspect(type.Trim(),member.Trim()) +
        consultation.Advice(type + "." + member);

    [McpServerTool(Name="review_csharp",ReadOnly=true,OpenWorld=false)]
    [Description("Analyze supplied C# source against an installed Inventor interop. Include using directives and containing type. Checks Update2, Save2, discarded transactions, parameter Close(true), inline event handlers and Task.Run member access. Returns binding errors separately. Never executes source.")]
    public string Review(int year, string source) =>
        ReviewEngine.Analyze(Interop.For(year),source) + consultation.Advice(source);
}

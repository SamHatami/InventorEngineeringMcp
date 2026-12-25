using System.ComponentModel;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class KnowledgeTools(Catalog catalog)
{
    [McpServerTool(Name="search_knowledge",ReadOnly=true,OpenWorld=false)]
    [Description("Search sourced Inventor rules, prior native observations and analytical fixtures. Use a keyword, exact ID like T2 or E3, or empty string for all. E references point to observation IDs.")]
    public string Search(string query) => catalog.Search(query);

    [McpServerTool(Name="native_evidence",ReadOnly=true,OpenWorld=false)]
    [Description("Read bundled native experiment results, build numbers and limitations. Does not launch Inventor.")]
    public string Evidence() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"knowledge","native-evidence.md"));
}

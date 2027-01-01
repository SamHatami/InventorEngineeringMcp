using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class TeamTools(ContributionStore store,Catalog catalog)
{
    [McpServerTool(Name="package_contribution",ReadOnly=true,OpenWorld=false)]
    [Description("Prepare one local untrusted receipt for manual review and Git sharing. Review all fields for privacy. Does not publish.")]
    public string Package(string id)
    {
        using var receipt=JsonDocument.Parse(new ContributionTools(store,catalog).Get(id));
        var key=receipt.RootElement.GetProperty("id").GetString();
        var record=receipt.RootElement.GetProperty("untrustedLocalEvidence").EnumerateArray()
            .FirstOrDefault(r=>r.GetProperty("id").GetString()==key);
        if(record.ValueKind==JsonValueKind.Undefined)
            throw new ArgumentException("Supply a local C- receipt ID. Reviewed rules are shared through Git.");
        // A validation of a synced finding must point back to the shared parent on export.
        var export = System.Text.Json.Nodes.JsonNode.Parse(record.GetRawText())!;
        if (export["category"]!.GetValue<string>() == "validation" &&
            store.TeamSource(export["target"]!.GetValue<string>()) is string parent)
        {
            export["api"] = parent;
            export["target"] = parent;
        }
        if (export["category"]!.GetValue<string>() == "proposal" &&
            store.TeamSource(export["evidence"]!["source"]!.GetValue<string>()) is string source)
            export["evidence"]!["source"] = source;
        return JsonSerializer.Serialize(new {format="inventor-evidence-1",untrusted=export});
    }

    [McpServerTool(Name="import_contribution",Destructive=false,Idempotent=true,OpenWorld=false)]
    [Description("After manual review import one JSON packet into the local provisional inbox. For validation or proposal referencing a foreign receipt supply its verified local equivalent as localTarget. The new receipt is marked imported. No automatic approval.")]
    public string Import(string packet,string? localTarget=null)
    {
        if(packet.Length>200000) throw new ArgumentException("Packet too large");
        using var doc=JsonDocument.Parse(packet);
        var root=doc.RootElement;
        ProfileTools.CheckKeys(root);
        if(root.GetProperty("format").GetString()!="inventor-evidence-1") throw new ArgumentException("Unknown format");
        var r=root.GetProperty("untrusted");
        if(r.GetProperty("schemaVersion").GetInt32()!=1) throw new ArgumentException("Unknown schema");
        var api=r.GetProperty("api").GetString()!;
        var v=r.GetProperty("version").GetString()!;
        var e=r.GetProperty("evidence");
        string S(string key)=>e.GetProperty(key).GetString()!;
        string Target(string key)=>key.StartsWith("C-",StringComparison.OrdinalIgnoreCase)?
            localTarget??throw new ArgumentException("Map the original receipt to a reviewed local target"):key;
        var tools=new ContributionTools(store,catalog){Imported=true};
        return r.GetProperty("category").GetString() switch
        {
            "finding"=>tools.Finding(api,v,S("title"),S("expected"),S("observed"),S("reproduction"),S("evidence")),
            "validation"=>tools.Validate(Target(r.GetProperty("target").GetString()!),v,S("runId"),S("outcome"),S("reproduction"),S("evidence")),
            "proposal"=>tools.Propose(api,v,S("recommendation"),S("rationale"),S("applicability"),Target(S("source"))),
            "benchmark"=>tools.Benchmark(api,v,S("operation"),S("runId"),S("fixture"),S("baseline"),S("candidate"),S("boundaries"),S("equivalence"),
                e.GetProperty("baselineMs").Deserialize<double[]>()!,e.GetProperty("candidateMs").Deserialize<double[]>()!),
            _=>throw new ArgumentException("Unknown category")
        };
    }
}

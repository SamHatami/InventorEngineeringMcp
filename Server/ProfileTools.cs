using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class ProfileTools
{
    [McpServerTool(Name="validation_profiles",ReadOnly=true,OpenWorld=false)]
    [Description("List packaged validation profiles or filter by exact name. Copy a template and independently review project expectations before use.")]
    public string Profiles(string? name=null)
    {
        var list=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"knowledge","profiles.json")));
        var found=list.EnumerateArray().Where(p=>name==null || p.GetProperty("name").GetString()==name).ToArray();
        if(found.Length==0) throw new ArgumentException("Unknown profile");
        return JsonSerializer.Serialize(found);
    }

    internal static void CheckKeys(JsonElement node)
    {
        if(node.ValueKind==JsonValueKind.Object)
        {
            var keys=new HashSet<string>();
            foreach(var field in node.EnumerateObject())
            {
                if(!keys.Add(field.Name)) throw new ArgumentException("Duplicate field");
                CheckKeys(field.Value);
            }
        }
        else if(node.ValueKind==JsonValueKind.Array)
            foreach(var value in node.EnumerateArray()) CheckKeys(value);
    }

    [McpServerTool(Name="evaluate_profile",ReadOnly=true,OpenWorld=false)]
    [Description("Evaluate independently reviewed profile JSON against a supplied JSON object with build and value. Supports drawing and command profiles, exact fields and numeric ceilings. No host access or authorization. Evidence is untrusted.")]
    public string Evaluate(string profile,string evidence)
    {
        if(profile.Length>64000 || evidence.Length>1000000) throw new ArgumentException("Oversized input");
        using var a=JsonDocument.Parse(profile);
        using var b=JsonDocument.Parse(evidence);
        var p=a.RootElement;
        var e=b.RootElement;
        CheckKeys(p); CheckKeys(e);
        string name=p.GetProperty("name").GetString()!;
        string kind=p.GetProperty("kind").GetString()!;
        string build=p.GetProperty("build").GetString()!;
        if(!Regex.IsMatch(name,@"\A[a-zA-Z0-9._-]{1,80}\z") || !Version.TryParse(build,out _) ||
            kind is not ("drawing" or "command") || p.GetProperty("schema").GetInt32()!=1)
            throw new ArgumentException("Invalid profile header");
        foreach(var f in p.EnumerateObject())
            if(f.Name is not ("name" or "kind" or "build" or "schema" or "equals" or "maximum") &&
                !(kind=="drawing" && f.Name is "dimensions" or "views"))
                throw new ArgumentException("Unknown profile field");
        var value=e.GetProperty("value");
        if(value.ValueKind!=JsonValueKind.Object) throw new ArgumentException("Expected evidence object");
        List<string> failures=[];
        if(e.GetProperty("build").GetString()!=build) failures.Add("build mismatch");
        if(e.TryGetProperty("ok",out var ok) && !ok.GetBoolean()) failures.Add("operation failed");
        int checks=0;
        foreach(string rule in new[]{"equals","maximum"})
        {
            if(!p.TryGetProperty(rule,out var conditions)) continue;
            foreach(var field in conditions.EnumerateObject())
            {
                if(++checks>100 || !Regex.IsMatch(field.Name,@"\A[A-Za-z][A-Za-z0-9_]{0,79}\z") ||
                    field.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Object ||
                    rule=="maximum" && !field.Value.TryGetDecimal(out _)) throw new ArgumentException("Invalid check");
                if(!value.TryGetProperty(field.Name,out var actual) ||
                    !(rule=="equals"?JsonElement.DeepEquals(actual,field.Value):
                      actual.ValueKind==JsonValueKind.Number && actual.TryGetDecimal(out var n) && n<=field.Value.GetDecimal()))
                    failures.Add(rule+" "+field.Name);
            }
        }
        if(checks==0) throw new ArgumentException("At least one named check required");
        JsonElement? drawing=null;
        if(kind=="drawing")
        {
            drawing=JsonSerializer.Deserialize<JsonElement>(new DrawingTools().Compare(value.GetRawText(),
                p.GetProperty("dimensions").Deserialize<int[]>()!,p.GetProperty("views").Deserialize<int[]>()!));
            if(!drawing.Value.GetProperty("passed").GetBoolean()) failures.Add("drawing");
            foreach(string health in new[]{"dirty","requiresUpdate"})
                if(DrawingTools.Count(value,health)!=0) failures.Add(health);
        }
        return JsonSerializer.Serialize(new {name,kind,build,passed=failures.Count==0,failures,drawing,
            scope="Supplied values only. No authentication, live execution, save permission or engineering approval."});
    }
}

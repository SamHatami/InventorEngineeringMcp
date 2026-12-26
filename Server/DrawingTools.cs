using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class DrawingTools
{
    internal static int Count(JsonElement value,string key)
    {
        int n=value.GetProperty(key).GetInt32();
        return n is >=0 and <=1000000?n:throw new ArgumentException("Invalid count");
    }

    [McpServerTool(Name="compare_drawings",ReadOnly=true,OpenWorld=false)]
    [Description("Compare inspection value JSON against approved dimension and view counts by sheet in one-based order. Returns count deviations, health flags and all layout warnings. No CAD access.")]
    public string Compare(string inspection,int[] dimensions,int[] views)
    {
        if(dimensions.Length is <1 or >1000 || views.Length!=dimensions.Length ||
            dimensions.Concat(views).Any(v=>v is <0 or >1000000) || inspection.Length>1000000)
            throw new ArgumentException("Invalid sheet expectations");
        using var doc=JsonDocument.Parse(inspection);
        var report=doc.RootElement;
        ProfileTools.CheckKeys(report);
        var pages=report.GetProperty("sheetDetails");
        int n=pages.GetArrayLength();
        if(n is <1 or >1000 || n!=Count(report,"sheets")) throw new ArgumentException("Invalid sheet inventory");
        var issues=new List<string>();
        int totalViews=0,totalDims=0,stale=0,detached=0,overridden=0;
        for(int i=0;i<Math.Max(n,views.Length);i++)
        {
            string key=$"sheet {i+1}";
            if(i>=n) { issues.Add(key+" missing"); continue; }
            var p=pages[i];
            if(Count(p,"number")!=i+1) throw new ArgumentException("Wrong sheet order");
            int v=Count(p,"views"),d=Count(p,"dimensions");
            totalViews+=v; totalDims+=d;
            stale+=Count(p,"stale"); detached+=Count(p,"detached"); overridden+=Count(p,"overridden");
            if(i>=views.Length) issues.Add(key+" unexpected");
            else
            {
                if(d!=dimensions[i]) issues.Add($"{key} dimensions expected {dimensions[i]} found {d}");
                if(v!=views[i]) issues.Add($"{key} views expected {views[i]} found {v}");
            }
            foreach(string field in new[]{"detached","overridden","stale","invalidReferences","hidden","invalidValues"})
                if(Count(p,field)>0) issues.Add($"{key} {field} {Count(p,field)}");
        }
        if(totalViews!=Count(report,"views") || totalDims!=Count(report,"dimensions") ||
            detached!=Count(report,"detached") || overridden!=Count(report,"overridden") || stale!=Count(report,"staleViews"))
            throw new ArgumentException("Inconsistent totals");
        if(report.GetProperty("deferred").GetBoolean()) issues.Add("deferred updates");
        var layout=report.GetProperty("layout");
        return JsonSerializer.Serialize(new {passed=issues.Count==0 && layout.GetArrayLength()==0,issues,layout,
            limitation="Count and box checks only. Substitutions at equal counts and glyph legibility need human review."});
    }
}

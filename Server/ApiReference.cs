using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using System.Xml.Linq;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class ApiReference(Catalog catalog)
{
    internal record Entry(string id,string name,string summary);
    static readonly ConcurrentDictionary<int,Lazy<Dictionary<string,Entry[]>>> Cache=new();

    static Dictionary<string,Entry[]> Load(int year)
    {
        var path=Path.ChangeExtension(Interop.FileFor(year),".xml");
        if(!File.Exists(path)) throw new InvalidOperationException($"Missing Inventor {year} interop documentation (XML).");
        var doc=XDocument.Load(path);
        if(doc.Root?.Element("assembly")?.Element("name")?.Value!="Inventor")
            throw new InvalidDataException("Expected Autodesk interop documentation");
        return doc.Descendants("member").Select(x=>{
            string id=(string?)x.Attribute("name")??"";
            var name=id.Split('(')[0].Split('.');
            return new Entry(id,name.Length==3?name[1]+"."+name[2]:"",x.Element("summary")?.Value.Trim()??"");
        }).Where(x=>x.name!="" && x.summary!="").GroupBy(x=>x.name.Split('.')[0],StringComparer.OrdinalIgnoreCase)
          .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
    }

    [McpServerTool(Name="search_api_constraints",ReadOnly=true,OpenWorld=false)]
    [Description("Search installed Autodesk member summaries for restrictions by keyword or type. Text filter only. Check context and the exact installed signature before treating it as a contract.")]
    public string Constraints(int year,string query,int offset=0)
    {
        if(string.IsNullOrWhiteSpace(query) || query.Length>128 || offset<0)
            throw new ArgumentException("Supply a keyword and nonnegative offset");
        var api=Interop.For(year);
        var index=Cache.GetOrAdd(year,y=>new(()=>Load(y),LazyThreadSafetyMode.PublicationOnly)).Value;
        var filter=new System.Text.RegularExpressions.Regex(
            @"\b(must|only valid|not valid|returns nothing|will fail|read.only|cannot be)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        var hits=index.Values.SelectMany(group=>group)
            .Where(x=>x.id.StartsWith("M:") || x.id.StartsWith("P:") || x.id.StartsWith("E:"))
            .Where(x=>x.name.Contains(query.Trim(),StringComparison.OrdinalIgnoreCase) || x.summary.Contains(query.Trim(),StringComparison.OrdinalIgnoreCase))
            .Where(x=>filter.IsMatch(x.summary)).OrderBy(x=>x.id,StringComparer.Ordinal).ToArray();
        return JsonSerializer.Serialize(new {year,interop=api.Library.GetName().Version!.ToString(),source="Autodesk.Inventor.Interop.xml",
            total=hits.Length,offset,entries=hits.Skip(offset).Take(20),scope="Keyword matches only. Verify each member in context."});
    }

    [McpServerTool(Name="api_reference",ReadOnly=true,OpenWorld=false)]
    [Description("Look up installed Autodesk XML summaries by exact Inventor type and optional member substring, 20 per page. Includes matching engineering policy separately. Check inspect_api for exact runtime signatures.")]
    public string Lookup(int year,string type,string member="",int offset=0)
    {
        if(string.IsNullOrWhiteSpace(type) || type.Length>128 || member.Length>128 || offset<0)
            throw new ArgumentException("Supply a type and nonnegative offset");
        var api=Interop.For(year);
        var index=Cache.GetOrAdd(year,y=>new(()=>Load(y),LazyThreadSafetyMode.PublicationOnly)).Value;
        var key=type.Trim();
        if(key.StartsWith("Inventor.",StringComparison.OrdinalIgnoreCase))key=key[9..];
        var hits=index.GetValueOrDefault(key,[]).Where(x=>x.name.Split('.')[1].Contains(member.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        return JsonSerializer.Serialize(new {year,interop=api.Library.GetName().Version!.ToString(),source="Autodesk.Inventor.Interop.xml",
            total=hits.Length,offset,entries=hits.Skip(offset).Take(20).Select(x=>new {x.id,x.name,x.summary,
                policy=catalog.Search("["+x.name+"]").Split("\n\n").Where(s=>s.StartsWith('A'))})});
    }
}

using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

var server = args.Length > 0 ? Path.GetFullPath(args[0]) :
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Server/bin/Release/net10.0-windows/InventorEngineeringMcp.dll"));
if (!File.Exists(server)) throw new FileNotFoundException(server);
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
using var sandbox = new TestStore();
var readback = args is [_, "--readback", _, _];
var folder = readback ? Path.GetFullPath(args[2]) : sandbox.Path;
var timer = Stopwatch.StartNew();
await using var client = await McpClient.CreateAsync(new StdioClientTransport(new()
{
    Command = "dotnet", Arguments = [server], Name = "Inventor acceptance",
    EnvironmentVariables = new Dictionary<string,string?> { ["INVENTOR_ENGINEERING_HOME"] = folder }
}), cancellationToken: timeout.Token);
var tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
Console.WriteLine($"Launch through tools/list {timer.Elapsed.TotalMilliseconds:F1} ms, {tools.Count} tools");
var exercised = new HashSet<string>();
async Task<string> Call(string tool, object payload, bool expectError = false)
{
    var args = JsonSerializer.Deserialize<Dictionary<string,object?>>(JsonSerializer.Serialize(payload))!;
    var result = await client.CallToolAsync(tool,args,cancellationToken:timeout.Token);
    var text = string.Join("\n",result.Content.OfType<TextContentBlock>().Select(block=>block.Text));
    if ((result.IsError == true) != expectError) throw new Exception($"{tool}: {text}");
    exercised.Add(tool);
    return text;
}
void Require(bool pass,string context)
{
    if (!pass) throw new InvalidOperationException(context);
}
if (readback)
{
    using var receipt = JsonDocument.Parse(await Call("get_contribution",new {id=args[3]}));
    var record = receipt.RootElement.GetProperty("untrustedLocalEvidence")[0];
    var evidence = record.GetProperty("evidence").ToString();
    Require(record.GetProperty("id").GetString()==args[3] && record.GetProperty("status").GetString()=="observed"
        && record.GetProperty("api").ToString().Contains("GenerateOnSaveStatus"),"Wrong receipt");
    Require(evidence.Contains("30.") && evidence.Contains("31."),"Missing assembly versions");
    Console.WriteLine("Independent receipt readback passed");
    return;
}
var knowledge = await Call("search_knowledge",new {query=""});
Require(knowledge.Split("\n\n").Length >= 34,"Expected at least the initial 34 entries");
Require((await Call("search_knowledge",new {query="GetPropertyInfo"})).Contains("P2"),"Missing bulk read guidance");
Require((await Call("search_knowledge",new {query="t2"})).Contains("Document_Update2"),"Missing source");
Require((await Call("search_knowledge",new {query="E2"})).Contains("OverwriteProbe"),"Missing observation");
Require((await Call("search_knowledge",new {query="' OR 1=1 --"})).Contains("No matching"),"Expected literal match");
Require((await Call("native_evidence",new {})).Contains("304435030"),"Missing build");
var versions = await Call("inventor_versions",new {});
Console.WriteLine(versions);
var sample = "using Inventor; class Sample { void Run(Document doc) { doc.Update2(true); doc.Save2(); } }";
var available = new List<int>();
foreach (var year in new[]{2026,2027})
{
    if (versions.Contains($"{year}: not installed")) continue;
    available.Add(year);
    var api = await Call("inspect_api",new {year,type="Document",member="Update2"});
    Require(api.Contains("AcceptErrorsAndContinue") && api.Contains("T2 ·"),api);
    var states = await Call("inspect_api",new {year,type="ModelStates",member="GenerateOnSaveStatus"});
    Require(states.Contains("Member absent") == (year == 2026),states);
    var bad = await Call("review_csharp",new {year,source=sample});
    Require(bad.Contains("T2:") && bad.Contains("F2:") && bad.Contains("errors: 0") && bad.Contains("F2 ·"),bad);
    var good = await Call("review_csharp",new {year,source=sample.Replace("doc.Update2(true); doc.Save2();","if (doc.Update2(false)) doc.Save2(false);")});
    Require(good.Contains("Findings: 0. Compilation errors: 0"),good);
    var other = await Call("review_csharp",new {year,source="class C { bool Update2()=>true; void Run(){Update2();} }"});
    Require(other.Contains("Findings: 0"),other);
}
await Call("inspect_api",new {year=2020,type="Document"},true);
await Call("block_properties",new {xMm=-1,yMm=50,zMm=20,densityKgM3=7850},true);
var block = new {xMm=100,yMm=50,zMm=20,densityKgM3=7850};
var b = JsonDocument.Parse(await Call("block_properties",block)).RootElement;
Require(b.GetProperty("areaCm2").GetDouble()==160 && b.GetProperty("massKg").GetDouble()==0.785 &&
    b.GetProperty("volumeCm3").GetDouble()==100,b.ToString());
foreach (var (dx,state) in new[]{(40,"overlap"),(50,"touching"),(52,"separate")})
{
    var c = JsonDocument.Parse(await Call("cube_interference",new {sideMm=50,dxMm=dx})).RootElement;
    Require(c.GetProperty("state").GetString()==state && c.GetProperty("volumeCm3").GetDouble()==(dx==40?25:0),c.ToString());
}
var timing = await Call("compare_timings",new {operation="apply + save",baselineMs=new[]{19,20,21},candidateMs=new[]{10,8,12}});
var stats = JsonDocument.Parse(timing).RootElement;
Require(stats.GetProperty("medianReductionPercent").GetDouble()==50 && stats.GetProperty("speedup").GetDouble()==2,timing);
await Call("compare_timings",new {operation="invalid",baselineMs=Array.Empty<int>(),candidateMs=new[]{1}},true);
if (available.Count == 0) throw new Exception("No installed interop. Full acceptance requires Inventor.");
Require(client.ServerInstructions?.Contains("consult_inventor") == true,"Missing startup procedure");
await ContributionTests.Run(Call,Require,server,sandbox.Path);
Require(tools.All(t=>exercised.Contains(t.Name)),"Tool missing a client test");
Console.WriteLine("Acceptance passed");
async Task Measure(string tool,object input)
{
    await Call(tool,input);
    List<double> samples = [];
    for(int i=0;i<31;i++)
    {
        timer.Restart();
        await Call(tool,input);
        samples.Add(timer.Elapsed.TotalMilliseconds);
    }
    samples.Sort();
    Console.WriteLine($"{tool}: warm n=31 median {samples[15]:F3} ms p95 {samples[29]:F3} ms");
}
await Measure("search_knowledge",new {query="T2"});
await Measure("inspect_api",new {year=available.Last(),type="Document",member="Update2"});
await Measure("block_properties",block);
await Measure("review_csharp",new {year=available.Last(),source=sample});

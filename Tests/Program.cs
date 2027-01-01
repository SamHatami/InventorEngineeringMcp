using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

// Skips only the checks that need an installed interop. Never a substitute for full acceptance.
bool offline=args is [_,"--offline"];
if(args is ["--sdk-projects",var sdk]) { ProjectReview.Sdk(sdk); return; }
if(args is ["--project",var items,var project]) { ProjectReview.Run(items,project); return; }
var server = args.Length > 0 ? Path.GetFullPath(args[0]) :
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Server/bin/Release/net10.0-windows/InventorEngineeringMcp.dll"));
if (!File.Exists(server)) throw new FileNotFoundException(server);
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
using var sandbox = new TestStore();
// Acceptance must never require network access or use the operator's GitHub credentials.
Environment.SetEnvironmentVariable("INVENTOR_ENGINEERING_SYNC","bundled");
if (args.Length<=1 || offline) await TeamSyncTests.Run(sandbox.Path);
if(args.Length<=1 || offline) { AuditTests.Run(sandbox.Path); await HostFreeTests.Run(sandbox.Path); }
var readback = args is [_, "--readback", _, _];
var folder = args is [_, "--live",_,var home] ? home : args is [_, "--imported",var dest] ? dest : readback ? Path.GetFullPath(args[2]) : sandbox.Path;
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
    if (expectError && text==$"An error occurred invoking '{tool}'.") throw new Exception($"{tool} hid its error message");
    exercised.Add(tool);
    return text;
}
void Require(bool pass,string context)
{
    if (!pass) throw new InvalidOperationException(context);
}
async Task CheckProfile(string name,JsonElement value,bool expected,string build)
{
    var template=JsonSerializer.Deserialize<JsonElement>(await Call("validation_profiles",new {name}))[0].GetRawText();
    var result=await Call("evaluate_profile",new {profile=template,evidence=JsonSerializer.Serialize(new {build,value})});
    Require(JsonSerializer.Deserialize<JsonElement>(result).GetProperty("passed").GetBoolean()==expected,result);
    Console.WriteLine($"Profile {name} expected={expected} verified");
}
if(args is [_,"--lifecycle",var path])
{
    var observed=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(path));
    await CheckProfile("tank-lifecycle",observed,true,observed.GetProperty("build").GetString()!);
    return;
}
if(args is [_, "--review-linked",var sourcePath])
{
    var source="using System; using System.IO; using System.Linq; using System.Threading; using System.Collections.Generic;\n"+
        File.ReadAllText(sourcePath).ReplaceLineEndings("\n");
    var review=await Call("review_csharp",new {year=2027,source});
    Console.WriteLine(review);
    // The operator owns this opened copy. Keep the advisory visible and pin it to the guarded call.
    var guarded=source.IndexOf("Check(Known(opened.FullFileName));\n            opened.Close(true);",StringComparison.Ordinal);
    int line=guarded<0?0:source[..guarded].Count(c=>c=='\n')+2;
    Require(review.Contains("Findings: 0. Compilation errors: 0.") ||
        (line>0 && review.Contains("Findings: 1. Compilation errors: 0.") && review.Contains($"L{line} H2:")),
        "Linked operator review failed");
    return;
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
if (args is [_, "--live",var phase,_])
{
    string hostBuild="";
    async Task<JsonElement> Live(string name,object input,string? rejection=null)
    {
        var response=await Call(name,input);
        var body=JsonDocument.Parse(response).RootElement;
        Require(rejection==null ? body.GetProperty("ok").GetBoolean() :
            body.GetProperty("error").GetString()==rejection,response);
        if(rejection==null)hostBuild=body.GetProperty("build").GetString()!;
        Console.WriteLine($"{name} {rejection??"ok"}");
        return rejection==null?body.GetProperty("value"):default;
    }
    var status=await Live("live_status",new {});
    Require(status.GetProperty("tools").GetArrayLength()>=46,"catalogue incomplete");
    if(phase=="project")
    {
        Require(status.GetProperty("linkedCopies").GetBoolean(),"Expected a linked broker");
        var first=await Live("inspect_linked_project",new {});
        Console.WriteLine(first.GetRawText());
        if(first.GetProperty("layout").GetArrayLength()>0)
            await CheckProfile("horizontal",first,false,hostBuild);
        var second=await Live("inspect_linked_project",new {});
        foreach(var key in new[]{"assemblies","parts","occurrences","leafOccurrences","sheets","views","dimensions"})
            Require(first.GetProperty(key).GetInt32()==second.GetProperty(key).GetInt32(),"Inconsistent inventory");
        await Live("apply_linked_change",new {ticket="no-ticket"},"invalid_ticket");
        return;
    }
    if(phase is "edge" or "hidden")
    {
        var plan=await Live("preview_linked_change",phase=="edge"
            ? new {file="SUP-LEGS.ipt",parameter="d0",mm=1100}
            : new {file="NOZ-N1.ipt",parameter="d4",mm=225});
        var key=plan.GetProperty("Ticket").GetString();
        await Live("apply_linked_change",new {ticket=key},"inspect_before_retry");
        await Live("apply_linked_change",new {ticket=key},"invalid_ticket");
        return;
    }
    if(phase is "horizontal" or "vertical")
    {
        var scope=await Live("inspect_linked_project",new {});
        Console.WriteLine(scope.GetRawText());
        await CheckProfile(phase,scope,true,hostBuild);
        await CheckProfile(phase=="horizontal"?"vertical":"horizontal",scope,false,hostBuild);
        var start=phase=="horizontal"?233:258;
        var target=new {file="NOZ-N1.ipt",parameter="d1",mm=start+5};
        var copyRoot=Environment.GetEnvironmentVariable("IE_TEST_PRIVATE_COPY")!;
        if(phase=="horizontal")
        {
            var stale=await Live("preview_linked_change",target);
            Require(stale.GetProperty("output").GetString()==copyRoot,"Wrong clone");
            var probe=Path.Combine(copyRoot,"test-companion.tmp");
            using(File.Open(probe,FileMode.CreateNew)) {}
            var staleRequest=new {ticket=stale.GetProperty("Ticket").GetString()};
            await Live("apply_linked_change",staleRequest,"stale");
            await Live("apply_linked_change",staleRequest,"invalid_ticket");
            File.Delete(probe);
        }
        var plan=await Live("preview_linked_change",target);
        var before=plan.GetProperty("before");
        var copy=Environment.GetEnvironmentVariable("IE_TEST_PRIVATE_COPY")!;
        Require(plan.GetProperty("output").GetString()==copy &&
            plan.GetProperty("saves").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(
                new[]{target.file,Path.GetFileName(Directory.GetFiles(copy,"*.iam").Single()),Path.GetFileName(Directory.GetFiles(copy,"*.idw").Single())}),
            "Wrong vessel save list");
        Require(Math.Abs(before.GetProperty("Mm").GetDouble()-start)<1e-6 &&
            before.GetProperty("Layout").GetRawText()==scope.GetProperty("layout").GetRawText(),"Unexpected vessel baseline");
        var vesselTicket=plan.GetProperty("Ticket").GetString();
        var result=await Live("apply_linked_change",new {ticket=vesselTicket});
        var after=result.GetProperty("after");
        Require(result.GetProperty("verified").GetBoolean() && result.GetProperty("reopened").GetBoolean() &&
            Math.Abs(after.GetProperty("Mm").GetDouble()-target.mm)<1e-6 &&
            after.GetProperty("Bom").GetArrayLength()==scope.GetProperty("parts").GetInt32() &&
            after.GetProperty("Bom").GetRawText()==before.GetProperty("Bom").GetRawText() &&
            after.GetProperty("Dimensions").GetArrayLength()==scope.GetProperty("dimensions").GetInt32(),"Wrong vessel result");
        var changed=before.GetProperty("Views").EnumerateArray().Zip(after.GetProperty("Views").EnumerateArray())
            .Count(p=>p.First.GetProperty("Endpoints").GetString()!=p.Second.GetProperty("Endpoints").GetString());
        Require(changed>0,"No projected geometry changed");
        var effects=result.GetProperty("fileEffects");
        Require(effects.GetRawText()==File.ReadAllText(Path.Combine(copy,".ie-output.json")),"Wrong audit receipt");
        Require(effects.EnumerateArray().Where(e=>e.GetProperty("kind").GetString()=="cad")
            .Select(e=>e.GetProperty("path").GetString()).ToHashSet().SetEquals(
                plan.GetProperty("saves").EnumerateArray().Select(e=>e.GetString())),"Save set mismatch");
        Console.WriteLine(JsonSerializer.Serialize(new {changed,layout=after.GetProperty("Layout"),
            volume=after.GetProperty("AssemblyCm3"),part=after.GetProperty("PartCm3")}));
        await Live("apply_linked_change",new {ticket=vesselTicket},"invalid_ticket");
        return;
    }
    var warm=phase=="warm";
    if(warm) phase="multi";
    if(phase is "branch" or "linked" or "nested" or "fault" or "multi" or "merged" or "interrupt")
    {
        Require(status.GetProperty("linkedCopies").GetBoolean(),"Linked broker not active");
        var target=new {file="SUP-LEGS.ipt",parameter="d0",mm=1100};
        await Live("preview_linked_change",new {file="../SUP-LEGS.ipt",parameter="d0",mm=1100},"invalid_input");
        await Live("apply_linked_change",new {ticket="fake"},"invalid_ticket");
        var copy=Environment.GetEnvironmentVariable("IE_TEST_PRIVATE_COPY")!;
        Require(Path.GetFileName(copy).StartsWith("run-"),"Need test private clone");
        if(phase is "fault" or "interrupt")
        {
            var plan=await Live("preview_linked_change",target);
            Require(plan.GetProperty("saves").EnumerateArray().Select(f=>f.GetString())
                .SequenceEqual(new[]{"SUP-LEGS.ipt","V12-reopen-control.iam","Parent.iam","Tank.idw"}),"Wrong save order");
            var faultToken=plan.GetProperty("Ticket").GetString();
            await Live("apply_linked_change",new {ticket=faultToken},"inspect_before_retry");
            if(phase=="interrupt") return;
            await Live("apply_linked_change",new {ticket=faultToken},"invalid_ticket");
            await Live("preview_linked_change",target,"read_only");
            return;
        }
        var first=await Live("preview_linked_change",target);
        Console.WriteLine($"Initialization ms {first.GetProperty("startupMs")}");
        Require(first.GetProperty("startupMs").GetInt64()>0 != warm,"Missing model initialization");
        Require(first.GetProperty("output").GetString()==copy,"Unexpected private directory");
        await Live("inspect_linked_project",new {},"read_only");
        var tempFile=Path.Combine(copy,target.file);
        File.SetLastWriteTimeUtc(tempFile,File.GetLastWriteTimeUtc(tempFile).AddSeconds(-15));
        await Live("apply_linked_change",new {ticket=first.GetProperty("Ticket").GetString()},"stale");
        var preview=await Live("preview_linked_change",target);
        Require(preview.GetProperty("startupMs").GetInt64()==0,"Repeated model initialization");
        Require(preview.GetProperty("before").GetProperty("Mm").GetDouble()==1030,"Wrong baseline");
        var token=preview.GetProperty("Ticket").GetString();
        await using var independent=await McpClient.CreateAsync(new StdioClientTransport(new()
        {
            Command="dotnet",Arguments=[server],Name="Linked independent",
            EnvironmentVariables=new Dictionary<string,string?>{["INVENTOR_ENGINEERING_HOME"]=folder}
        }),cancellationToken:timeout.Token);
        var reply=await independent.CallToolAsync("apply_linked_change",
            new Dictionary<string,object?>{{"ticket",token}},cancellationToken:timeout.Token);
        var raw=reply.Content.OfType<TextContentBlock>().Single().Text;
        Console.WriteLine(raw);
        var body=JsonDocument.Parse(raw).RootElement;
        Require(body.GetProperty("ok").GetBoolean(),raw);
        var value=body.GetProperty("value");
        var editId=preview.GetProperty("EditId").GetString();
        Require(value.GetProperty("EditId").GetString()==editId && editId!=token &&
            (await Live("live_status",new {})).GetProperty("lastEdit").GetProperty("EditId").GetString()==editId,"Edit not confirmed by ID");
        Require(value.GetProperty("reopened").GetBoolean() && value.GetProperty("verified").GetBoolean() &&
            value.GetProperty("saved").GetBoolean() && value.GetProperty("after").GetProperty("Mm").GetDouble()==1100,raw);
        Require(value.GetProperty("timings").GetProperty("reopenMs").GetInt64()>0,"Missing reopen time");
        if(phase=="branch")
        {
            Require(first.GetProperty("saves").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(
                new[]{"SUP-LEGS.ipt","V12-reopen-control.iam","Carrier.iam","Parent.iam","Tank.idw"}),"Wrong DAG order");
            var rows=value.GetProperty("after").GetProperty("Bom").EnumerateArray()
                .Where(r=>r.GetProperty("File").GetString()=="SUP-LEGS.ipt").ToArray();
            Require(rows.Length==2 && rows.All(r=>r.GetProperty("Extended").GetInt32()==4),"Shared count");
        }
        var initial=value.GetProperty("before");
        var final=value.GetProperty("after");
        if(phase is "multi" or "merged")
        {
            foreach(var snapshot in new[]{initial,final})
            {
                var states=snapshot.GetProperty("States");
                Require(states.GetArrayLength()==2,"Expected two states");
                foreach(var state in states.EnumerateArray())
                {
                    var n=state.GetProperty("Name").GetString()=="Single"?4:8;
                    foreach(var view in new[]{"Structured","PartsOnly"})
                    {
                        var merged=state.GetProperty(view).EnumerateArray().Where(r=>r.GetProperty("Merged").GetBoolean()).ToArray();
                        var factor=view=="Structured"?1:n/4;
                        Require(phase=="merged" ? merged.Length==2 &&
                            merged.All(r=>r.GetProperty("RowQuantity").GetInt32()==5*factor) &&
                            merged.Select(r=>r.GetProperty("Key").GetString()).Distinct().Count()==1 &&
                            merged.Single(r=>r.GetProperty("File").GetString()=="NOZ-N1.ipt").GetProperty("Quantity").GetInt32()==factor &&
                            merged.Single(r=>r.GetProperty("File").GetString()=="SUP-LEGS.ipt").GetProperty("Quantity").GetInt32()==4*factor
                            : merged.Length==0,"Invalid merged BOM");
                    }
                    Require(state.GetProperty("TargetCount").GetInt32()==n &&
                        state.GetProperty("Structured").GetArrayLength()==7 &&
                        state.GetProperty("PartsOnly").GetArrayLength()==6 &&
                        state.GetProperty("PartsOnly").EnumerateArray().Single(r=>r.GetProperty("File").GetString()=="SUP-LEGS.ipt")
                            .GetProperty("Quantity").GetInt32()==n,"Wrong state BOM");
                }
            }
        }
        if(phase is "nested" or "multi" or "merged")
        {
            var rows=final.GetProperty("Bom");
            Require(rows.GetArrayLength()==7 && rows.GetRawText()==initial.GetProperty("Bom").GetRawText() &&
                rows.EnumerateArray().Single(r=>r.GetProperty("File").GetString()=="SUP-LEGS.ipt")
                    .GetProperty("Extended").GetInt32()==(phase is "multi" or "merged"?8:4),"Invalid structured BOM");
            Require(initial.GetProperty("Dimensions")[0].GetProperty("ModelValue").GetDouble()==103 &&
                final.GetProperty("Dimensions")[0].GetProperty("ModelValue").GetDouble()==110,
                "Projected dimension did not follow extrusion");
        }
        double Delta(string key)=>final.GetProperty(key).GetDouble()-initial.GetProperty(key).GetDouble();
        Require(Math.Abs(Delta("AssemblyCm3")-(phase is "branch" or "multi" or "merged"?8:4)*Delta("PartCm3"))<0.001 && Delta("PartCm3")>0,
            "Unexpected leg multiplicity");
        Require(initial.GetProperty("Views").GetArrayLength()==5 &&
            initial.GetProperty("Views").EnumerateArray().Zip(final.GetProperty("Views").EnumerateArray())
                .Count(pair=>pair.First.GetProperty("Assembly").GetBoolean() &&
                    pair.First.GetProperty("Endpoints").GetString()!=pair.Second.GetProperty("Endpoints").GetString())>=2,
            "Expected two changed assembly projections");
        await Live("apply_linked_change",new {ticket=token},"invalid_ticket");
        await Live("preview_linked_change",target,"read_only");
        var log=await Call("live_history",new {limit=10});
        Require(log.Contains("apply_linked") && !log.Contains("SUP-LEGS") && !log.Contains(token!),log);
        Console.WriteLine(log);
        return;
    }
    var file="Test.ipt";
    var edit=new {file,parameter="ProbeLength",mm=25};
    await Live("inspect_linked_project",new {},"read_only");
    await Live("inspect_live_document",new {file="../Test.ipt"},"invalid_input");
    if(phase=="assembly")
    {
        var assembly=await Live("inspect_live_document",new {file="Test.iam"});
        Require(assembly.GetProperty("components").GetArrayLength()==51 && assembly.GetProperty("components").EnumerateArray().All(c=>c.GetProperty("isGrounded").GetBoolean()),"missing occurrence");
        await Live("preview_parameter_change",edit,"read_only");
        return;
    }
    await using var other=await McpClient.CreateAsync(new StdioClientTransport(new()
    {
        Command="dotnet",Arguments=[server],Name="Independent",
        EnvironmentVariables=new Dictionary<string,string?>{["INVENTOR_ENGINEERING_HOME"]=folder}
    }),cancellationToken:timeout.Token);
    var parallel=other.CallToolAsync("live_status",new Dictionary<string,object?>(),cancellationToken:timeout.Token).AsTask();
    await Live("inspect_live_document",new {file});
    Require((await parallel).Content.OfType<TextContentBlock>().Single().Text.Contains("\"ok\":true"),"parallel failed");
    await Live("preview_parameter_change",new {file,parameter="ProbeLength",mm=0},"invalid_input");
    await Live("preview_parameter_change",new {file,parameter="ProbeLength",mm=12},"unchanged");
    var old=(await Live("preview_parameter_change",edit)).GetProperty("Ticket").GetString();
    var ticket=(await Live("preview_parameter_change",edit)).GetProperty("Ticket").GetString();
    await Live("apply_parameter_change",new {ticket=old},"invalid_ticket");
    var applied=await other.CallToolAsync("apply_parameter_change",new Dictionary<string,object?>{{"ticket",ticket}},cancellationToken:timeout.Token);
    var receipt=applied.Content.OfType<TextContentBlock>().Single().Text;
    Require(receipt.Contains("\"verified\":true") && receipt.Contains("\"saved\":false"),receipt);
    await Live("apply_parameter_change",new {ticket},"invalid_ticket");
    await Live("preview_parameter_change",edit,"unsafe_part");
    var history=await Call("live_history",new {limit=100});
    Require(!history.Contains(file) && !history.Contains("ProbeLength") && history.Contains("invalid_ticket"),history);
    Console.WriteLine(history);
    return;
}
if(args is [_, "--imported",_])
{
    var imported=await Call("live_history",new {limit=100});
    Require(JsonDocument.Parse(imported).RootElement.GetProperty("untrustedObservations").GetArrayLength()==16 && imported.Contains("\"imported\":true") && imported.Contains("invalid_ticket"),imported);
    Console.WriteLine("Shared history readback passed");
    return;
}
foreach(var (name,payload) in new (string,object)[]{
    ("inspect_linked_project",new {}),("live_status",new {}),("inspect_live_document",new {file="Test.ipt"}),
    ("preview_parameter_change",new {file="Test.ipt",parameter="ProbeLength",mm=12}),
    ("preview_linked_change",new {file="Test.ipt",parameter="d0",mm=12}),
    ("apply_linked_change",new {ticket="invalid"}),
    ("apply_parameter_change",new {ticket="invalid"})})
    Require((await Call(name,payload)).Contains("broker_unavailable"),name);
using(new Mutex(false,LiveTools.RunningName(LiveTools.PipeFor(folder))))
    Require((await Call("live_status",new {})).Contains("broker_busy"),"Busy broker reported as missing");
await Call("live_history",new {limit=0},true);
Require((await Call("live_history",new {})).Contains("broker_unavailable"),"Missing failure record");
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
await Call("adoption_report",new {year=2020},true);
await Call("record_review_outcome",new {reviewId="missing",finding=1,outcome="accepted"},true);
foreach (var year in new[]{2026,2027})
{
    if (versions.Contains($"{year}: not installed")) continue;
    available.Add(year);
    var constraints=await Call("search_api_constraints",new {year,query="must"});
    var restrictionPage=JsonSerializer.Deserialize<JsonElement>(constraints);
    var xml=System.Xml.Linq.XDocument.Load(Path.ChangeExtension(Interop.FileFor(year),".xml"));
    var expectedRestrictions=xml.Descendants("member").Count(m=>m.Attribute("name")?.Value[0] is 'M' or 'P' or 'E' &&
        (m.Element("summary")?.Value.Contains("must",StringComparison.OrdinalIgnoreCase)??false));
    Require(expectedRestrictions>0 && restrictionPage.GetProperty("total").GetInt32()==expectedRestrictions &&
        restrictionPage.GetProperty("entries").GetArrayLength()==Math.Min(expectedRestrictions,20),constraints);
    await Call("search_api_constraints",new {year,query=" "},true);
    var localRef=await Call("api_reference",new {year,type="SheetMetalComponentDefinition",member="HasFlatPattern"});
    Require(localRef.Contains("A15") && localRef.Contains("P:Inventor."),localRef);
    await Call("api_reference",new {year,type="Face",offset=-1},true);
    var api = await Call("inspect_api",new {year,type="Document",member="Update2"});
    Require(api.Contains("AcceptErrorsAndContinue") && api.Contains("T2 ·"),api);
    var states = await Call("inspect_api",new {year,type="ModelStates",member="GenerateOnSaveStatus"});
    Require(states.Contains("Member absent") == (year == 2026),states);
    var consultationId=JsonSerializer.Deserialize<JsonElement>(await Call("consult_inventor",new {task="save document",year})).GetProperty("consultationId").GetString();
    var bad = await Call("review_csharp",new {year,source=sample,consultationId});
    var reviewId=bad.Split("reviewId=")[1].Split('\n')[0];
    var history=JsonSerializer.Deserialize<JsonElement>(await Call("adoption_report",new {consultationId}));
    var row=history.GetProperty("history").EnumerateArray().Single();
    Require(row.GetProperty("reviewId").GetString()==reviewId && row.GetProperty("year").GetInt32()==year && row.GetProperty("bound").GetBoolean(),"Missing review history");
    await Call("adoption_report",new {consultationId,year=year==2026?2027:2026},true);
    await Call("adoption_report",new {consultationId=Guid.NewGuid().ToString("N")},true);
    for(int repeat=0;repeat<2;repeat++)await Call("record_review_outcome",new {reviewId,finding=1,outcome="accepted"});
    await Call("record_review_outcome",new {reviewId,finding=1,outcome="false_positive"},true);
    await Call("review_csharp",new {year,source=sample,consultationId="unknown"},true);
    var adoption=JsonSerializer.Deserialize<JsonElement>(await Call("adoption_report",new {year}));
    Require(adoption.GetProperty("linked").GetInt32()==1 && adoption.GetProperty("decisions").EnumerateArray().Any(x=>x.GetProperty("outcome").GetString()=="accepted" && x.GetProperty("count").GetInt32()==1),"Missing decision");
    Require(bad.Contains("T2:") && bad.Contains("F2:") && bad.Contains("errors: 0") && bad.Contains("F2 ·"),bad);
    var good = await Call("review_csharp",new {year,source=sample.Replace("doc.Update2(true); doc.Save2();","if (doc.Update2(false)) doc.Save2(false);")});
    Require(good.Contains("Findings: 0. Compilation errors: 0"),good);
    foreach(var (id,risk,safe) in new[]{
        ("T1","m.StartTransaction((_Document)d,\"test\");","var t=m.StartTransaction((_Document)d,\"test\"); t.End();"),
        ("H2","d.Close(true);","d.Close(false);"),
        ("T2","d?.Update2(true);","if(d?.Update2(false)!=true) return;"),
        ("T1","m?.StartTransaction((_Document)d,\"test\");","var t=m?.StartTransaction((_Document)d,\"test\"); t?.End();"),
        ("H2","d?.Close(true);","d?.Close(false);"),
        ("V1","b.OnExecute += x=>{};","b.OnExecute += handler; b.OnExecute -= handler;"),
        ("H1","Task.Run(()=>d?.DisplayName);","var name=d?.DisplayName; Task.Run(()=>name);"),
        ("H1","Task.Run(()=>d.DisplayName);","var name=d.DisplayName; Task.Run(()=>name);")})
    {
        foreach(var body in new[]{risk,safe})
        {
            var code="using Inventor; using System.Threading.Tasks; class C {void M(TransactionManager m,Document d,ButtonDefinition b,ButtonDefinitionSink_OnExecuteEventHandler handler){"+body+"}}";
            var report=await Call("review_csharp",new {year,source=code});
            Require(report.Contains("errors: 0") && (body==risk?report.Contains(id+":") && report.Contains("help.autodesk.com"):report.Contains("Findings: 0.")),report);
        }
    }
    var other = await Call("review_csharp",new {year,source="class C { bool Update2()=>true; void Run(){Update2();} }"});
    Require(other.Contains("Findings: 0"),other);
}
Require((await Call("inspect_api",new {year=2020,type="Document"},true)).Contains("Choose Inventor 2026 or 2027"),"Missing year guidance");
if(available.Count==0 && offline)
{
    foreach(var (name,payload) in new (string,object)[]{("inspect_api",new {year=2027,type="Document"}),
        ("review_csharp",new {year=2027,source=sample}),("api_reference",new {year=2027,type="Document"}),
        ("search_api_constraints",new {year=2027,query="must"})})
        Require((await Call(name,payload,true)).Contains("Missing Inventor 2027 interop"),name);
}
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
Require((await Call("performance_evidence",new {query="linked"})).Contains("123520"),"Missing benchmark");
await Call("performance_evidence",new {query=""},true);
await Call("performance_evidence",new {query="lookup",size=5},true);
var measured=JsonSerializer.Deserialize<JsonElement>(await Call("performance_evidence",new {query="custom properties",size=64}));
Require(measured.GetProperty("micro").GetArrayLength()==1 && measured.GetRawText().Contains("GetPropertyInfo"),"Missing bulk trial");
await Call("validation_profiles",new {name="unknown"},true);
await CheckProfile("tank-lifecycle",JsonSerializer.SerializeToElement(new {command="NewTank"}),false,"31.20.33400.0");
await Call("evaluate_profile",new {profile="{}",evidence="{}"},true);
var custom=JsonSerializer.Serialize(new {schema=1,name="site",kind="command",build="31.20.33400.0",equals=new {command="Test"},maximum=new {elapsedMs=20}});
foreach(int ms in new[]{19,20,21})
{
    var answer=await Call("evaluate_profile",new {profile=custom,evidence=JsonSerializer.Serialize(new {build="31.20.33400.0",value=new {command="Test",elapsedMs=ms}})});
    Require(JsonSerializer.Deserialize<JsonElement>(answer).GetProperty("passed").GetBoolean()==(ms<=20),answer);
}
var sheetSample=new {sheets=1,dimensions=1,views=1,detached=0,overridden=0,staleViews=0,deferred=false,layout=Array.Empty<object>(),
    sheetDetails=new[]{new {number=1,views=1,dimensions=1,detached=0,overridden=0,stale=0,invalidReferences=0,hidden=0,invalidValues=0}}};
var inspection=JsonSerializer.Serialize(sheetSample);
var duplicate=inspection.Replace("\"layout\":[]","\"layout\":[1],\"layout\":[]");
await Call("compare_drawings",new {inspection=duplicate,dimensions=new[]{1},views=new[]{1}},true);
foreach(var key in new[]{"invalidValues","invalidReferences","hidden"})
{
    var mutated=inspection.Replace($"\"{key}\":0",$"\"{key}\":1");
    var flagged=await Call("compare_drawings",new {inspection=mutated,dimensions=new[]{1},views=new[]{1}});
    Require(flagged.Contains($"sheet 1 {key} 1"),flagged);
}
Require((await Call("compare_drawings",new {inspection,dimensions=new[]{2},views=new[]{1}})).Contains("expected 2 found 1"),"Missing count warning");
await Call("compare_drawings",new {inspection,dimensions=new[]{-1},views=new[]{1}},true);
var timing = await Call("compare_timings",new {operation="apply + save",baselineMs=new[]{19,20,21},candidateMs=new[]{10,8,12}});
var stats = JsonDocument.Parse(timing).RootElement;
Require(stats.GetProperty("medianReductionPercent").GetDouble()==50 && stats.GetProperty("speedup").GetDouble()==2,timing);
await Call("compare_timings",new {operation="invalid",baselineMs=Array.Empty<int>(),candidateMs=new[]{1}},true);
if (available.Count == 0 && !offline) throw new Exception("No installed interop. Full acceptance requires Inventor.");
Require(client.ServerInstructions?.Contains("consult_inventor") == true,"Missing startup procedure");
await ContributionTests.Run(Call,Require,server,sandbox.Path);
var local=JsonDocument.Parse(await Call("report_finding",new {api="Document.Close",version="2027",title="Transfer fixture",expected="closed",observed="closed",reproduction="New disposable part"})).RootElement;
var packet=await Call("package_contribution",new {id=local.GetProperty("id").GetString()});
await Call("package_contribution",new {id="invalid"},true);
Require((await Call("package_contribution",new {id="T2"},true)).Contains("local C- receipt"),"Reviewed rule packaged");
Require(await Call("package_contribution",new {id="C-"+local.GetProperty("id").GetString()![2..].ToUpperInvariant()})==packet,"Uppercase receipt ID refused");
Require(packet.Contains("\"imported\":false"),packet);
await Call("import_contribution",new {packet="{}"},true);
await Call("import_contribution",new {packet=packet.Replace("\"expected\":","\"expected\":\"bogus\",\"expected\":")},true);
Require((await Call("import_contribution",new {packet})).Contains("\"duplicate\":true"),"Retry not deduplicated");
await using(var peer=await McpClient.CreateAsync(new StdioClientTransport(new(){
    Command="dotnet",Arguments=[server],Name="Independent inbox",
    EnvironmentVariables=new Dictionary<string,string?>{["INVENTOR_ENGINEERING_HOME"]=Path.Combine(folder,"peer")}
})))
{
    var received=await peer.CallToolAsync("import_contribution",new Dictionary<string,object?>{{"packet",packet}});
    Require(received.IsError!=true && received.Content.OfType<TextContentBlock>().Single().Text is {} added && added.Contains("\"duplicate\":false") && added.Contains("\"imported\":true"),"Independent import failed");
    var foreign=JsonSerializer.Deserialize<JsonElement>(received.Content.OfType<TextContentBlock>().Single().Text).GetProperty("id").GetString();
    var challenge=await Call("submit_validation",new {targetId=local.GetProperty("id").GetString(),version="2027",runId="transfer",outcome="challenge",reproduction="Synthetic repeat",evidence="Contradiction"});
    var disputed=await Call("package_contribution",new {id=JsonSerializer.Deserialize<JsonElement>(challenge).GetProperty("id").GetString()});
    var parameters=new Dictionary<string,object?>{{"packet",disputed}};
    Require((await peer.CallToolAsync("import_contribution",parameters)).IsError==true,"Unmapped foreign ID accepted");
    parameters["localTarget"]=foreign;
    Require((await peer.CallToolAsync("import_contribution",parameters)).IsError!=true,"Mapped validation rejected");
    var detail=await peer.CallToolAsync("get_contribution",new Dictionary<string,object?>{{"id",foreign}});
    Require(detail.Content.OfType<TextContentBlock>().Single().Text is {} view && view.Contains("\"disputed\":true") && view.Contains("\"imported\":true") && !view.Contains("\"imported\":false"),"Dispute or origin lost");
}
Require(tools.All(t=>exercised.Contains(t.Name)),"Tool missing a client test");
Console.WriteLine(available.Count==0?"Offline checks passed. Full acceptance requires Inventor.":"Acceptance passed");
if(available.Count==0) return;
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

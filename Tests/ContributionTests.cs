using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

internal static class ContributionTests
{
    internal static async Task Run(Func<string,object,bool,Task<string>> tool, Action<bool,string> check,
        string server,string folder)
    {
        Task<string> Call(string name,object input) => tool(name,input,false);
        static JsonElement Read(string s) => JsonSerializer.Deserialize<JsonElement>(s);
        var guidance = await Call("get_contribution_guidelines",new {});
        var sync = Read(await Call("consult_inventor",new {task="UndoTransaction",year=2027}));
        var state = sync.GetProperty("teamSync");
        check(state.GetProperty("state").GetString()=="bundled" &&
            state.GetProperty("packets").GetInt32()==TeamSync.Bundle().Count(),state.ToString());
        var undo = Read(await Call("get_contribution",new {id="C-cbf9a1e0180845ad855001fed6c984b9"}));
        var parent = undo.GetProperty("id").GetString();
        check(sync.GetProperty("provisional").EnumerateArray().Any(x=>x.GetProperty("id").GetString()==parent),
            "Bundled evidence missing from consultation");
        var confirmation = undo.GetProperty("untrustedLocalEvidence").EnumerateArray()
            .First(x=>x.GetProperty("target").GetString()==parent && x.GetProperty("status").GetString()=="confirm");
        var exported = Read(await Call("package_contribution",new {id=confirmation.GetProperty("id").GetString()}));
        check(exported.GetProperty("untrusted").GetProperty("target").GetString()=="C-cbf9a1e0180845ad855001fed6c984b9",
            "Export lost the shared parent ID");
        await tool("get_contribution",new {id="C-00000000000000000000000000000000"},true);
        check(guidance.Contains("submit_validation") && guidance.Contains("find_similar_findings"),guidance);
        var consult = await Call("consult_inventor",new {task="IDW drawing refresh",year=2027});
        check(consult.Contains("D1") && consult.Contains("D2"),consult);
        check(consult.Contains("review_csharp") && consult.Contains("get_contribution_guidelines"),consult);
        var exact = await Call("consult_inventor",new {task=" f2 "});
        check(exact.Contains("F2") && !exact.Contains("H1"),exact);
        await tool("consult_inventor",new {task="save",year=2024},true);
        var finding = new {api="Document.Update2",version="2027.2", title="Recompute returned false",
            expected="Successful update",observed="Returned false",reproduction="Synthetic fixture A",
            evidence="synthetic observation for test only"};
        var first = Read(await Call("report_finding",finding));
        var id = first.GetProperty("id").GetString()!;
        check(first.GetProperty("status").GetString()=="observed",first.ToString());
        var retry = Read(await Call("report_finding",finding));
        check(retry.GetProperty("id").GetString()==id && retry.GetProperty("duplicate").GetBoolean(),retry.ToString());
        await tool("report_finding",finding with {version="2029"},true);
        await tool("report_finding",finding with {evidence=@"D:\users\private\secret.iam"},true);
        foreach (var leak in new[]{"mail someone@example.com","opened ACME-Tank.ipt","ghp_"+new string('a',36),
            "Authorization: x","Bearer "+new string('b',24),"accessToken=abc","password: x"})
            check((await tool("report_finding",finding with {evidence=leak},true)).Contains("Remove local paths"),leak);
        foreach (var plain in new[]{"Task.Run(work, cancellationToken: ct)","saved an .ipt with ModelContextProtocol@2.5.0"})
            check((await Call("report_finding",finding with {evidence=plain})).Contains("\"imported\":false"),plain);
        check((await Call("report_finding",new {finding.api,version="2026",finding.title,finding.observed,
            finding.expected,finding.reproduction})).Contains("hypothesis"),"Unverified claim classified incorrectly");
        var similar = await Call("find_similar_findings",new {query="Update2 recompute"});
        check(similar.Contains(id),similar);
        await tool("find_similar_findings",new {query=" "},true);
        var bench = new {api="Save2",version="2026.4",operation="save",runId="fixture-1",
            fixture="local part, warm",baseline="all",candidate="changed",boundaries="click through save",
            equivalence="reopened files compared",baselineMs=new[]{10,20,30},candidateMs=new[]{5,10,15}};
        var benchId = Read(await Call("submit_benchmark",bench)).GetProperty("id").GetString();
        var report = await Call("get_contribution",new {id=benchId});
        check(report.Contains("medianReductionPercent") && report.Contains("baselineMs"),report);
        await tool("submit_benchmark",bench with {candidateMs=new[]{0}},true);
        await tool("submit_benchmark",bench with {candidateMs=new[]{9}},true);
        var proposal = new {api=finding.api,version=finding.version,recommendation="Check the result",
            rationale="Prevent stale geometry", applicability="Model update",source=id};
        check((await Call("propose_best_practice",proposal)).Contains("proposed"),"Missing proposal");
        await Call("propose_best_practice",proposal with {source="https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_Update2.htm"});
        await tool("propose_best_practice",proposal with {source="file:///private.txt"},true);
        var validation = new {targetId=id,version="2027.2",runId="run-1",outcome="confirm",
            reproduction="Repeat A",evidence="same result"};
        await Call("submit_validation",validation);
        await tool("submit_validation",validation with {outcome="challenge"},true);
        await tool("submit_validation",validation with {targetId="F9999"},true);
        await tool("submit_validation",validation with {outcome="approved"},true);
        await Call("submit_validation",validation with {runId="run-2",outcome="challenge",evidence="different result"});
        await Call("submit_validation",validation with {targetId="T2",outcome="challenge"});
        var rule = await Call("get_contribution",new {id="T2"});
        check(Read(rule).GetProperty("disputed").GetBoolean(),rule);
        var queue = await Call("list_contributions",new {});
        check(queue.Contains("disputed") && !queue.Contains("established"),queue);
        await tool("list_contributions",new {offset=-1},true);
        await tool("get_contribution",new {id="F9999"},true);
        var context = await Call("consult_inventor",new {task="Check Update2 failure"});
        check(context.Contains(id) && context.Contains("disputed") && !context.Contains("synthetic observation"),context);
        check(!(await Call("search_knowledge",new {query="synthetic observation"})).Contains(id),"Untrusted rule leaked");
        await VerifyPersistence(server,folder,id);
        await VerifyHook(server);
        Console.WriteLine("Consultation, isolated inbox, deduplication, disputes, second client and prompt hook passed");
    }

    private static async Task VerifyPersistence(string server,string folder,string id)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var other = await McpClient.CreateAsync(new StdioClientTransport(new()
        {
            Command="dotnet", Arguments=[server],
            EnvironmentVariables=new Dictionary<string,string?> { ["INVENTOR_ENGINEERING_HOME"]=folder }
        }),cancellationToken:timeout.Token);
        var result=await other.CallToolAsync("get_contribution",new Dictionary<string,object?>{{"id",id}},
            cancellationToken:timeout.Token);
        var text=result.Content.OfType<TextContentBlock>().Single().Text!;
        using var doc=JsonDocument.Parse(text);
        if (!doc.RootElement.GetProperty("disputed").GetBoolean() ||
            doc.RootElement.GetProperty("untrustedLocalEvidence").GetArrayLength()!=3) throw new Exception(text);
    }

    private static async Task VerifyHook(string server)
    {
        foreach (var prompt in new[]{"Inventor Update2 privateMarker","Fix the tank drawing view","Write a poem","Fix tank CSS"})
        {
            using var process=Process.Start(new ProcessStartInfo("dotnet")
            {
                ArgumentList={server,"--codex-hook"}, UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true
            })!;
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{hook_event_name="UserPromptSubmit",prompt}));
            process.StandardInput.Close();
            var text=await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            if (process.ExitCode!=0 || text.Contains("privateMarker")) throw new Exception("Hook failure");
            if (prompt.Contains("Inventor"))
            {
                var ctx=JsonSerializer.Deserialize<JsonElement>(text).GetProperty("hookSpecificOutput");
                if (!ctx.GetProperty("additionalContext").GetString()!.Contains("T2")) throw new Exception(text);
            }
            else if (prompt.Contains("drawing"))
            {
                if (!text.Contains("consult_inventor")) throw new Exception("Missing drawing guidance");
            }
            else if (text.Length!=0) throw new Exception("Unrelated prompt received guidance");
        }
    }
}

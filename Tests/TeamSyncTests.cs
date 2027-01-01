using System.Text.Json;

internal static class TeamSyncTests
{
    static void Check(bool ok,string context)
    {
        if (!ok) throw new InvalidOperationException(context);
    }

    static string Response(char revision, params TeamPacket[] packets) =>
        JsonSerializer.Serialize(new {data=new {repository=new { @object=new {
            oid=new string(revision,40),
            entries=packets.Select(p=>new {name=p.Id+".json",mode=33188,@object=new {isTruncated=false,text=p.Raw}})
        }}}});

    internal static async Task Run(string root)
    {
        const string home="INVENTOR_ENGINEERING_HOME";
        var prior=Environment.GetEnvironmentVariable(home);
        try
        {
            Environment.SetEnvironmentVariable(home,Path.Combine(root,"sync-tests"));
            using var catalog=new Catalog();
            var store=new ContributionStore();
            var team=new TeamTools(store,catalog);
            var tools=new ContributionTools(store,catalog);
            using var sync=new TeamSync(store,catalog);
            var bundle=TeamSync.Bundle().ToArray();
            var validation=bundle.Single(p=>p.Id=="C-7b620d9722ff47b7a782f7d3e9b3449c");
            var finding=bundle.Single(p=>p.Id==validation.Parent);
            var other=bundle.First(p=>p.Parent is null && p.Id!=finding.Id);
            Task Refresh(string body) => sync.RefreshAsync(_=>Task.FromResult(body),default);
            // A previously authored local finding must retain its identity and origin.
            var f=JsonSerializer.Deserialize<JsonElement>(finding.Raw).GetProperty("untrusted");
            var e=f.GetProperty("evidence");
            string S(string key)=>e.GetProperty(key).GetString()!;
            var original=tools.Finding(f.GetProperty("api").GetString()!,f.GetProperty("version").GetString()!,
                S("title"),S("expected"),S("observed"),S("reproduction"),S("evidence"));
            var id=JsonSerializer.Deserialize<JsonElement>(original).GetProperty("id").GetString()!;
            await Refresh(Response('a',other,validation));
            Check(sync.Status.State=="rejected" && store.Related("").Count==1,"Orphan partially imported");
            await Refresh(Response('b',validation,finding));
            Check(sync.Status.State=="current" && store.ResolveReceipt(finding.Id)==id,"Wrong local mapping");
            Check(tools.Get(finding.Id).Contains("\"imported\":false") && store.Related("").Count==2,"Lost local origin");
            await Refresh(Response('b',validation,finding));
            Check(store.Related("").Count==2,"Repeated sync duplicated records");
            var changed=finding with {Raw=finding.Raw.Replace("UndoTransaction","ChangedTransaction")};
            Check(changed.Raw!=finding.Raw,"Invalid test fixture");
            await Refresh(Response('c',changed,other));
            Check(sync.Status.State=="rejected" && store.Related("").Count==2,"Mutated ID accepted");
            await Refresh(Response('d',other,other));
            Check(sync.Status.State=="rejected" && store.Related("").Count==2,"Duplicate ID accepted");
            await Refresh(Response('e',other with {Raw=other.Raw.Replace("\"format\":","\"format\":1,\"format\":")}));
            Check(sync.Status.State=="rejected" && store.Related("").Count==2,"Duplicate field accepted");
            await Refresh(Response('f',finding,validation,other));
            Check(sync.Status.State=="current" && store.Related("").Count==3,"New revision ignored");
            await sync.RefreshAsync(_=>throw new IOException("private diagnostics"),default);
            Check(sync.Status.State=="unavailable" && sync.Status.Packets==3 &&
                !JsonSerializer.Serialize(sync.Summary()).Contains("private"),"Unsafe offline fallback");
            var peer=new ContributionStore();
            Check(peer.ResolveReceipt(validation.Id)==store.ResolveReceipt(validation.Id),"Lost mapping on restart");
            Check(peer.ApplyTeam(catalog,[finding])==3,"Older bundle hid newer cached packets");
            await Task.WhenAll(Task.Run(()=>store.ApplyTeam(catalog,bundle.Reverse())),
                Task.Run(()=>peer.ApplyTeam(catalog,bundle)));
            Check(bundle.All(p=>store.Exists(store.ResolveReceipt(p.Id)) || p.Status is "confirm" or "inconclusive" or "challenge"),
                "Concurrent sync lost receipts");
            Check(JsonSerializer.Deserialize<JsonElement>(team.Package(validation.Id)).GetProperty("untrusted")
                .GetProperty("target").GetString()==finding.Id,"Broken export parent");
            Console.WriteLine("Team sync, cached restart, local origin, atomic rejection and concurrent replay passed");
        }
        finally { Environment.SetEnvironmentVariable(home,prior); }
    }
}

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.Text.Json.Nodes;

// Checks that need no Inventor installation. The stub covers call shapes, not Autodesk signatures.
static class HostFreeTests
{
    const string Stub="""
        namespace Inventor {
          public interface Document { bool Update2(bool AcceptErrorsAndContinue=true); bool Rebuild2(bool AcceptErrorsAndContinue=true);
            void Save2(bool SaveDependents=true); void Close(bool SkipSave=false); Document Parent {get;} }
          public interface Transaction { void End(); }
          public interface TransactionManager { Transaction StartTransaction(Document d,string name); }
          public interface Application { TransactionManager TransactionManager {get;} void Quit(); }
        }
        """;

    static void Require(bool pass,string context)
    {
        if(!pass) throw new Exception(context);
    }

    internal static async Task Run(string root)
    {
        Review();
        await Edits(root);
        Migration(root);
        Require(ToolErrors.Describe(new FileNotFoundException(@"C:\private\model.ipt"))==null &&
            ToolErrors.Describe(new UnauthorizedAccessException(@"C:\private"))==null,"Path exposed in error");
        Console.WriteLine("Host-free review, edit outcome, migration and error checks passed");
    }

    static void Review()
    {
        var framework=((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p=>Path.GetFileName(p) is "System.Private.CoreLib.dll" or "System.Runtime.dll")
            .Select(p=>(MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();
        var options=new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var stub=CSharpCompilation.Create("Autodesk.Inventor.Interop",[CSharpSyntaxTree.ParseText(Stub)],framework,options);
        foreach(var (body,expected) in new[]{
            ("d.Update2();","T2"),("d?.Update2();","T2"),("_=d?.Update2();","T2"),("a?.Parent?.Update2();","T2"),
            ("a?.Parent.Update2();","T2"),("System.Action f=()=>d?.Update2();","T2"),
            ("if(d?.Update2(false)!=true) return;",""),("var ok=d?.Update2();",""),
            ("d?.Rebuild2();","R1"),("if(d?.Rebuild2()==true) return;",""),
            ("d.Close(true);","H2"),("d?.Close(true);","H2"),("d?.Close(false);",""),
            ("var own=d.Parent; own?.Close(true);",""),("d?.Parent?.Close(true);",""),
            ("app?.TransactionManager?.StartTransaction(d,\"x\");","T1"),
            ("var t=app?.TransactionManager?.StartTransaction(d,\"x\"); t?.End();",""),
            ("app?.Quit();","R23"),("d?.Save2();","F2"),("d?.Save2(false);","")})
        {
            var tree=CSharpSyntaxTree.ParseText("using Inventor; class C { void M(Application app,Document d,Document a){"+body+"} }");
            var compilation=CSharpCompilation.Create("Sample",[tree],[..framework,stub.ToMetadataReference()],options);
            var errors=compilation.GetDiagnostics().Where(x=>x.Severity==DiagnosticSeverity.Error).ToArray();
            Require(errors.Length==0,body+" "+string.Join(" ",errors.Select(x=>x.ToString())));
            var found=ReviewEngine.Scan(compilation.GetSemanticModel(tree));
            Require(expected=="" ? found.Count==0 : found.Count==1 && found[0].Contains($" {expected}: "),
                $"{body} expected [{expected}] found [{string.Join("; ",found)}]");
        }
    }

    static async Task Edits(string root)
    {
        var folder=Directory.CreateDirectory(Path.Combine(root,"edits")).FullName;
        var file=Path.Combine(folder,"Probe.ipt");
        File.WriteAllText(file,"");
        var session=new FakeSession(file);
        var broker=new LiveBroker(session,folder,true,1,null);
        async Task<JsonElement> Send(LiveRequest request,string? error=null)
        {
            var (text,stop)=await broker.Handle(request);
            var body=JsonSerializer.Deserialize<JsonElement>(text);
            Require(!stop && (error==null ? body.GetProperty("ok").GetBoolean() :
                body.GetProperty("error").GetString()==error),$"{request.Operation} expected {error??"ok"} got {text}");
            return error==null ? body.GetProperty("value") : default;
        }
        async Task<string> Last()=>(await Send(new("status"))).GetProperty("lastEdit").GetRawText();
        async Task<(string Ticket,string Id)> Preview(int mm)
        {
            var plan=await Send(new("preview","Probe.ipt","Length",mm));
            var pair=(plan.GetProperty("Ticket").GetString()!,plan.GetProperty("EditId").GetString()!);
            Require(pair.Item1!=pair.Item2,"Ticket exposed as edit ID");
            return pair;
        }
        Require(await Last()=="null","Edit reported before any attempt");
        var a=await Preview(20);
        Require(await Last()=="null","Preview recorded as edit");
        Require((await Send(new("apply",Ticket:a.Ticket))).GetProperty("EditId").GetString()==a.Id,"Wrong edit ID");
        var first=await Last();
        Require(first.Contains(a.Id) && first.Contains("\"ok\"") && !first.Contains(a.Ticket),first);

        // B is refused as stale and its response is lost. A's success must not pass for B.
        session.Dirty=false;
        var b=await Preview(30);
        File.SetLastWriteTimeUtc(file,File.GetLastWriteTimeUtc(file).AddSeconds(-15));
        await Send(new("apply",Ticket:b.Ticket),"stale");
        await Send(new("apply",Ticket:b.Ticket),"invalid_ticket");
        Require(await Last()==first && !first.Contains(b.Id),"Refused edit changed or matched the last outcome");

        // C fails after the write. Later refusals keep its original outcome and time.
        var c=await Preview(40);
        session.FailUpdate=true;
        await Send(new("apply",Ticket:c.Ticket),"inspect_before_retry");
        var failed=await Last();
        Require(failed.Contains(c.Id) && failed.Contains("inspect_before_retry"),failed);
        await Task.Delay(20);
        await Send(new("apply",Ticket:c.Ticket),"inspect_before_retry");
        await Send(new("preview","Probe.ipt","Length",50),"inspect_before_retry");
        Require(await Last()==failed,"Refusal advanced the edit time");

        // Linked edits report the attempt through the broker callback.
        broker=new LiveBroker(session,folder,false,1,(r,begin)=>
        {
            if(r.Ticket=="refused") throw new Rejected("stale");
            begin(r.Ticket=="good"?"edit-1":"edit-2");
            return r.Ticket=="good" ? new {verified=true} : throw new Rejected("inspect_before_retry");
        });
        await Send(new("apply_linked",Ticket:"good"));
        var linked=await Last();
        await Send(new("apply_linked",Ticket:"refused"),"stale");
        Require(linked.Contains("edit-1") && await Last()==linked,"Linked refusal changed the outcome");
        await Send(new("apply_linked",Ticket:"bad"),"inspect_before_retry");
        Require((await Last()).Contains("edit-2"),"Missed failed linked edit");
    }

    // One clean standard part with a literal user parameter, as the Autodesk adapter reports it.
    sealed class FakeSession(string file) : IAutodeskSession
    {
        internal bool Dirty,FailUpdate;
        int mm=10;
        public SortedSet<string> Tools { get; }=[];
        public void CheckHost() {}
        public Task<JsonNode> Call(string name,object arguments)
        {
            if(name=="edit_parameter")
            {
                mm=int.Parse(JsonSerializer.SerializeToNode(arguments)!["expression"]!.GetValue<string>().Split(' ')[0]);
                Dirty=true;
            }
            object reply=name switch
            {
                "get_all_open_documents"=>new {pagination=new {pageNumber=1,hasNextPage=false,totalCount=1},data=new {documents=new[]{new {
                    fullFileName=file,documentSubType="StandardPart",isActive=true,isReadOnly=false,isDirty=Dirty,isUpToDate=true,
                    referencedDocuments=Array.Empty<string>(),properties=new {IsPart=true,IsiPartMember=false,IsiPartFactory=false,
                        IsContentMember=false,IsModelStateMember=false,IsModelStateFactory=false}}}}},
                "get_representations"=>new {data=new {modelStates=new[]{new {isActive=true,modelStateType="kMasterModelStateType"}}}},
                "get_document_parameters"=>new {data=new[]{new {name="Length",expression=$"{mm} mm",parameterType="kUserParameter",
                    units="mm",healthStatus="kUpToDateHealth",modelValueType="kNominalValue",modelValue=mm/10.0}}},
                "update_document"=>new {data=!FailUpdate},
                _=>new {data=true}
            };
            return Task.FromResult(JsonSerializer.SerializeToNode(reply)!);
        }
    }

    // A 1.0.0 store has no origin column. Its records stay readable with an unknown origin.
    static void Migration(string root)
    {
        const string key="INVENTOR_ENGINEERING_HOME";
        var prior=Environment.GetEnvironmentVariable(key);
        var folder=Directory.CreateDirectory(Path.Combine(root,"migration")).FullName;
        var id="C-"+new string('a',32);
        using(var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(folder,"contributions.db"),Pooling=false}.ToString()))
        {
            db.Open();
            using var cmd=db.CreateCommand();
            cmd.CommandText=$$"""
                CREATE TABLE records(id TEXT PRIMARY KEY, category TEXT NOT NULL, api TEXT NOT NULL, version TEXT NOT NULL,
                  status TEXT NOT NULL, target TEXT, identity TEXT NOT NULL UNIQUE,
                  payload TEXT NOT NULL, created TEXT NOT NULL, schema_version INTEGER NOT NULL DEFAULT 1);
                INSERT INTO records VALUES('{{id}}','finding','Save2','2027','observed',NULL,'k','{}','2026-01-01',1);
                """;
            cmd.ExecuteNonQuery();
        }
        try
        {
            Environment.SetEnvironmentVariable(key,folder);
            _=new ContributionStore();
            var read=new ContributionStore().Read(id,null);
            Require(read.Contains("\"imported\":null"),read);
        }
        finally { Environment.SetEnvironmentVariable(key,prior); }
    }
}

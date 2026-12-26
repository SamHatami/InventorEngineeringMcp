using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Data.Sqlite;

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

    internal static void Run(string root)
    {
        Review();
        Edits();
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

    static void Edits()
    {
        var saved=EditOutcome.Next(null,"apply_linked","ok");
        Require(saved is {Outcome:"ok"} && EditOutcome.Next(saved,"apply_linked","invalid_ticket")==saved &&
            EditOutcome.Next(saved,"inspect","ok")==saved && EditOutcome.Next(saved,"preview_linked","ok")==saved,"Lost edit outcome");
        Require(EditOutcome.Next(saved,"apply","inspect_before_retry")!.Outcome=="inspect_before_retry","Missed uncertain edit");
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

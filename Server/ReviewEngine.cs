using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

internal static class ReviewEngine
{
    private static readonly Dictionary<string,(int Number,string Advice)> Checks=File.ReadLines(
        Path.Combine(AppContext.BaseDirectory,"knowledge","diagnostics.md"))
        .Where(line=>line.StartsWith("| R",StringComparison.Ordinal)).Select(line=>line.Split('|'))
        .ToDictionary(p=>p[3].Split('[',']')[1],p=>(int.Parse(p[1].Trim().Split(' ')[0][1..]),p[2].Trim()));

    private static readonly MetadataReference[] Framework = GetReferences();

    private static MetadataReference[] GetReferences()
    {
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        string[] names = ["System.Private.CoreLib","System.Runtime","mscorlib","System.Collections","System.Linq",
            "System.Text.RegularExpressions","System.Security.Cryptography","System.Threading.Thread","System.Diagnostics.Process","System.Diagnostics.FileVersionInfo","System.Console","System.ComponentModel.Primitives",
            "System.Runtime.InteropServices","netstandard"];
        return names.Select(name => MetadataReference.CreateFromFile(Path.Combine(runtime,name+".dll"))).ToArray();
    }

    public static string Analyze(Interop api, string source)
    {
        if (string.IsNullOrWhiteSpace(source) || source.Length > 100_000)
            throw new ArgumentException("Supply 1–100000 characters of C#.");
        var tree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create("Inspection", [tree], [..Framework, api.Reference],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var model = compilation.GetSemanticModel(tree);
        var errors = compilation.GetDiagnostics().Where(d=>d.Severity == DiagnosticSeverity.Error).ToArray();
        var findings=Scan(model);
        var header = $"Interop {api.Library.GetName().Version}. Findings: {findings.Count}. Compilation errors: {errors.Length}.";
        return string.Join("\n", new[]{header}.Concat(findings.Take(100))
            .Concat(errors.Take(10).Select(e => e.ToString()))
            .Append("Advisory snippet analysis only. Unresolved calls and downstream control flow are outside coverage."));
    }

    // In a?.B() the invocation sits inside a conditional access that carries the statement context.
    private static bool Discarded(IOperation op)
    {
        while(op.Parent is IConditionalAccessOperation access && access.WhenNotNull==op) op=access;
        while(op.Parent is IConversionOperation { IsImplicit:true } conversion) op=conversion;
        return op.Parent is IExpressionStatementOperation or ISimpleAssignmentOperation { Target: IDiscardOperation };
    }

    private static IOperation? Receiver(IInvocationOperation op)
    {
        if(op.Instance is not IConditionalAccessInstanceOperation) return op.Instance;
        IOperation current=op;
        while(current.Parent is { } parent)
        {
            if(parent is IConditionalAccessOperation access && access.WhenNotNull==current) return access.Operation;
            current=parent;
        }
        return null;
    }

    internal static List<string> Scan(SemanticModel model)
    {
        var tree=model.SyntaxTree;
        List<string> findings=[];
        static bool Worker(SyntaxNode node,SemanticModel model) =>
            node.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(lambda =>
                lambda.Parent?.Parent?.Parent is InvocationExpressionSyntax call &&
                model.GetSymbolInfo(call).Symbol is IMethodSymbol { Name:"Run" } m &&
                m.ContainingType.ToDisplayString()=="System.Threading.Tasks.Task");
        foreach(var node in tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>())
            if(node.IsKind(SyntaxKind.AddAssignmentExpression) && node.Right is AnonymousFunctionExpressionSyntax &&
               model.GetSymbolInfo(node.Left).Symbol is IEventSymbol ev &&
               ev.ContainingAssembly.Name=="Autodesk.Inventor.Interop")
                findings.Add($"L{node.GetLocation().GetLineSpan().StartLinePosition.Line+1} V1: [Medium, advisory] Inline event handler. Retain the delegate to unsubscribe. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ApplicationEvents.htm https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/events/how-to-subscribe-to-and-unsubscribe-from-events");
        foreach(var node in tree.GetRoot().DescendantNodes().Where(n=>n is MemberAccessExpressionSyntax or MemberBindingExpressionSyntax))
            if(Worker(node,model) && model.GetSymbolInfo(node).Symbol is IPropertySymbol or IMethodSymbol &&
               model.GetSymbolInfo(node).Symbol?.ContainingAssembly?.Name=="Autodesk.Inventor.Interop")
                findings.Add($"L{node.GetLocation().GetLineSpan().StartLinePosition.Line+1} H1: [Medium, advisory] Inventor member inside Task.Run. Verify owner thread and pass plain values. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Application.htm https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.run");
        foreach (var node in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetOperation(node) is not IInvocationOperation op) continue;
            var method = op.TargetMethod;
            bool discarded=Discarded(op),supplied=Receiver(op) is IParameterReferenceOperation;
            if (method.ContainingAssembly.Name != "Autodesk.Inventor.Interop") continue;
            var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            var key=method.ContainingType.Name.TrimStart('_')+"."+method.Name;
            if(method.Name=="Rebuild2" && method.ReturnType.SpecialType==SpecialType.System_Boolean) key="Document.Rebuild2";
            if(Checks.TryGetValue(key,out var check))
            {
                bool Arg(int index,bool expected)=>op.Arguments.Any(a=>a.Parameter?.Ordinal==index && a.Value.ConstantValue.Value is bool b && b==expected);
                bool hit=check.Number switch
                {
                    19=>discarded && Arg(1,false),
                    20=>discarded && Arg(2,false),
                    21=>supplied && Arg(1,true),
                    22=>supplied && Arg(0,false),
                    23 or 24=>supplied,
                    _=>discarded
                };
                if(hit) findings.Add($"L{line} R{check.Number}: [Medium, advisory] {check.Advice} https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/{key.Replace('.','_')}.htm");
            }
            if (method.Name == "Update2" && method.ReturnType.SpecialType == SpecialType.System_Boolean && discarded)
                findings.Add($"L{line} T2: [High, direct] https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Update2.htm ignored {method.ContainingType.Name}.Update2 result. Stop dependent work on false.");
            if (method.Name == "Save2" && op.Arguments.Any(a=>a.Parameter?.Ordinal==0 && a.IsImplicit))
                findings.Add($"L{line} F2: [High, direct] Save2 implicitly saves dirty dependents. Confirm save scope. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Save2.htm");
            if(method.Name=="StartTransaction" && method.ContainingType.Name=="TransactionManager" && discarded)
                findings.Add($"L{line} T1: [High, advisory] Discarded transaction. Verify ownership and completion on failure. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/TransactionManager_StartTransaction.htm");
            if(method.Name=="Close" && method.ContainingType.Name.EndsWith("Document",StringComparison.Ordinal) &&
                supplied && op.Arguments.Any(a=>a.Parameter?.Name=="SkipSave" && a.Value.ConstantValue is { HasValue:true,Value:true }))
                findings.Add($"L{line} H2: [High, advisory] Close(true) on a document parameter. Verify ownership before discarding edits. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Close.htm");
        }
        return findings;
    }
}

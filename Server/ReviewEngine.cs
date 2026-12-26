using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

internal static class ReviewEngine
{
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
            if (method.ContainingAssembly.Name != "Autodesk.Inventor.Interop") continue;
            var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            if (method.Name == "Update2" && method.ReturnType.SpecialType == SpecialType.System_Boolean &&
                op.Parent is IExpressionStatementOperation or ISimpleAssignmentOperation { Target: IDiscardOperation })
                findings.Add($"L{line} T2: [High, direct] https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Update2.htm ignored {method.ContainingType.Name}.Update2 result. Stop dependent work on false.");
            if (method.Name == "Save2" && op.Arguments.Any(a=>a.Parameter?.Ordinal==0 && a.IsImplicit))
                findings.Add($"L{line} F2: [High, direct] Save2 implicitly saves dirty dependents. Confirm save scope. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Save2.htm");
            if(method.Name=="StartTransaction" && method.ContainingType.Name=="TransactionManager" &&
                op.Parent is IExpressionStatementOperation or ISimpleAssignmentOperation { Target: IDiscardOperation })
                findings.Add($"L{line} T1: [High, advisory] Discarded transaction. Verify ownership and completion on failure. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/TransactionManager_StartTransaction.htm");
            if(method.Name=="Close" && method.ContainingType.Name.EndsWith("Document",StringComparison.Ordinal) &&
                op.Instance is IParameterReferenceOperation && op.Arguments.Any(a=>a.Parameter?.Name=="SkipSave" && a.Value.ConstantValue is { HasValue:true,Value:true }))
                findings.Add($"L{line} H2: [High, advisory] Close(true) on a document parameter. Verify ownership before discarding edits. https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Close.htm");
        }
        return findings;
    }
}

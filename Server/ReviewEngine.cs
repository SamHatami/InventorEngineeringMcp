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
        List<string> findings = [];
        foreach (var node in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetOperation(node) is not IInvocationOperation op) continue;
            var method = op.TargetMethod;
            if (method.ContainingAssembly.Name != "Autodesk.Inventor.Interop") continue;
            var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            if (method.Name == "Update2" && method.ReturnType.SpecialType == SpecialType.System_Boolean &&
                op.Parent is IExpressionStatementOperation or ISimpleAssignmentOperation { Target: IDiscardOperation })
                findings.Add($"L{line} T2: ignored {method.ContainingType.Name}.Update2 result. Stop dependent work on false.");
            if (method.Name == "Save2" && node.ArgumentList.Arguments.Count == 0)
                findings.Add($"L{line} F2: Save2() implicitly saves dirty dependents. Confirm save scope.");
        }
        var header = $"Interop {api.Library.GetName().Version}. Findings: {findings.Count}. Compilation errors: {errors.Length}.";
        return string.Join("\n", new[]{header}.Concat(findings.Take(100))
            .Concat(errors.Take(10).Select(e => e.ToString()))
            .Append("Advisory snippet analysis only. Unresolved calls and downstream control flow are outside coverage."));
    }
}

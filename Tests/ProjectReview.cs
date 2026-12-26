using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

static class ProjectReview
{
    internal static void Sdk(string sdk)
    {
        var bin=Directory.GetParent(Path.GetDirectoryName(Interop.FileFor(2027))!)!.FullName;
        var desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet","shared","Microsoft.WindowsDesktop.App",Environment.Version.ToString());
        var paths=new[]{Interop.FileFor(2027),Path.Combine(bin,"stdole.dll"),Path.Combine(bin,"Autodesk.PackAndGo.Interop.dll")}
            .Concat(Directory.GetFiles(desktop,"*.dll")).Concat(((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator))
            .Where(File.Exists).DistinctBy(Path.GetFileName,StringComparer.OrdinalIgnoreCase);
        var refs=new List<MetadataReference>();
        foreach(var file in paths)
        {
            try { System.Reflection.AssemblyName.GetAssemblyName(file); }
            catch(BadImageFormatException) { continue; }
            refs.Add(MetadataReference.CreateFromFile(file));
        }
        int failures=0,projects=0;
        foreach(var csproj in Directory.GetFiles(sdk,"*.csproj",SearchOption.AllDirectories))
        {
            var name=Path.GetFileNameWithoutExtension(csproj);
            string folder=Path.GetDirectoryName(csproj)!;
            var files=Directory.GetFiles(folder,"*.cs").Where(f=>Path.GetFileName(f)!="AssemblyInfo.cs").ToList();
            var properties=Path.Combine(folder,"Properties");
            if(Directory.Exists(properties)) files.AddRange(Directory.GetFiles(properties,"*.cs").Where(f=>Path.GetFileName(f)!="AssemblyInfo.cs"));
            var compilation=CSharpCompilation.Create(name,files.Select(f=>CSharpSyntaxTree.ParseText(File.ReadAllText(f),path:f)),refs,
                new CSharpCompilationOptions(name is "SimpleAddInCS" or "CustomCommandCS"?OutputKind.DynamicallyLinkedLibrary:OutputKind.ConsoleApplication));
            if(File.ReadAllText(csproj).Contains("<ImplicitUsings>enable</ImplicitUsings>"))
                compilation=compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("global using System; global using System.IO; global using System.Linq; global using System.Collections.Generic; global using System.Threading; global using System.Threading.Tasks; global using System.Net.Http;"));
            var errors=compilation.GetDiagnostics().Where(d=>d.Severity==DiagnosticSeverity.Error).ToArray();
            int findings=0;
            foreach(var tree in compilation.SyntaxTrees)
                foreach(var finding in ReviewEngine.Scan(compilation.GetSemanticModel(tree))) {Console.WriteLine($"{name} {Path.GetFileName(tree.FilePath)} {finding}");findings++;}
            Console.WriteLine($"{name} files {files.Count} errors {errors.Length} findings {findings}");
            foreach(var e in errors.GroupBy(e=>e.Id).Take(4))Console.WriteLine(e.First().GetMessage());
            failures+=errors.Length;
            projects++;
        }
        if(projects==0 || failures!=0) throw new InvalidDataException("Incomplete SDK fixture binding");
    }

    internal static void Run(string items,string project)
    {
        var config=JsonDocument.Parse(File.ReadAllText(items)).RootElement;
        var options=new CSharpParseOptions(preprocessorSymbols:config.GetProperty("Properties").GetProperty("DefineConstants").GetString()!.Split(';'));
        const string output="Release/net10.0-windows/win-x64";
        var files=config.GetProperty("Items").GetProperty("Compile").EnumerateArray().Select(e=>e.GetProperty("FullPath").GetString()!)
            .Concat(Directory.GetFiles(Path.Combine(project,"obj",output),"*.GlobalUsings.g.cs")).Distinct().ToArray();
        var refs=((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Concat(Directory.GetFiles(Path.Combine(project,"bin",output),"*.dll").Where(f=>!Path.GetFileName(f).StartsWith("Sovelia.Tank.AddIn.Inventor2027")))
            .Concat(Directory.GetFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet","shared","Microsoft.WindowsDesktop.App",Environment.Version.ToString()),"*.dll"))
            .Where(f=>Path.GetFileName(f)!="WindowsBase.dll" || f.Contains("WindowsDesktop"))
            .Prepend(Interop.FileFor(2027)).DistinctBy(Path.GetFileName,StringComparer.OrdinalIgnoreCase);
        static bool Managed(string file)
        {
            try { System.Reflection.AssemblyName.GetAssemblyName(file); return true; }
            catch(BadImageFormatException) { return false; }
        }
        var compilation=CSharpCompilation.Create("Inspection",files.Select(f=>CSharpSyntaxTree.ParseText(File.ReadAllText(f),options,f)),
            refs.Where(Managed).Select(f=>MetadataReference.CreateFromFile(f)),new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var logger=System.Reflection.Assembly.LoadFrom(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".nuget/packages/microsoft.extensions.logging.abstractions/8.0.0/analyzers/dotnet/roslyn4.4/cs/Microsoft.Extensions.Logging.Generators.dll"));
        var regex=System.Reflection.Assembly.LoadFrom(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet","packs","Microsoft.NETCore.App.Ref",Environment.Version.ToString(),"analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll"));
        var generators=logger.GetTypes().Append(regex.GetType("System.Text.RegularExpressions.Generator.RegexGenerator",true)!).Where(t=>t.IsDefined(typeof(GeneratorAttribute),false)).Select(t=>
            Activator.CreateInstance(t) switch { IIncrementalGenerator g=>g.AsSourceGenerator(), ISourceGenerator g=>g,_=>throw new InvalidOperationException() });
        CSharpGeneratorDriver.Create(generators,parseOptions:options).RunGeneratorsAndUpdateCompilation(compilation,out var generated,out var diagnostics);
        if(diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error)) throw new InvalidDataException();
        compilation=(CSharpCompilation)generated;
        int count=0;
        foreach(var tree in compilation.SyntaxTrees)
            foreach(var finding in ReviewEngine.Scan(compilation.GetSemanticModel(tree))) { Console.WriteLine($"{Path.GetFileName(tree.FilePath)} {finding}"); count++; }
        var errors=compilation.GetDiagnostics().Where(e=>e.Severity==DiagnosticSeverity.Error).ToArray();
        Console.WriteLine($"Files {files.Length} findings {count} errors {errors.Length}");
        foreach(var e in errors.GroupBy(e=>e.Id).Take(12)) Console.WriteLine($"{e.Count()} {e.First()}");
        if(errors.Length>0) throw new InvalidDataException("Incomplete project binding");
    }
}

using System.Reflection;
using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;

internal sealed class Interop
{
    private static readonly ConcurrentDictionary<int,Interop> Cache = new();
    public static Interop For(int year) => Cache.GetOrAdd(year, y => new Interop(y));
    public Assembly Library { get; }
    public MetadataReference Reference { get; }

    public static string FileFor(int year)
    {
        if (year is not (2026 or 2027)) throw new ArgumentException("Choose Inventor 2026 or 2027.");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Autodesk", $"Inventor {year}", "Bin", "Public Assemblies", "Autodesk.Inventor.Interop.dll");
    }

    private Interop(int year)
    {
        var path = FileFor(year);
        if (!File.Exists(path)) throw new InvalidOperationException($"Missing Inventor {year} interop.");
        Library = Assembly.LoadFile(path);
        if (Library.GetName().Version?.Major != year - 1996)
            throw new InvalidOperationException("Unexpected Inventor interop version.");
        Reference = MetadataReference.CreateFromFile(path);
    }

    public string Inspect(string type, string member)
    {
        var name = type.StartsWith("Inventor.",StringComparison.OrdinalIgnoreCase) ? type[9..] : type;
        var target = Library.GetExportedTypes().FirstOrDefault(t =>
            t.Namespace == "Inventor" && t.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
        var title = $"Interop {Library.GetName().Version} | {name}";
        if (target is null) return title + " | Type absent";
        var entries = target.GetInterfaces().Prepend(target)
            .SelectMany(t => t.GetMembers(BindingFlags.Instance|BindingFlags.Public|BindingFlags.Static))
            .Where(m => m.Name.Contains(member,StringComparison.OrdinalIgnoreCase))
            .Select(Format).OfType<string>().Distinct().Order(StringComparer.Ordinal).ToArray();
        return title + (entries.Length == 0 ? " | Member absent" :
            $" | {entries.Length} matches (first 80)\n" + string.Join("\n",entries.Take(80)));
    }

    private static string? Format(MemberInfo m) => m switch
    {
        MethodInfo method when !method.IsSpecialName =>
            $"{method.ReturnType.Name} {m.Name}({Parameters(method.GetParameters())})",
        PropertyInfo p => $"{p.PropertyType.Name} {p.Name}" +
            (p.GetIndexParameters().Length > 0 ? $"[{Parameters(p.GetIndexParameters())}]" : "") +
            (p.CanRead ? " get" : "") + (p.CanWrite ? " set" : ""),
        FieldInfo f when f.IsLiteral => $"{m.Name} = {f.GetRawConstantValue()}",
        EventInfo e => $"event {m.Name} {e.EventHandlerType?.Name}",
        _ => null
    };

    private static string Parameters(IEnumerable<ParameterInfo> args) =>
        string.Join(", ",args.Select(p =>
            (p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : "") +
            (p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType).Name + " " + p.Name +
            (p.IsOptional ? (p.HasDefaultValue ? $" = {p.DefaultValue ?? "null"}" : " (optional)") : "")));
}

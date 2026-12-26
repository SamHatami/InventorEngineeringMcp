using System.Security.Cryptography;
using System.Text.Json;

// Only the operator reads the private tree. Never follow junctions or symlinks.
internal static class OutputAudit
{
    internal sealed record Entry(string path,long ticks,string sha256);
    internal sealed record Effect(string path,string kind,string change,string? before,string? after);
    const string Receipt=".ie-output.json";

    internal static Entry[] Snapshot(string root)
    {
        var entries=new List<Entry>();
        void Visit(DirectoryInfo dir,int depth)
        {
            if(depth>32 || dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Unsafe output tree");
            foreach(var item in dir.EnumerateFileSystemInfos())
            {
                if(item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException("Linked output");
                if(item is DirectoryInfo child) { Visit(child,depth+1); continue; }
                var path=Path.GetRelativePath(root,item.FullName);
                if(path.Equals(Receipt,StringComparison.OrdinalIgnoreCase) ||
                   path.Equals(".ie-verified",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unexpected receipt");
                using var stream=File.OpenRead(item.FullName);
                entries.Add(new(path,item.LastWriteTimeUtc.Ticks,Convert.ToHexString(SHA256.HashData(stream))));
            }
        }
        Visit(new(root),0);
        return entries.OrderBy(e=>e.path,StringComparer.Ordinal).ToArray();
    }

    internal static Effect[] Compare(Entry[] start,Entry[] end,IEnumerable<string> planned)
    {
        var old=start.ToDictionary(e=>e.path,StringComparer.Ordinal);
        var current=end.ToDictionary(e=>e.path,StringComparer.Ordinal);
        var expected=planned.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changes=new List<Effect>();
        foreach(var path in old.Keys.Union(current.Keys,StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            old.TryGetValue(path,out var a);
            current.TryGetValue(path,out var b);
            bool save=expected.Remove(path);
            if(save && (a==null || b==null || a.sha256==b.sha256))
                throw new InvalidDataException("Planned save not confirmed");
            if(a==b) continue;
            bool backup=path.StartsWith(@"OldVersions\",StringComparison.OrdinalIgnoreCase);
            bool cad=Path.GetExtension(path).ToLowerInvariant() is ".ipt" or ".iam" or ".idw";
            if(path==".ie-pending" || (!save && cad && !backup))
                throw new InvalidDataException("Unexpected CAD or marker change");
            changes.Add(new(path,save?"cad":backup?"backup":"companion",
                a==null?"created":b==null?"removed":a.sha256==b.sha256?"touched":"modified",a?.sha256,b?.sha256));
        }
        if(expected.Count!=0) throw new InvalidDataException("Missing save");
        return changes.ToArray();
    }

    internal static void Write(string root,Effect[] changes)
    {
        using var file=new FileStream(Path.Combine(root,Receipt),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        JsonSerializer.Serialize(file,changes);
    }
}

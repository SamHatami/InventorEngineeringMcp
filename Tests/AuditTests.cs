static class AuditTests
{
    internal static void Run(string root)
    {
        var path=Directory.CreateDirectory(Path.Combine(root,"audit")).FullName;
        void Put(string name,string value)=>File.WriteAllText(Path.Combine(path,name),value);
        static void Reject(Action action)
        {
            try { action(); }
            catch(InvalidDataException) { return; }
            throw new Exception("Invalid output accepted");
        }
        Put("part.ipt","original");
        Put("other.ipt","unchanged");
        Put("state.tank","before");
        var before=OutputAudit.Snapshot(path);
        OutputAudit.Effect[] Compare()=>OutputAudit.Compare(before,OutputAudit.Snapshot(path),["part.ipt"]);
        Reject(()=>Compare());
        Put("part.ipt","new");
        Put("state.tank","after");
        Directory.CreateDirectory(Path.Combine(path,"OldVersions"));
        Put(@"OldVersions\part.0001.ipt","original");
        var changes=Compare();
        if(changes.Length!=3 || !changes.Any(c=>c.kind=="backup" && c.change=="created") ||
            !changes.Any(c=>c.kind=="companion" && c.change=="modified")) throw new Exception("Incorrect effects");
        Put("extra.IAM","new");
        Reject(()=>Compare());
        File.Delete(Path.Combine(path,"extra.IAM"));
        Put("other.ipt","unexpected");
        Reject(()=>Compare());
        File.Delete(Path.Combine(path,"other.ipt"));
        Reject(()=>Compare());
        OutputAudit.Write(path,changes);
        Reject(()=>OutputAudit.Snapshot(path));
        try { OutputAudit.Write(path,changes); }
        catch(IOException) { return; }
        throw new Exception("Replaced receipt");
    }
}

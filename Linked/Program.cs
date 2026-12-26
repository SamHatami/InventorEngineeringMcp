using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Separate operator process. The stdio server has no interop reference.
if(args is not ["--copy-and-save",var host,var directory] || !int.TryParse(host,out var pid))
    throw new ArgumentException("Expected --copy-and-save PID dedicated-local-folder");
var source=new DirectoryInfo(directory);
for(var dir=source;dir!=null;dir=dir.Parent)
    if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ArgumentException("Linked path");
if(source.Parent==null || source.FullName.StartsWith(@"\\") ||
    new DriveInfo(source.Root.FullName).DriveType!=DriveType.Fixed) throw new ArgumentException("Require local storage");
var inputs=source.GetFiles().Where(f=>f.Extension.ToLowerInvariant() is ".ipt" or ".iam" or ".idw").ToArray();
if(inputs.Count(x=>x.Extension.Equals(".iam",StringComparison.OrdinalIgnoreCase))!=1 ||
   inputs.Count(x=>x.Extension.Equals(".idw",StringComparison.OrdinalIgnoreCase))!=1 ||
   !inputs.Any(x=>x.Extension.Equals(".ipt",StringComparison.OrdinalIgnoreCase)) ||
   inputs.Any(x=>x.Attributes.HasFlag(FileAttributes.ReparsePoint)))
    throw new ArgumentException("Expected one IAM, one IDW and local IPT files");
var root=source.CreateSubdirectory("run-"+Guid.NewGuid().ToString("N")).FullName;
var files=inputs.Select(x=>x.CopyTo(Path.Combine(root,x.Name),false).FullName).ToArray();
var job=new LinkedJob(pid,root,files);
Console.Error.WriteLine($"Private copies in {root}");
await LiveBroker.Run(pid,root,false,job.Execute);

sealed class LinkedJob(int pid,string root,string[] files)
{
    sealed record Plan(LiveRequest Input,string Ticket,DateTime Expires,string Signature,Reading Before);
    Plan? pending;
    bool consumed;

    string Fingerprint()
    {
        if(File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint)) throw new Rejected("outside_scope");
        return string.Join("-",files.Select(file=>
        {
            if(File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) throw new Rejected("outside_scope");
            using var stream=File.OpenRead(file);
            return File.GetLastWriteTimeUtc(file).Ticks.ToString()+"-"+Convert.ToHexString(SHA256.HashData(stream));
        }));
    }

    public object Execute(LiveRequest request)
    {
        if(request.Operation=="apply_linked")
        {
            var plan=pending;
            if(plan==null || request.Ticket!=plan.Ticket) throw new Rejected("invalid_ticket");
            pending=null;
            if(plan.Expires<=DateTime.UtcNow) throw new Rejected("expired");
            if(plan.Signature!=Fingerprint()) throw new Rejected("stale");
            consumed=true;
            return Run(plan.Input,plan);
        }
        if(consumed) throw new Rejected("read_only");
        pending=null;
        if(request.Mm is <1 or >100000 || !Regex.IsMatch(request.Parameter,@"\A[A-Za-z][A-Za-z0-9_]{0,63}\z") ||
            !request.File.EndsWith(".ipt",StringComparison.OrdinalIgnoreCase) ||
            !files.Any(x=>Path.GetFileName(x)==request.File)) throw new Rejected("invalid_input");
        var signature=Fingerprint();
        var before=(Reading)Run(request,null);
        if(signature!=Fingerprint()) throw new Rejected("stale");
        if(Math.Abs(before.Mm-request.Mm)<1e-6) throw new Rejected("unchanged");
        pending=new(request,Guid.NewGuid().ToString("N"),DateTime.UtcNow.AddMinutes(2),signature,before);
        return new {request.File,request.Parameter,before,afterMm=request.Mm,pending.Ticket,pending.Expires,
            output=root,saves=new[]{request.File,Path.GetFileName(Model(".iam")),Path.GetFileName(Model(".idw"))}};
    }

    string Model(string extension)=>files.Single(f=>f.EndsWith(extension,StringComparison.OrdinalIgnoreCase));

    object Run(LiveRequest input,Plan? plan)
    {
        object? result=null;
        var worker=new Thread(()=>
        {
            var set=new DocumentSet(pid,files,Path.Combine(root,input.File),Model(".iam"),Model(".idw"),input.Parameter);
            try
            {
                result=plan==null ? set.Preview() : set.Apply(plan.Before,input.Mm,plan.Expires);
            }
            catch(Exception e)
            {
                Console.Error.WriteLine($"Failed during {set.Stage}: {e.GetType().Name} {e.HResult:X8}");
            }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        return result??throw new Rejected(plan==null?"linked_failed":"inspect_before_retry");
    }
}

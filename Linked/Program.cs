using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

// Separate operator process. The stdio server has no interop reference.
bool managed=args is ["--managed" or "--managed-recover",_];
if(managed) args=[args[0]=="--managed"?"--batch":"--recover","0",args[1]];
if(args is not ["--batch" or "--copy-and-save" or "--recover" or "--test-fail-after-part" or "--test-pause-after-part",var host,var directory]
    || !int.TryParse(host,out var pid))
    throw new ArgumentException("Expected --copy-and-save PID dedicated-local-folder or --recover PID incomplete-run");
using var slot=new Mutex(false,@"Global\InventorEngineering.Linked",out bool acquired);
if(!acquired)
{
    Console.Error.WriteLine("Linked worker busy");
    Environment.ExitCode=3;
    return;
}
var supplied=new DirectoryInfo(directory);
bool recover=args[0]=="--recover";
var source=recover ? supplied.Parent??throw new ArgumentException("Expected a run directory") : supplied;
for(var dir=supplied;dir!=null;dir=dir.Parent)
    if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ArgumentException("Linked path");
if(source.Parent==null || source.FullName.StartsWith(@"\\") ||
    new DriveInfo(source.Root.FullName).DriveType!=DriveType.Fixed) throw new ArgumentException("Require local storage");
FileInfo[] Inputs()=>source.GetFiles().Where(f=>f.Extension.ToLowerInvariant() is ".ipt" or ".iam" or ".idw").ToArray();
var inputs=Inputs();
if(inputs.Count(x=>x.Extension.Equals(".iam",StringComparison.OrdinalIgnoreCase))<1 ||
   inputs.Count(x=>x.Extension.Equals(".idw",StringComparison.OrdinalIgnoreCase))!=1 ||
   !inputs.Any(x=>x.Extension.Equals(".ipt",StringComparison.OrdinalIgnoreCase)) ||
   inputs.Any(x=>x.Attributes.HasFlag(FileAttributes.ReparsePoint)))
    throw new ArgumentException("Expected one or more IAMs, one IDW and local IPT files");
if(File.Exists(Path.Combine(source.FullName,".ie-pending")))
    throw new ArgumentException("Incomplete inputs. Use --recover with the incomplete run directory.");
var baseline=Manifest(inputs.Select(f=>f.FullName));
var previous=Path.Combine(supplied.FullName,".ie-pending");
if(recover && (!Regex.IsMatch(supplied.Name,@"\Arun-[a-f0-9]{32}\z") ||
   File.Exists(Path.Combine(supplied.FullName,".ie-verified")) ||
   !File.Exists(previous) || File.GetAttributes(previous).HasFlag(FileAttributes.ReparsePoint) ||
   File.ReadAllText(previous)!=baseline))
    throw new InvalidDataException("Recovery requires an incomplete run and unchanged source set");
LinkedJob Create(bool warm)
{
    for(var dir=source;dir!=null;dir=dir.Parent)
        if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("Linked path");
    if(File.Exists(Path.Combine(source.FullName,".ie-pending")) ||
        Manifest(Inputs().Select(f=>f.FullName))!=baseline) throw new InvalidDataException("Changed source");
    var root=source.CreateSubdirectory("run-"+Guid.NewGuid().ToString("N")).FullName;
    var marker=Path.Combine(root,".ie-pending");
    File.WriteAllText(marker,baseline);
    var files=inputs.Select(x=>x.CopyTo(Path.Combine(root,x.Name),false).FullName).ToArray();
    if(Manifest(files)!=baseline) throw new InvalidDataException("Copy mismatch");
    return new LinkedJob(pid,root,files,args[0]=="--test-fail-after-part",args[0]=="--test-pause-after-part",warm,()=>
    {
        if(Manifest(Inputs().Select(f=>f.FullName))!=baseline || File.ReadAllText(marker)!=baseline)
            throw new InvalidDataException("Source changed during run");
        File.Move(marker,Path.Combine(root,".ie-verified"));
    });
}
using var owner=managed?new ManagedHost():null;
if(owner!=null) pid=owner.Start();
var job=Create(false);
Console.Error.WriteLine($"Private copies in {job.Root}");
string? Next()
{
    if(!job.Verified) return null;
    job=Create(true);
    return job.Root;
}
await LiveBroker.Run(pid,job.Root,false,(r,begin)=>job.Execute(r,begin),args[0]=="--batch"?Next:null,managed);

static string Manifest(IEnumerable<string> paths)
{
    var entries=paths.OrderBy(x=>x,StringComparer.Ordinal).Select(path=>
    {
        if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
        using var stream=File.OpenRead(path);
        return new {name=Path.GetFileName(path),sha256=Convert.ToHexString(SHA256.HashData(stream))};
    });
    return System.Text.Json.JsonSerializer.Serialize(entries);
}

sealed class LinkedJob(int pid,string root,string[] files,bool fault,bool pause,bool warm,Action verify)
{
    sealed record Plan(LiveRequest Input,string Ticket,string EditId,DateTime Expires,OutputAudit.Entry[] Signature,Reading Before);
    Plan? pending;
    bool consumed,initialized=warm;
    public string Root=>root;
    public bool Verified {get; private set;}
    long startupMs;

    OutputAudit.Entry[] Fingerprint()
    {
        try { return OutputAudit.Snapshot(root); }
        catch(Exception) { throw new Rejected("outside_scope"); }
    }

    string[] Saves(LiveRequest request,Reading before)=>
        before.Assemblies.Prepend(request.File).Append(Path.GetFileName(Model(".idw"))).ToArray();

    public object Execute(LiveRequest request,Action<string> begin)
    {
        if(request.Operation=="inspect_project")
        {
            if(consumed || pending!=null) throw new Rejected("read_only");
            var snapshot=Fingerprint();
            var report=Run(request,null);
            if(!snapshot.SequenceEqual(Fingerprint())) throw new Rejected("stale");
            return report;
        }
        if(request.Operation=="apply_linked")
        {
            var plan=pending;
            if(plan==null || request.Ticket!=plan.Ticket) throw new Rejected("invalid_ticket");
            pending=null;
            if(plan.Expires<=DateTime.UtcNow) throw new Rejected("expired");
            if(!plan.Signature.SequenceEqual(Fingerprint())) throw new Rejected("stale");
            consumed=true;
            begin(plan.EditId);
            var result=Run(plan.Input,plan);
            try
            {
                var effects=OutputAudit.Compare(plan.Signature,Fingerprint(),Saves(plan.Input,plan.Before));
                var response=JsonSerializer.SerializeToElement(result).EnumerateObject()
                    .ToDictionary(p=>p.Name,p=>p.Value);
                response.Add("EditId",JsonSerializer.SerializeToElement(plan.EditId));
                response.Add("fileEffects",JsonSerializer.SerializeToElement(effects));
                OutputAudit.Write(root,effects);
                verify();
                Verified=true;
                return response;
            }
            catch(Exception) { throw new Rejected("inspect_before_retry"); }
        }
        if(consumed) throw new Rejected("read_only");
        pending=null;
        if(request.Mm is <1 or >100000 || !Regex.IsMatch(request.Parameter,@"\A[A-Za-z][A-Za-z0-9_]{0,63}\z") ||
            !request.File.EndsWith(".ipt",StringComparison.OrdinalIgnoreCase) ||
            !files.Any(x=>Path.GetFileName(x)==request.File)) throw new Rejected("invalid_input");
        var signature=Fingerprint();
        var before=(Reading)Run(request,null);
        if(!signature.SequenceEqual(Fingerprint())) throw new Rejected("stale");
        if(Math.Abs(before.Mm-request.Mm)<1e-6) throw new Rejected("unchanged");
        pending=new(request,Guid.NewGuid().ToString("N"),Guid.NewGuid().ToString("N"),DateTime.UtcNow.AddMinutes(2),signature,before);
        return new {startupMs,request.File,request.Parameter,before,afterMm=request.Mm,pending.EditId,pending.Ticket,pending.Expires,
            output=root,saves=Saves(request,before)};
    }

    string Model(string extension)=>files.Single(f=>f.EndsWith(extension,StringComparison.OrdinalIgnoreCase));

    object Run(LiveRequest input,Plan? plan)
    {
        object? result=null;
        var worker=new Thread(()=>
        {
            var set=new DocumentSet(pid,files,Path.Combine(root,input.File),Model(".idw"),input.Parameter,fault,pause);
            try
            {
                if(input.Operation=="inspect_project") result=set.InspectProject();
                else if(plan==null)
                {
                    result=set.Preview(!initialized,out startupMs);
                    initialized=true;
                }
                else result=set.Apply(plan.Before,input.Mm,plan.Expires);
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

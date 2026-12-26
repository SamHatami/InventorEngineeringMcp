using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

record LiveRequest(string Operation, string File="", string Parameter="", int Mm=0, string Ticket="");

// The ID comes from the preview. A client confirms only the edit whose ID it holds. It is not an authorization ticket.
record EditOutcome(string EditId,string Operation,string Outcome,DateTime CompletedUtc);

// Linked edits call the supplied action with their edit ID immediately before the attempt.
sealed class LiveBroker(IAutodeskSession session, string root, bool writes, int pid, Func<LiveRequest,Action<string>,object>? linked)
{
    record Snapshot(DateTime Saved,string Expression,double ModelValue);
    record Plan(LiveRequest Request, Snapshot Before, DateTime Expires,string Ticket,string EditId);
    Plan? pending;
    bool uncertain;
    EditOutcome? lastEdit;
    string? attempted;

    public static async Task Run(int pid,string directory,bool writes,Func<LiveRequest,Action<string>,object>? linked=null,Func<string?>? next=null,bool managed=false)
    {
        var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if(!Directory.Exists(root) || root.StartsWith(@"\\") || Path.GetPathRoot(root)==root)
            throw new ArgumentException("Select a dedicated local folder");
        for(var dir=new DirectoryInfo(root);dir!=null;dir=dir.Parent)
            if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ArgumentException("Linked folder");
        using var running=new Mutex(false,LiveTools.RunningName(LiveTools.Pipe));
        using var pipe=new NamedPipeServerStream(LiveTools.Pipe,PipeDirection.InOut,1,
            PipeTransmissionMode.Byte,PipeOptions.CurrentUserOnly|PipeOptions.Asynchronous|PipeOptions.FirstPipeInstance);
        using var session=new AutodeskSession(pid);
        await session.Discover();
        var broker=new LiveBroker(session,root,writes,pid,linked);
        Console.Error.WriteLine($"Ready for PID {pid}, {session.Tools.Count} tools, edits {writes}");
        using var done=new CancellationTokenSource();
        Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;done.Cancel();};
        var gate=new SemaphoreSlim(1,1);
        if(Console.IsInputRedirected || next!=null)
            _=Task.Run(async ()=>
            {
                try
                {
                    while(!done.IsCancellationRequested)
                    {
                        var command=Console.ReadLine();
                        if(command is null or "stop") break;
                        if(command!="next" || next==null) continue;
                        if(!await gate.WaitAsync(0)) { Console.Error.WriteLine("Busy"); continue; }
                        try
                        {
                            session.CheckHost();
                            var path=next();
                            if(path==null) { Console.Error.WriteLine("Not verified"); continue; }
                            broker=new LiveBroker(session,path,false,pid,linked){lastEdit=broker.lastEdit};
                            Console.Error.WriteLine($"Private copies in {path}");
                        }
                        finally { gate.Release(); }
                    }
                }
                catch(Exception) { Console.Error.WriteLine("Session advance refused"); }
                finally { done.Cancel(); }
            });
        while(!done.IsCancellationRequested)
        {
            using var idle=CancellationTokenSource.CreateLinkedTokenSource(done.Token);
            if(managed) idle.CancelAfter(TimeSpan.FromMinutes(10));
            try { await pipe.WaitForConnectionAsync(idle.Token); } catch(OperationCanceledException) { break; }
            bool stop=false;
            try
            {
                using var input=new StreamReader(pipe,leaveOpen:true);
                using var output=new StreamWriter(pipe,leaveOpen:true){AutoFlush=true};
                var line=await input.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(4));
                if(line is null) continue;
                var request=JsonSerializer.Deserialize<LiveRequest>(line)!;
                string result;
                await gate.WaitAsync();
                try { (result,stop)=await broker.Handle(request); }
                finally { gate.Release(); }
                await output.WriteLineAsync(result).WaitAsync(TimeSpan.FromSeconds(5));
                await input.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch(Exception e) when(e is IOException or TimeoutException or JsonException) {}
            finally { pipe.Disconnect(); }
            if(stop) { if(managed) throw new InvalidOperationException("Lost managed session"); break; }
        }
    }

    internal async Task<(string Result,bool Stop)> Handle(LiveRequest request)
    {
        string result,outcome="ok";
        bool stop=false;
        attempted=null;
        try
        {
            var value=await Execute(request);
            result=JsonSerializer.Serialize(new {ok=true,build=AutodeskSession.Build,value});
        }
        catch(Rejected e) { result=Error(outcome=uncertain?"inspect_before_retry":e.Message); }
        catch(Exception) { stop=true; result=Error(outcome=uncertain?"inspect_before_retry":"session_lost"); }
        // A refused request never started an edit, so the earlier outcome and its time stand.
        if(attempted!=null) lastEdit=new(attempted,request.Operation,outcome,DateTime.UtcNow);
        return (result,stop);
    }

    static string Error(string error)=>JsonSerializer.Serialize(new {ok=false,error,build=AutodeskSession.Build});

    async Task<JsonArray> Pages(string name,string field,object? document=null)
    {
        var items=new JsonArray();
        for(int pageNumber=1;pageNumber<=100;pageNumber++)
        {
            var page=await session.Call(name,document==null ? new {visibleOnly=false,pageNumber} :
                (object)new {document,onlyNonDefaultStates=false,includeSubcomponents=true,pageNumber});
            var info=page["pagination"]!;
            if((int?)info["pageNumber"]!=pageNumber) throw new Rejected("incomplete");
            foreach(var item in page["data"]![field]!.AsArray()) items.Add(item!.DeepClone());
            if((bool?)info["hasNextPage"]==false)
            {
                if((int?)info["totalCount"]!=items.Count) throw new Rejected("incomplete");
                return items;
            }
        }
        throw new Rejected("incomplete");
    }

    async Task<object> Execute(LiveRequest r)
    {
        session.CheckHost();
        if(r.Operation=="status") return new {pid,linkedCopies=linked!=null,linkedFiles=linked==null?null:Directory.GetFiles(root).Select(Path.GetFileName).ToArray(), tools=session.Tools, writes=writes&&!uncertain,lastEdit,
            files=(await Pages("get_all_open_documents","documents")).Select(x=>(string?)x!["fullFileName"])
                .Where(x=>x!=null && string.Equals(Path.GetDirectoryName(x),root,StringComparison.OrdinalIgnoreCase))
                .Select(x=>Path.GetFileName(x)).ToArray()};
        if(r.Operation is "inspect_project" or "preview_linked" or "apply_linked")
            return linked?.Invoke(r,id=>attempted=id) ?? throw new Rejected("read_only");
        if(uncertain && r.Operation is "apply" or "preview") throw new Rejected("inspect_before_retry");
        if(r.Operation=="apply")
        {
            var plan=pending;
            if(plan==null || plan.Ticket!=r.Ticket) throw new Rejected("invalid_ticket");
            pending=null;
            if(plan.Expires<=DateTime.UtcNow) throw new Rejected("expired");
            r=plan.Request;
            var target=await Open(r.File,true);
            if(await Read(target,r.Parameter)!=plan.Before || plan.Expires<=DateTime.UtcNow)
                throw new Rejected("stale");
            uncertain=true;
            attempted=plan.EditId;
            var document=new {filePathOrName=target};
            await session.Call("edit_parameter",new {document,parameterName=r.Parameter,expression=$"{r.Mm} mm"});
            var update=await session.Call("update_document",new {document,suppressErrors=false});
            if((bool?)update["data"]!=true) throw new Rejected("update_failed");
            await Open(r.File,true,true);
            var after=await Read(target,r.Parameter);
            if(Math.Abs(after.ModelValue*10-r.Mm)>1e-7) throw new Rejected("mismatch");
            uncertain=false;
            return new {plan.EditId,r.File,r.Parameter,before=plan.Before.Expression,after=after.Expression,verified=true,saved=false};
        }
        if(r.Operation is not ("inspect" or "preview")) throw new Rejected("unsupported");
        var path=await Open(r.File,r.Operation=="preview");
        if(r.Operation=="inspect")
        {
            var document=new {filePathOrName=path};
            var info=(await session.Call("get_document_info",new {document}))["data"]!;
            Match(info,path);
            var components=(string?)info["documentType"]=="kAssemblyDocumentObject" ?
                await Pages("get_component_states","components",document) : null;
            return new {info,components};
        }
        if(r.Mm is <1 or >100000 || !Regex.IsMatch(r.Parameter,@"\A[A-Za-z][A-Za-z0-9_]{0,63}\z"))
            throw new Rejected("invalid_input");
        var before=await Read(path,r.Parameter);
        if(Math.Abs(before.ModelValue*10-r.Mm)<1e-7) throw new Rejected("unchanged");
        pending=new(r,before,DateTime.UtcNow.AddMinutes(2),Guid.NewGuid().ToString("N"),Guid.NewGuid().ToString("N"));
        return new {r.File,r.Parameter,before=before.Expression,after=$"{r.Mm} mm",
            pending.EditId,pending.Ticket,pending.Expires,save=false,update=true};
    }

    static void Match(JsonNode info,string path)
    {
        if(!string.Equals((string?)info["fullFileName"],path,StringComparison.OrdinalIgnoreCase))
            throw new Rejected("wrong_document");
    }

    async Task<string> Open(string file,bool edit,bool dirty=false)
    {
        if(edit && (!writes || (uncertain && !dirty))) throw new Rejected("read_only");
        if(string.IsNullOrWhiteSpace(file) || Path.GetFileName(file)!=file ||
            file.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            Path.GetExtension(file).ToLowerInvariant() is not (".ipt" or ".iam" or ".idw"))
            throw new Rejected("invalid_input");
        var path=Path.Combine(root,file);
        if(!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new Rejected("outside_scope");
        var docs=await Pages("get_all_open_documents","documents");
        var hits=docs.Where(x=>string.Equals((string?)x!["fullFileName"],path,StringComparison.OrdinalIgnoreCase)).ToList();
        if(hits.Count!=1) throw new Rejected("not_open");
        Match(hits[0]!,path);
        if(!edit) return path;
        var info=hits[0]!;

        var props=info["properties"]!;
        if(docs.Count!=1 || (string?)info["documentSubType"]!="StandardPart" ||
           (bool?)info["isActive"]!=true || (bool?)info["isReadOnly"]!=false ||
           (bool?)info["isDirty"]!=dirty || (bool?)info["isUpToDate"]!=true ||
           info["referencedDocuments"]?.AsArray().Count!=0 || (bool?)props["IsPart"]!=true ||
           new[]{"IsiPartMember","IsiPartFactory","IsContentMember","IsModelStateMember","IsModelStateFactory"}
              .Any(k=>(bool?)props[k]!=false)) throw new Rejected("unsafe_part");
        var reps=(await session.Call("get_representations",new {document=new {filePathOrName=path}}))["data"]!;
        var states=reps["modelStates"]!.AsArray();
        if(states.Count!=1 || (bool?)states[0]!["isActive"]!=true ||
            (string?)states[0]!["modelStateType"]!="kMasterModelStateType") throw new Rejected("unsafe_part");
        return path;
    }

    async Task<Snapshot> Read(string path,string paramName)
    {
        var list=(await session.Call("get_document_parameters",new {document=new {filePathOrName=path},paramName}))["data"]!.AsArray();
        if(list.Count!=1) throw new Rejected("unsafe_parameter");
        var p=list[0]!;
        var expr=(string?)p["expression"]??"";
        if((string?)p["name"]!=paramName || (string?)p["parameterType"]!="kUserParameter" ||
            (string?)p["units"]!="mm" || (string?)p["healthStatus"]!="kUpToDateHealth" ||
            (string?)p["modelValueType"]!="kNominalValue" || !Regex.IsMatch(expr,@"\A\d+([.,]\d+)? *mm\z"))
            throw new Rejected("unsafe_parameter");
        return new(File.GetLastWriteTimeUtc(path),expr,(double)p["modelValue"]!);
    }
}

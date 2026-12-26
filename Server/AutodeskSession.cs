using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

interface IAutodeskSession
{
    SortedSet<string> Tools { get; }
    void CheckHost();
    Task<JsonNode> Call(string name,object arguments);
}

// Only the operator's broker process starts the Autodesk adapter.
sealed class AutodeskSession : IAutodeskSession, IDisposable
{
    const string Bin = @"C:\Program Files\Autodesk\Inventor 2027\Bin\";
    internal const string Build = "31.20.33400.0";
    readonly Process host;
    readonly Process adapter;
    readonly StreamReader reader;
    int id;
    public SortedSet<string> Tools { get; } = new(StringComparer.Ordinal);

    public AutodeskSession(int pid)
    {
        host = Process.GetProcessById(pid);
        CheckHost();
        var exe = Bin + @"AutodeskAssistant\InvMcpStdio.exe";
        adapter = Process.Start(new ProcessStartInfo(exe, "/Inventor")
        {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
            StandardInputEncoding=new UTF8Encoding(false), RedirectStandardOutput=true,
            RedirectStandardError=true
        })!;
        adapter.BeginErrorReadLine();
        // Preserve the bytes until we know if the frame is catalogue metadata.
        reader = new StreamReader(adapter.StandardOutput.BaseStream, Encoding.Latin1, false);
    }

    public void CheckHost()
    {
        if (host.HasExited || Process.GetProcessesByName("Inventor").Length != 1 ||
            !string.Equals(host.MainModule?.FileName, Bin+"Inventor.exe",StringComparison.OrdinalIgnoreCase) ||
            !host.MainModule!.FileVersionInfo.FileVersion!.StartsWith("31.20.33400",StringComparison.Ordinal))
            throw new InvalidOperationException("Expected one Inventor 2027.2 process at the specified PID");
    }

    async Task<JsonNode> Rpc(string method, object parameters)
    {
        CheckHost();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var request = new {jsonrpc="2.0", id=++id, method, @params=parameters};
        await adapter.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request).AsMemory(),limit.Token);
        while(true)
        {
            var line = await reader.ReadLineAsync(limit.Token) ?? throw new EndOfStreamException();
            var bytes = Encoding.Latin1.GetBytes(line);
            JsonNode frame;
            try { frame=JsonNode.Parse(bytes)!; }
            catch(JsonException) when(method=="tools/list")
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                frame=JsonNode.Parse(Encoding.GetEncoding(1252).GetString(bytes))!;
            }
            if(frame["id"] is null) continue;
            if(frame["id"]!.GetValue<int>()!=id) throw new IOException();
            return frame["result"] ?? throw new Rejected("protocol_error");
        }
    }

    public async Task Discover()
    {
        var hello=await Rpc("initialize",new {protocolVersion="2025-06-18",capabilities=new {},
            clientInfo=new {name="InventorEngineering", version=typeof(AutodeskSession).Assembly.GetName().Version!.ToString(3)}});
        if((string?)hello["serverInfo"]?["name"]!="autodesk-inventor" ||
            (string?)hello["serverInfo"]?["version"]!=Build || (string?)hello["protocolVersion"]!="2025-06-18")
            throw new InvalidOperationException("Unsupported Autodesk server");
        await adapter.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}""");
        string? cursor=null;
        do
        {
            var page=await Rpc("tools/list",cursor==null ? new {} : (object)new {cursor});
            foreach(var tool in page["tools"]!.AsArray())
                if(!Tools.Add((string)tool!["name"]!)) throw new InvalidDataException();
            cursor=(string?)page["nextCursor"];
        } while(!string.IsNullOrEmpty(cursor));
    }

    public async Task<JsonNode> Call(string name,object arguments)
    {
        if(name is not ("get_all_open_documents" or "get_document_info" or "get_component_states"
            or "get_document_parameters" or "edit_parameter" or "update_document" or "get_representations")
            || !Tools.Contains(name)) throw new Rejected("unsupported");
        var result=await Rpc("tools/call",new {name,arguments});
        if((bool?)result["isError"]==true || result["content"]?.AsArray().Count!=1)
            throw new Rejected("adapter_error");
        var body=JsonNode.Parse((string)result["content"]![0]!["text"]!)!;
        if ((bool?)body["success"]!=true || (int?)(body["data"] as JsonObject)?["failureCount"]>0 || (int?)body["failureCount"]>0)
            throw new Rejected("native_failure");
        return body;
    }

    public void Dispose()
    {
        if(!adapter.HasExited)
        {
            adapter.StandardInput.Close();
            if(!adapter.WaitForExit(3000)) adapter.Kill();
        }
        reader.Dispose();
        adapter.Dispose();
        host.Dispose();
    }
}

sealed class Rejected(string code) : Exception(code);

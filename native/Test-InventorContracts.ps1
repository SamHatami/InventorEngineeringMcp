# Run in a fresh Windows pwsh -STA under the site's native job/ licence coordinator.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet(2026,2027)][int]$Year,
    [Parameter(Mandatory)][string]$Scratch,
    [switch]$CompileOnly
)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $env:ProgramFiles "Autodesk/Inventor $Year/Bin"
$interop = Join-Path $bin 'Public Assemblies/Autodesk.Inventor.Interop.dll'
Add-Type -Path $interop
Add-Type -ReferencedAssemblies $interop,System.Console,mscorlib,System.Runtime.InteropServices -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using Inventor;

public static class InventorContracts
{
    [DllImport("oleaut32.dll")]
    static extern int GetActiveObject(ref Guid id, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] out object app);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);

    public static Application Find(Guid id, int expected)
    {
        if (GetActiveObject(ref id, IntPtr.Zero, out var obj) != 0) return null;
        var app = (Application)obj;
        GetWindowThreadProcessId((IntPtr)app.MainFrameHWND, out var pid);
        return pid == expected ? app : null;
    }

    public static void Run(object instance, string root)
    {
        var app = (Application)instance;
        var version = app.SoftwareVersion;
        Console.WriteLine($"host={version.DisplayVersion} build={version.BuildIdentifier}");
        var silent = app.SilentOperation;
        try
        {
            app.SilentOperation = true;
            Console.WriteLine("start assembly");
            Assembly(app, root);
            Console.WriteLine("start drawing");
            Drawing(app, root);
            Console.WriteLine("start part");
            Part(app, root);
            Console.WriteLine("observations complete");
        }
        finally { app.SilentOperation = silent; }
    }

    static string Template(Application app, string ext)
    {
        var year = app.SoftwareVersion.Major + 1996;
        var file = System.IO.Path.Combine(System.Environment.GetEnvironmentVariable("PUBLIC"),
            $@"Documents\Autodesk\Inventor {year}\Templates\en-US\Standard.{ext}");
        return System.IO.File.Exists(file) ? file : "";
    }

    static void Part(Application app, string root)
    {
        var part = (PartDocument)app.Documents.Add(DocumentTypeEnum.kPartDocumentObject, Template(app,"ipt"), false);
        Console.WriteLine("part created");
        var parameters = part.ComponentDefinition.Parameters.UserParameters;
        parameters.AddByExpression("WidthProbe", "25 mm", "mm");
        var length = parameters.AddByExpression("DoubleProbe", "WidthProbe * 2", "mm");
        Console.WriteLine($"formula={length.Expression} database={length.Value}");
        length.Value = 7.5;
        Console.WriteLine($"assigned={length.Expression} database={length.Value}");
        var path = root + @"\part.ipt";
        part.SaveAs(path, false);
        var before = part.Dirty;
        var graphics = part.ComponentDefinition.ClientGraphicsCollection.AddNonTransacting("ContractProbe");
        var data = part.GraphicsDataSetsCollection.AddNonTransacting("ContractProbe");
        graphics.AddNode(1);
        Console.WriteLine($"overlay.before={before} added={part.Dirty}");
        graphics.Delete();
        data.Delete();
        Console.WriteLine($"overlay.deleted={part.Dirty}");
        part.Close(true);
        var hidden = app.Documents.Open(path, false);
        var count = app.Documents.Count;
        hidden.ReleaseReference();
        Console.WriteLine($"release.before={count} after={app.Documents.Count}");
    }

    static void Assembly(Application app, string root)
    {
        var doc = (AssemblyDocument)app.Documents.Add(DocumentTypeEnum.kAssemblyDocumentObject, Template(app,"iam"), false);
        Console.WriteLine("assembly created");
        var path = root + @"\probe.source.iam";
        var tx = app.TransactionManager.StartTransaction((_Document)doc, "Probe");
        var p = doc.ComponentDefinition.Parameters.UserParameters;
        var before = p.Count;
        p.AddByExpression("RollbackProbe", "12 mm", "mm");
        try { doc.SaveAs(path, true); }
        finally { tx.Abort(); }
        Console.WriteLine($"abort.before={before} after={p.Count} copyExists={System.IO.File.Exists(path)}");
        if (!System.IO.File.Exists(path)) doc.SaveAs(path, true);
        p.AddByExpression("OverwriteProbe", "33 mm", "mm");
        try { doc.SaveAs(path, true); Console.WriteLine("copy.second=accepted"); }
        catch (COMException ex) { Console.WriteLine($"copy.second=0x{ex.HResult:X}"); }
        doc.Close(true);
        var saved = (AssemblyDocument)app.Documents.Open(path, false);
        foreach (UserParameter item in saved.ComponentDefinition.Parameters.UserParameters)
            Console.WriteLine($"copy.persisted={item.Name}");
        saved.Close(true);
    }

    static void Drawing(Application app, string root)
    {
        var doc = (DrawingDocument)app.Documents.Add(DocumentTypeEnum.kDrawingDocumentObject, Template(app,"idw"), false);
        Console.WriteLine("drawing created");
        var path = root + @"\probe.idw";
        doc.SaveAs(path, false);
        var sheet = doc.Sheets[1];
        sheet.Name = "ManualProbe";
        var dirty = doc.Dirty;
        var tx = app.TransactionManager.StartTransaction((_Document)doc, "Simulate failed regeneration");
        sheet.Name = "PartialProbe";
        tx.Abort();
        Console.WriteLine($"drawing.manualDirty={dirty} rollback={doc.Sheets[1].Name} dirtyAfterAbort={doc.Dirty}");
        doc.Sheets.Add().Name = "PartialProbe";
        doc.Save2(false);
        doc.Close(true);
        var reopened = (DrawingDocument)app.Documents.Open(path, false);
        Console.WriteLine($"drawing.reopened={reopened.Sheets[1].Name},{reopened.Sheets[2].Name}");
        reopened.Close(true);
    }
}
'@
if ($CompileOnly) { return }
if ([Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') { throw 'Requires -STA' }
if (Get-Process Inventor -ErrorAction SilentlyContinue) { throw 'Inventor already open' }
$dir = New-Item -ItemType Directory -Path (Join-Path $Scratch ([guid]::NewGuid().ToString('N')))
Write-Output "fixture=$($dir.FullName)"
$clsid = [type]::GetTypeFromProgID('Inventor.Application', $true).GUID
$owned = Start-Process -FilePath (Join-Path $bin 'Inventor.exe') -WindowStyle Hidden -PassThru
$app = $null
try {
    $limit = [datetime]::UtcNow.AddSeconds(150)
    do {
        if ($owned.HasExited) { throw 'Private host exited during startup' }
        Start-Sleep -Milliseconds 500
        try {
            $app = [InventorContracts]::Find($clsid, $owned.Id)
            if ($app) {
                $app.SilentOperation = $true
                if ($app.Ready) { break }
            }
        } catch { Write-Verbose $_ }
    } until ([datetime]::UtcNow -gt $limit)
    if (!$app -or !$app.Ready -or $app.SoftwareVersion.Major -ne ($Year - 1996)) { throw 'Host unavailable or wrong version' }
    $app.Visible = $false
    [InventorContracts]::Run($app, $dir.FullName)
}
finally {
    if ($app -and !$owned.HasExited) { $app.Quit() }
    if (!$owned.WaitForExit(30000)) { throw "Private host still running PID $($owned.Id)" }
}

using System.Diagnostics;
using System.Runtime.InteropServices;
using Inventor;

// Only the standalone operator may launch Inventor. No COM reference crosses the STA.
sealed class ManagedHost : IDisposable
{
    const string Exe=@"C:\Program Files\Autodesk\Inventor 2027\Bin\Inventor.exe";
    readonly Process process;
    [DllImport("oleaut32.dll",PreserveSig=false)]
    static extern void GetActiveObject(ref Guid id,IntPtr reserved,[MarshalAs(UnmanagedType.IUnknown)] out object value);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle,out uint processId);

    public ManagedHost()
    {
        if(Process.GetProcessesByName("Inventor").Length!=0)
            throw new InvalidOperationException("Managed startup requires an empty workstation");
        if(FileVersionInfo.GetVersionInfo(Exe).FileVersion?.StartsWith("31.20.33400.",StringComparison.Ordinal)!=true)
            throw new InvalidOperationException("Unsupported Inventor build");
        process=Process.Start(new ProcessStartInfo(Exe)
            {UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden})??throw new InvalidOperationException();
    }

    public int Start()
    {
        CheckSession(false);
        return process.Id;
    }

    void CheckSession(bool closing)
    {
        Exception? error=null;
        var thread=new Thread(()=>
        {
            try
            {
                var id=Type.GetTypeFromProgID("Inventor.Application",true)!.GUID;
                var clock=Stopwatch.StartNew();
                while(clock.Elapsed<TimeSpan.FromSeconds(closing?15:100))
                {
                    if(process.HasExited || !StringComparer.OrdinalIgnoreCase.Equals(process.MainModule?.FileName,Exe))
                        throw new InvalidOperationException("Lost owned host");
                    Application app;
                    try
                    {
                        GetActiveObject(ref id,IntPtr.Zero,out var value);
                        app=(Application)value;
                        GetWindowThreadProcessId((IntPtr)app.MainFrameHWND,out var actual);
                        if(actual!=process.Id || !app.Ready) { Thread.Sleep(250); continue; }
                        if(app.Documents.Count!=0) throw new InvalidOperationException("Host has open documents");
                    }
                    catch(COMException) { Thread.Sleep(250); continue; }
                    if(closing) app.Quit();
                    else if(Process.GetProcessesByName("Inventor").Length!=1)
                        throw new InvalidOperationException("Competing Inventor host");
                    return;
                }
                throw new TimeoutException("Cannot verify owned Inventor session");
            }
            catch(Exception e) { error=e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if(error!=null) throw new InvalidOperationException($"Inspect managed PID {process.Id}",error);
    }

    public void Dispose()
    {
        using(process)
        {
            if(process.HasExited) throw new InvalidOperationException("Unexpected Inventor exit");
            CheckSession(true);
            if(!process.WaitForExit(90000) || process.ExitCode!=0)
                throw new InvalidOperationException($"Check managed Inventor shutdown for PID {process.Id}");
            Console.Error.WriteLine("Managed Inventor exited cleanly");
        }
    }
}

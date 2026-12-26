using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Inventor;

static class Bench
{
    [DllImport("oleaut32.dll",PreserveSig=false)]
    static extern void GetActiveObject(ref Guid id,IntPtr reserved,[MarshalAs(UnmanagedType.IUnknown)] out object value);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle,out uint processId);

    static void Check(bool ok)
    {
        if(!ok) throw new InvalidDataException("Fixture verification failed");
    }

    [STAThread]
    static void Main(string[] args)
    {
        if(args is not ["--private"]) throw new ArgumentException("Exclusive worker only");
        using var owner=new ManagedHost();
        int pid=owner.Start();
        var id=Type.GetTypeFromProgID("Inventor.Application",true)!.GUID;
        GetActiveObject(ref id,IntPtr.Zero,out var value);
        var app=(Application)value;
        GetWindowThreadProcessId((IntPtr)app.MainFrameHWND,out var actual);
        Check(actual==pid && app.Ready && app.Documents.Count==0);
        var trials=new List<object>();
        foreach(int size in new[]{1,2,4,8,12,16,24,32,48,64})
        {
            var d=(PartDocument)app.Documents.Add(DocumentTypeEnum.kPartDocumentObject,"",true);
            try
            {
                var users=d.ComponentDefinition.Parameters.UserParameters;
                var props=d.PropertySets["{D5CDD505-2E9C-101B-9397-08002B2CF9AE}"];
                var units=d.UnitsOfMeasure;
                Check(users.Count==0 && props.Count==0);
                var names=Enumerable.Range(1,size).Select(i=>"TrialLength_"+i).ToArray();
                var expected=Enumerable.Range(1,size).Select(i=>i/10.0).ToArray();
                for(int i=0;i<size;i++)
                {
                    users.AddByExpression(names[i],$"{i+1} mm","mm");
                    props.Add(expected[i],names[i]);
                }
                Check(d.Update2(false));
                void Verify(double[] result,double offset=0)
                {
                    Check(result.Length==size && result.Select((v,i)=>Math.Abs(v-expected[i]-offset)<1e-8).All(v=>v));
                }
                void Pair(string operation,Func<double[]> baseline,Func<double[]> candidate)
                {
                    double[] a=new double[5],b=new double[5];
                    double Time(Func<double[]> read)
                    {
                        var timer=Stopwatch.StartNew();
                        var result=read();
                        timer.Stop();
                        Verify(result);
                        return timer.Elapsed.TotalMilliseconds;
                    }
                    Time(baseline); Time(candidate);
                    for(int i=0;i<5;i++)
                    {
                        if(i%2==0){a[i]=Time(baseline);b[i]=Time(candidate);}
                        else {b[i]=Time(candidate);a[i]=Time(baseline);}
                    }
                    trials.Add(new {operation,size,baselineMs=a,candidateMs=b});
                }
                double[] Named()=>names.Select(n=>(double)users[n].Value).ToArray();
                Pair("parameter collection",()=>names.Select(n=>(double)d.ComponentDefinition.Parameters.UserParameters[n].Value).ToArray(),Named);
                Pair("parameter lookup",Named,()=>Enumerable.Range(1,size).Select(i=>(double)users[i].Value).ToArray());
                Pair("numeric units",()=>Enumerable.Range(1,size).Select(i=>(double)units.GetValueFromExpression($"{i} mm","mm")).ToArray(),
                    ()=>Enumerable.Range(1,size).Select(i=>units.ConvertUnits(i,"mm","cm")).ToArray());
                Pair("custom properties",()=>names.Select(n=>(double)props[n].Value).ToArray(),()=>
                {
                    int[] ids=[]; string[] keys=[]; object[] values=[];
                    props.GetPropertyInfo(out ids,out keys,out values);
                    Check(keys.Length==size && values.Length==size);
                    var byName=keys.Zip(values).ToDictionary(p=>p.First,p=>(double)p.Second);
                    return names.Select(n=>byName[n]).ToArray();
                });
                double[] Update(bool each)
                {
                    var t=app.TransactionManager.StartTransaction((_Document)d,"Private trial");
                    try
                    {
                        foreach(string name in names)
                        {
                            users[name].Value=(double)users[name].Value+1;
                            if(each) Check(d.Update2(false));
                        }
                        if(!each)Check(d.Update2(false));
                        Verify(Named(),1);
                    }
                    finally {t.Abort();}
                    return Named();
                }
                Pair("independent parameter updates",()=>Update(true),()=>Update(false));
                Console.Error.WriteLine($"Verified size {size}");
            }
            finally {d.Close(true);}
            Check(app.Documents.Count==0);
        }
        Console.WriteLine(JsonSerializer.Serialize(new {build="31.20.33400.0",trials}));
    }
}

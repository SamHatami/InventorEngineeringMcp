using Inventor;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Path=System.IO.Path;

record Projection(int Curves,string Endpoints,double WidthCm,double HeightCm,bool Assembly);
record Reading(double Mm,double PartCm3,double AssemblyCm3,Projection[] Views)
{
    internal static bool Near(double a,double b)=>Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Abs(a));
    internal bool Same(Reading b)=>Near(Mm,b.Mm) && Near(PartCm3,b.PartCm3) &&
        Near(AssemblyCm3,b.AssemblyCm3) && Views.SequenceEqual(b.Views);
}

sealed class DocumentSet(int pid,string[] files,string target,string assembly,string drawing,string parameter)
{
    [DllImport("oleaut32.dll",PreserveSig=false)]
    static extern void GetActiveObject(ref Guid clsid,IntPtr reserved,[MarshalAs(UnmanagedType.IUnknown)] out object value);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle,out uint processId);

    Application app=null!;
    DrawingDocument sheet=null!;
    AssemblyDocument model=null!;
    PartDocument part=null!;
    Parameter length=null!;
    Document[] docs=[];
    public string Stage {get;private set;}="attach";

    static void Check(bool valid)
    {
        if(!valid) throw new InvalidDataException();
    }

    void Attach()
    {
        var id=Type.GetTypeFromProgID("Inventor.Application",true)!.GUID;
        GetActiveObject(ref id,IntPtr.Zero,out var value);
        app=(Application)value;
        GetWindowThreadProcessId((IntPtr)app.MainFrameHWND,out var actual);
        Check(actual==pid && app.Ready && app.Documents.Count==0);
    }

    T Open<T>(Func<T> body)
    {
        Stage="open drawing";
        Check(app.Documents.Count==0);
        bool silent=app.SilentOperation;
        Document? opened=null;
        try
        {
            app.SilentOperation=true;
            opened=app.Documents.Open(drawing,true);
            sheet=(DrawingDocument)opened;
            Stage="check dependency closure";
            docs=app.Documents.Cast<Document>().ToArray();
            Check(docs.Length==files.Length && files.All(f=>docs.Count(d=>SamePath(d.FullFileName,f))==1));
            Check(SamePath(opened.FullFileName,drawing) && !sheet.DrawingSettings.DeferUpdates);
            foreach(var doc in docs)
            {
                foreach(DocumentDescriptor reference in doc.ReferencedDocumentDescriptors)
                    Check(!reference.ReferenceMissing && !reference.ReferenceSuppressed && !reference.ReferenceDisabled &&
                        !reference.ReferenceInternalNameDifferent &&
                        files.Any(f=>SamePath(f,((Document)reference.ReferencedDocument).FullFileName)));
            }
            model=(AssemblyDocument)docs.Single(d=>SamePath(d.FullFileName,assembly));
            part=(PartDocument)docs.Single(d=>SamePath(d.FullFileName,target));
            Check(model.ReferencedDocuments.Cast<Document>().Any(d=>SamePath(d.FullFileName,target)));
            Stage="model state";
            var def=part.ComponentDefinition;
            Check(def.ModelStates.Count==1 && model.ComponentDefinition.ModelStates.Count==1 &&
                !def.IsiPartFactory && !def.IsiPartMember && !def.IsContentMember && part.ReferencedDocuments.Count==0);
            Stage="length";
            length=def.Parameters[parameter];
            Stage="parameter type";
            Check(length.ParameterType==ParameterTypeEnum.kModelParameter);
            Stage="parameter use";
            Check(length.Name==parameter && length.InUse);
            Stage="parameter units";
            var literal=Regex.Match(length.Expression,@"\A(\d+(?:[.,]\d+)?) *(mm|cm)\z");
            Check(literal.Success);
            var value=double.Parse(literal.Groups[1].Value.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture);
            Check(Reading.Near(length.ModelValue,value/(literal.Groups[2].Value=="mm"?10:1)));
            Stage="parameter health";
            Check(length.HealthStatus==HealthStatusEnum.kUpToDateHealth);
            Stage="check clean state";
            Check(docs.All(d=>!d.Dirty && !d.RequiresUpdate));
            return body();
        }
        finally
        {
            try
            {
                if(opened!=null) opened.Close(true);
                Check(app.Documents.Count==0);
            }
            finally { app.SilentOperation=silent; }
        }
    }

    static bool SamePath(string x,string y)=>StringComparer.OrdinalIgnoreCase.Equals(x,y);

    public Reading Preview()
    {
        Attach();
        return Open(Measure);
    }

    public object Apply(Reading baseline,int mm,DateTime expires)
    {
        Attach();
        var changed=Open(()=>
        {
            var current=Measure();
            Stage="preflight";
            Check(baseline.Same(current) && DateTime.UtcNow<expires && docs.All(d=>!d.Dirty));
            Check(part.IsModifiable && model.IsModifiable && sheet.IsModifiable);
            Stage="edit";
            length.Expression=$"{mm} mm";
            Stage="part update";
            Check(part.Update2(false));
            Stage="assembly update";
            Check(model.Update2(false));
            Stage="drawing update";
            Check(sheet.Update2(false));
            var after=Measure();
            Stage="geometry comparison";
            Check(Reading.Near(after.Mm,mm) && !Reading.Near(current.PartCm3,after.PartCm3) &&
                !Reading.Near(current.AssemblyCm3,after.AssemblyCm3));
            Stage="drawing comparison";
            Check(current.Views.Length==after.Views.Length &&
                current.Views.Zip(after.Views).Any(pair=>pair.First.Assembly && pair.Second.Assembly &&
                    pair.First!=pair.Second));
            Stage="save scope";
            Check(docs.All(d=>!d.Dirty || SamePath(d.FullFileName,target) ||
                SamePath(d.FullFileName,assembly) || SamePath(d.FullFileName,drawing)));
            Check(!docs.Any(d=>!files.Any(f=>SamePath(f,d.FullFileName))) && app.Documents.Count==files.Length);
            Stage="save part";
            part.Save2(false);
            Stage="save assembly";
            Check(model.Update2(false));
            model.Save2(false);
            Stage="save drawing";
            Check(sheet.Update2(false));
            WaitForViews();
            sheet.Save2(false);
            Stage="saved state";
            Check(docs.All(d=>!d.Dirty && !d.RequiresUpdate));
            return after;
        });
        var reopened=Open(Measure);
        Stage="reopen comparison";
        Check(changed.Same(reopened));
        return new {verified=true,saved=true,reopened=true,output=Path.GetDirectoryName(drawing),
            before=baseline,after=reopened};
    }

    DrawingView[] WaitForViews()
    {
        var views=sheet.Sheets.Cast<Sheet>().SelectMany(s=>s.DrawingViews.Cast<DrawingView>()).ToArray();
        Check(views.Length>0);
        for(int i=0;i<150;i++)
        {
            if(views.All(v=>v.IsUpdateComplete && v.UpToDate)) return views;
            Thread.Sleep(100);
        }
        throw new TimeoutException();
    }

    Reading Measure()
    {
        Stage="view health";
        var views=WaitForViews();
        Stage="health";
        Check(docs.All(d=>!d.RequiresUpdate) && length.HealthStatus==HealthStatusEnum.kUpToDateHealth &&
            part.ComponentDefinition.Features.Cast<PartFeature>().All(f=>f.HealthStatus==HealthStatusEnum.kUpToDateHealth));
        Stage="assembly constraints";
        Check(model.ComponentDefinition.Constraints.Cast<AssemblyConstraint>()
            .All(c=>c.HealthStatus==HealthStatusEnum.kUpToDateHealth));
        Stage="solid volumes";
        double a=part.ComponentDefinition.MassProperties.Volume;
        double b=model.ComponentDefinition.MassProperties.Volume;
        Check(a>0 && b>0 && double.IsFinite(a) && double.IsFinite(b));
        Stage="projection";
        var results=views.Select(View).ToArray();
        Check(results.Any(v=>v.Assembly));
        return new(length.ModelValue*10,a,b,results);
    }

    Projection View(DrawingView view)
    {
        var path=((Document)view.ReferencedDocumentDescriptor.ReferencedDocument).FullFileName;
        Check(SamePath(path,assembly) || SamePath(path,target));
        List<string> points=[];
        var curves=view.DrawingCurves[Type.Missing];
        Check(curves.Count>0);
        foreach(DrawingCurve curve in curves)
        {
            foreach(var point in new[]{curve.StartPoint,curve.EndPoint})
                if(point!=null) points.Add(FormattableString.Invariant($"{point.X:F5},{point.Y:F5}"));
        }
        points.Sort(StringComparer.Ordinal);
        var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|",points))));
        return new(curves.Count,hash,Math.Round(view.Width,5),Math.Round(view.Height,5),SamePath(path,assembly));
    }
}

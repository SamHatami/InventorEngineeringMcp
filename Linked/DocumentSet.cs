using Inventor;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Path=System.IO.Path;

record Projection(int Curves,string Endpoints,double WidthCm,double HeightCm,bool Assembly);
record LayoutIssue(int Sheet,string Kind,int Index,int Other,double DepthMm);
record Annotation(int Sheet,int Index,int Type,double ModelValue,bool Linear);
record LineItem(string Key,string File,int Quantity,int Extended,string Total,bool Merged,int RowQuantity);
record StateReading(string Name,double VolumeCm3,int TargetCount,LineItem[] Structured,LineItem[] PartsOnly);
record Reading(double Mm,double PartCm3,double AssemblyCm3,Projection[] Views,
    string[] Assemblies,LineItem[] Bom,Annotation[] Dimensions,LayoutIssue[] Layout,StateReading[]? States=null)
{
    internal static bool Near(double a,double b)=>Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Abs(a));
    internal bool Same(Reading b)=>Near(Mm,b.Mm) && Near(PartCm3,b.PartCm3) &&
        Near(AssemblyCm3,b.AssemblyCm3) && Views.SequenceEqual(b.Views) &&
        Assemblies.SequenceEqual(b.Assemblies) && Bom.SequenceEqual(b.Bom) && Dimensions.SequenceEqual(b.Dimensions) && Layout.SequenceEqual(b.Layout);
}

sealed class DocumentSet(int pid,string[] files,string target,string drawing,string parameter,bool fault,bool pause)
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
    AssemblyDocument[] chain=[];
    bool nested,multiple;
    public string Stage {get;private set;}="attach";

    static void Check(bool valid)
    {
        if(!valid) throw new InvalidDataException();
    }

    void Exclusive()
    {
        var hosts=System.Diagnostics.Process.GetProcessesByName("Inventor");
        try { Check(hosts.Length==1 && hosts[0].Id==pid && !hosts[0].HasExited); }
        finally { foreach(var host in hosts) host.Dispose(); }
    }

    void Attach()
    {
        Exclusive();
        var id=Type.GetTypeFromProgID("Inventor.Application",true)!.GUID;
        GetActiveObject(ref id,IntPtr.Zero,out var value);
        app=(Application)value;
        GetWindowThreadProcessId((IntPtr)app.MainFrameHWND,out var actual);
        Check(actual==pid && app.Ready && app.Documents.Count==0);
    }

    bool Known(string path)=>files.Contains(path,StringComparer.OrdinalIgnoreCase);

    void ValidateFiles(Document[] loaded)
    {
        var groups=loaded.ToLookup(d=>d.FullFileName,StringComparer.OrdinalIgnoreCase);
        Check(groups.All(g=>Known(g.Key)));
        foreach(var file in files)
        {
            var group=groups[file].ToArray();
            if(group.Length==1) continue;
            Check(group.Length==2 && file.EndsWith(".iam",StringComparison.OrdinalIgnoreCase));
            var definitions=group.Select(d=>((AssemblyDocument)d).ComponentDefinition).ToArray();
            Check(definitions.Count(c=>c.IsModelStateMember)==1 &&
                definitions.Count(c=>c.IsModelStateFactory)==1);
        }
    }

    static bool IsMember(Document d)=>d.DocumentType==DocumentTypeEnum.kAssemblyDocumentObject &&
        ((AssemblyDocument)d).ComponentDefinition.IsModelStateMember;

    void Unload(Document? opened)
    {
        if(opened!=null)
        {
            Check(Known(opened.FullFileName));
            opened.Close(true);
        }
        if(app.Documents.Count>0)
        {
            Check(app.Documents.Cast<Document>().All(d=>Known(d.FullFileName)));
            app.Documents.CloseAll(false);
        }
        Check(app.Documents.Count==0);
    }

    void CheckReferences(IEnumerable<Document> loaded)
    {
        foreach(var doc in loaded)
        {
            foreach(DocumentDescriptor reference in doc.ReferencedDocumentDescriptors)
                Check(!reference.ReferenceMissing && !reference.ReferenceSuppressed && !reference.ReferenceDisabled &&
                    !reference.ReferenceInternalNameDifferent &&
                    Known(((Document)reference.ReferencedDocument).FullFileName));
        }
    }

    void InitializeModel(bool requireCurrent=true)
    {
        Stage="initialize model context";
        var path=files.Where(f=>f.EndsWith(".iam",StringComparison.OrdinalIgnoreCase))
            .OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).First();
        bool silent=app.SilentOperation;
        Document? opened=null;
        try
        {
            app.SilentOperation=true;
            opened=app.Documents.Open(path,true);
            Check(SamePath(opened.FullFileName,path) && (!requireCurrent || (!opened.RequiresUpdate && !opened.Dirty)));
            var loaded=app.Documents.Cast<Document>().ToArray();
            Check(loaded.All(d=>Known(d.FullFileName)));
            CheckReferences(loaded);
        }
        finally
        {
            try { Unload(opened); }
            finally { app.SilentOperation=silent; }
        }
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
            ValidateFiles(docs);
            Check(SamePath(opened.FullFileName,drawing) && !sheet.DrawingSettings.DeferUpdates);
            CheckReferences(docs);
            ResolveGraph();
            part=(PartDocument)docs.Single(d=>SamePath(d.FullFileName,target));

            Stage="model state";
            var def=part.ComponentDefinition;
            Check(def.ModelStates.Count==1 &&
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
            Stage="initial view readiness";
            if(sheet.RequiresUpdate && sheet.Sheets.Count>1 &&
                sheet.Sheets.Cast<Sheet>().All(s=>s.Status is DrawingSheetStatusBits.kUnknownOutOfDateDrawingSheet
                    or DrawingSheetStatusBits.kUpToDateDrawingSheet))
                VisitSheets(false);
            WaitForViews();
            Stage="check clean state";
            CheckCurrent(true);
            return body();
        }
        finally
        {
            try
            {
                Unload(opened);
            }
            finally { app.SilentOperation=silent; }
        }
    }

    static bool SamePath(string x,string y)=>StringComparer.OrdinalIgnoreCase.Equals(x,y);

    void ResolveGraph()
    {
        Stage="assembly graph";
        var all=docs.Where(d=>d.DocumentType==DocumentTypeEnum.kAssemblyDocumentObject && !IsMember(d))
            .Select(d=>(AssemblyDocument)d).ToArray();
        model=all.Single(candidate=>!all.Any(parent=>parent.ReferencedDocuments.Cast<Document>()
            .Any(child=>SamePath(child.FullFileName,candidate.FullFileName))));
        Check(model.AllReferencedDocuments.Count==files.Length-2);
        // Each ancestor contains strictly more transitive references than its child.
        chain=all.Where(a=>a.AllReferencedDocuments.Cast<Document>().Any(d=>SamePath(d.FullFileName,target)))
            .OrderBy(a=>a.AllReferencedDocuments.Count).ThenBy(a=>a.FullFileName,StringComparer.Ordinal).ToArray();
        Check(chain.Length>0 && SamePath(chain.Last().FullFileName,model.FullFileName));
        Check(all.All(a=>SamePath(a.FullFileName,model.FullFileName) || a.ComponentDefinition.ModelStates.Count==1));
        multiple=model.ComponentDefinition.ModelStates.Count>1;
        Check(!multiple || model.ComponentDefinition.ModelStates.ActiveModelState.ModelStateType==
            ModelStateTypeEnum.kPrimaryModelStateType);
        nested=all.Length>1;
    }

    LineItem[] ReadBom(bool partsOnly=false,string? state=null)
    {
        Stage="structured BOM";
        var bom=model.ComponentDefinition.BOM;
        if(!nested && !multiple && !bom.StructuredViewEnabled) return [];
        Check(bom.StructuredViewEnabled && ((!nested && !multiple) || !bom.StructuredViewFirstLevelOnly));
        Check(!partsOnly || bom.PartsOnlyViewEnabled);
        var kind=partsOnly ? BOMViewTypeEnum.kPartsOnlyBOMViewType : BOMViewTypeEnum.kStructuredBOMViewType;
        var view=bom.BOMViews.Cast<BOMView>().Single(v=>v.ViewType==kind);
        if(state!=null) Check(view.ModelStateMemberName==state);
        List<LineItem> result=[];
        var keys=new HashSet<string>();
        void Visit(BOMRowsEnumerator rows,string parent,int multiplier,AssemblyComponentDefinition owner)
        {
            foreach(BOMRow row in rows)
            {
                var quantity=row.ItemQuantity;
                var number=row.ItemNumber;
                var key=parent+"/"+number;
                // Inventor reports flattened parts-only rows as promoted even for normal assemblies.
                Stage=partsOnly?"parts-only BOM row":"structured BOM row";
                if(row.TotalQuantityOverridden || (!partsOnly && (row.Promoted || (row.RolledUp && !row.Merged))) ||
                    quantity<=0 || string.IsNullOrWhiteSpace(number) || !keys.Add(key))
                {
                    Stage+=$" merged={row.Merged} promoted={row.Promoted} rolled={row.RolledUp} override={row.TotalQuantityOverridden} qty={quantity}";
                    throw new InvalidDataException();
                }
                var definitions=row.ComponentDefinitions;
                var children=row.ChildRows;
                var total=row.TotalQuantity;
                if(row.Merged)
                {
                    Stage="merged leaf quantities";
                    Stage+=$" partsOnly={partsOnly} definitions={definitions.Count} children={children!=null}";
                    Check(children==null && definitions.Count>1);
                    var counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                    for(int i=1;i<=definitions.Count;i++)
                    {
                        var path=((Document)definitions[i].Document).FullFileName;
                        Check(Known(path) && path.EndsWith(".ipt",StringComparison.OrdinalIgnoreCase) &&
                            counts.TryAdd(path,0));
                    }
                    // Structured rows are local to the immediate parent. Parts-only rows span the root.
                    IEnumerable<ComponentOccurrence> occurrences=partsOnly
                        ? owner.Occurrences.AllLeafOccurrences.Cast<ComponentOccurrence>()
                        : owner.Occurrences.Cast<ComponentOccurrence>();
                    foreach(var occurrence in occurrences)
                    {
                        if(occurrence.Suppressed) continue;
                        var path=((Document)occurrence.Definition.Document).FullFileName;
                        if(!counts.ContainsKey(path)) continue;
                        if(occurrence.BOMStructure!=BOMStructureEnum.kNormalBOMStructure)
                        {
                            Stage+=$" structure={occurrence.BOMStructure}";
                            throw new InvalidDataException();
                        }
                        counts[path]++;
                    }
                    Stage+=$" partsOnly={partsOnly} sum={counts.Values.Sum()} qty={quantity}";
                    Check(counts.Values.All(n=>n>0) && counts.Values.Sum()==quantity);
                    foreach(var pair in counts)
                        result.Add(new(key,Path.GetFileName(pair.Key),pair.Value,
                            checked(multiplier*pair.Value),total,true,quantity));
                    Stage="structured BOM";
                    continue;
                }
                Check(definitions.Count==1);
                var definition=definitions[1];
                var file=((Document)definition.Document).FullFileName;
                Check(Known(file));
                int count=checked(multiplier*quantity);
                result.Add(new(key,Path.GetFileName(file),quantity,count,total,false,quantity));
                if(children!=null) Visit(children,key,count,(AssemblyComponentDefinition)definition);
            }
        }
        Visit(view.BOMRows,"",1,model.ComponentDefinition);
        Stage="BOM file coverage";
        if(state==null) Check(files.Where(f=>!SamePath(f,drawing) && !SamePath(f,model.FullFileName))
            .All(f=>result.Any(row=>SamePath(row.File,Path.GetFileName(f)))));
        return result.OrderBy(x=>x.Key,StringComparer.Ordinal).ThenBy(x=>x.File,StringComparer.Ordinal).ToArray();
    }

    // Axis-aligned sheet-space bounds in cm. Report penetration in mm, not a visual verdict.
    LayoutIssue[] Layout()
    {
        Stage="sheet layout";
        List<LayoutIssue> issues=[];
        int page=0;
        foreach(Sheet s in sheet.Sheets)
        {
            page++;
            double width=s.Width,height=s.Height;
            void Report(string kind,int index,int other,double cm)
            {
                Check(double.IsFinite(cm));
                if(cm>0.001) issues.Add(new(page,kind,index,other,Math.Round(cm*10,2)));
            }
            void Bounds(string kind,int index,double l,double b,double r,double t)
            {
                Check(l<=r && b<=t && width>0 && height>0);
                Report(kind,index,0,Math.Max(Math.Max(-l,-b),Math.Max(r-width,t-height)));
            }
            int v=0;
            foreach(DrawingView view in s.DrawingViews)
            {
                double left=view.Left,top=view.Top;
                Bounds("viewOutside",++v,left,top-view.Height,left+view.Width,top);
            }
            List<(double L,double B,double R,double T)> boxes=[];
            foreach(DrawingDimension dim in s.DrawingDimensions)
            {
                var box=dim.Text.RangeBox;
                var min=box.MinPoint;
                var max=box.MaxPoint;
                double l=min.X,b=min.Y,r=max.X,t=max.Y;
                int index=boxes.Count+1;
                Bounds("textOutside",index,l,b,r,t);
                for(int i=0;i<boxes.Count;i++)
                {
                    var q=boxes[i];
                    Report("textOverlap",i+1,index,Math.Min(Math.Min(q.R,r)-Math.Max(q.L,l),
                        Math.Min(q.T,t)-Math.Max(q.B,b)));
                }
                boxes.Add((l,b,r,t));
            }
        }
        return issues.ToArray();
    }

    Annotation[] ReadDimensions()
    {
        Stage="drawing dimensions";
        List<Annotation> result=[];
        int page=0;
        foreach(Sheet s in sheet.Sheets)
        {
            page++;
            var dims=s.DrawingDimensions;
            for(int i=1;i<=dims.Count;i++)
            {
                var dim=dims[i];
                Check(dim.Attached && !dim.ModelValueOverridden && !dim.HideValue && double.IsFinite(dim.ModelValue));
                bool linear=dim.Type==ObjectTypeEnum.kLinearGeneralDimensionObject;
                result.Add(new(page,i,(int)dim.Type,Math.Round(dim.ModelValue,7),linear));
            }
        }
        return result.ToArray();
    }

    // Activating a state can dirty the assembly. Discard this independent audit session.
    Reading Audit(Reading reading)
    {
        if(!multiple) return reading;
        Stage="state audit";
        Check(app.Documents.Count==0);
        bool silent=app.SilentOperation;
        Document? opened=null;
        try
        {
            app.SilentOperation=true;
            var top=Path.Combine(Path.GetDirectoryName(drawing)!,reading.Assemblies.Last());
            opened=app.Documents.Open(top,true);
            Check(SamePath(opened.FullFileName,top));
            model=(AssemblyDocument)opened;
            var states=model.ComponentDefinition.ModelStates;
            Check(states.Count>1 && states.ActiveModelState.ModelStateType==ModelStateTypeEnum.kPrimaryModelStateType);
            var results=new List<StateReading>();
            for(int i=1;i<=states.Count;i++)
            {
                Stage="activate state "+i;
                var state=states[i];
                Check(state.ModelStateType is ModelStateTypeEnum.kPrimaryModelStateType or ModelStateTypeEnum.kCustomModelStateType);
                if(state.Name!=states.ActiveModelState.Name) state.Activate();
                Check(states.ActiveModelState.Name==state.Name && model.Update2(false) && !model.RequiresUpdate);
                Check(app.Documents.Cast<Document>().All(d=>Known(d.FullFileName)));
                Check(model.ComponentDefinition.Constraints.Cast<AssemblyConstraint>()
                    .All(c=>c.HealthStatus==HealthStatusEnum.kUpToDateHealth));
                var structured=ReadBom(false,state.Name);
                var parts=ReadBom(true,state.Name);
                Stage="compare BOM quantities";
                var leaves=structured.Where(r=>r.File.EndsWith(".ipt",StringComparison.OrdinalIgnoreCase)).ToArray();
                Check(parts.Length>0 && parts.Select(p=>p.File).Distinct().Count()==parts.Length &&
                    leaves.Select(p=>p.File).Distinct().Count()==parts.Length &&
                    parts.All(p=>p.Quantity==leaves.Where(l=>SamePath(l.File,p.File)).Sum(l=>l.Extended)));
                var count=parts.Where(p=>SamePath(p.File,Path.GetFileName(target))).Sum(p=>p.Quantity);
                var volume=model.ComponentDefinition.MassProperties.Volume;
                Check(double.IsFinite(volume) && volume>0);
                if(state.ModelStateType==ModelStateTypeEnum.kPrimaryModelStateType)
                    Check(Reading.Near(volume,reading.AssemblyCm3) && structured.SequenceEqual(reading.Bom));
                results.Add(new(state.Name,volume,count,structured,parts));
            }
            return reading with {States=results.ToArray()};
        }
        finally
        {
            try
            {
                Unload(opened);
            }
            finally { app.SilentOperation=silent; }
        }
    }

    void CompareStates(Reading baseline,Reading actual)
    {
        Stage="state equivalence";
        var before=baseline.States??[];
        var after=actual.States??[];
        Check(before.Length==after.Length);
        foreach(var (a,b) in before.Zip(after))
        {
            Check(a.Name==b.Name && a.TargetCount==b.TargetCount &&
                a.Structured.SequenceEqual(b.Structured) && a.PartsOnly.SequenceEqual(b.PartsOnly));
            var expected=a.VolumeCm3+a.TargetCount*(actual.PartCm3-baseline.PartCm3);
            Check(Reading.Near(expected,b.VolumeCm3));
        }
    }

    void RefreshMembers()
    {
        Stage="member update";
        foreach(var member in docs.Where(IsMember))
            if(member.RequiresUpdate) Check(member.Update2(false));
    }

    void CheckCurrent(bool clean)
    {
        foreach(var doc in docs)
        {
            var kind=IsMember(doc)?"member":doc.DocumentType.ToString();
            if(doc.RequiresUpdate || (clean && doc.Dirty))
            {
                Stage+=$" {kind} update={doc.RequiresUpdate} dirty={doc.Dirty}";
                throw new InvalidDataException();
            }
        }
    }

    public object InspectProject()
    {
        Attach();
        InitializeModel(false);
        Stage="project inspection";
        bool silent=app.SilentOperation;
        Document? opened=null;
        try
        {
            app.SilentOperation=true;
            opened=app.Documents.Open(drawing,true);
            Check(SamePath(opened.FullFileName,drawing));
            sheet=(DrawingDocument)opened;
            docs=app.Documents.Cast<Document>().ToArray();
            ValidateFiles(docs);
            CheckReferences(docs);
            var assemblies=docs.Where(d=>d.DocumentType==DocumentTypeEnum.kAssemblyDocumentObject && !IsMember(d))
                .Select(d=>(AssemblyDocument)d).ToArray();
            var root=assemblies.Single(a=>a.AllReferencedDocuments.Count==files.Length-2);
            if(!sheet.DrawingSettings.DeferUpdates && sheet.Sheets.Count>1 && sheet.RequiresUpdate) VisitSheets(false);
            var sheets=sheet.Sheets.Cast<Sheet>().ToArray();
            var views=sheets.SelectMany(s=>s.DrawingViews.Cast<DrawingView>()).ToArray();
            var dimensions=sheets.SelectMany(s=>s.DrawingDimensions.Cast<DrawingDimension>()).ToArray();
            var occurrences=root.ComponentDefinition.Occurrences;
            return new
            {
                assemblies=assemblies.Length,parts=files.Length-assemblies.Length-1,
                occurrences=occurrences.Count,leafOccurrences=occurrences.AllLeafOccurrences.Count,
                sheets=sheets.Length,views=views.Length,dimensions=dimensions.Length,
                sheetDetails=sheets.Select((s,i)=>new {
                    number=i+1,views=s.DrawingViews.Count,dimensions=s.DrawingDimensions.Count,
                    detached=s.DrawingDimensions.Cast<DrawingDimension>().Count(d=>!d.Attached),
                    overridden=s.DrawingDimensions.Cast<DrawingDimension>().Count(d=>d.ModelValueOverridden),
                    hidden=s.DrawingDimensions.Cast<DrawingDimension>().Count(d=>d.HideValue),
                    invalidValues=s.DrawingDimensions.Cast<DrawingDimension>().Count(d=>d.Attached && !double.IsFinite(d.ModelValue)),
                    stale=s.DrawingViews.Cast<DrawingView>().Count(v=>!v.IsUpdateComplete || !v.UpToDate),
                    invalidReferences=s.DrawingViews.Cast<DrawingView>().Count(v=>
                        v.ReferencedDocumentDescriptor is not { } r || r.ReferenceMissing ||
                        r.ReferenceDisabled || r.ReferenceSuppressed || r.ReferenceInternalNameDifferent)
                }).ToArray(),
                detached=dimensions.Count(d=>!d.Attached),overridden=dimensions.Count(d=>d.ModelValueOverridden),
                layout=Layout(),deferred=sheet.DrawingSettings.DeferUpdates,
                staleViews=views.Count(v=>!v.IsUpdateComplete || !v.UpToDate),
                dirty=docs.Count(d=>d.Dirty),requiresUpdate=docs.Count(d=>d.RequiresUpdate)
            };
        }
        finally
        {
            try { Unload(opened); }
            finally { app.SilentOperation=silent; }
        }
    }

    public Reading Preview(bool initialize,out long startupMs)
    {
        Attach();
        var timer=System.Diagnostics.Stopwatch.StartNew();
        if(initialize) InitializeModel();
        startupMs=initialize?timer.ElapsedMilliseconds:0;
        return Audit(Open(Measure));
    }

    public object Apply(Reading baseline,int mm,DateTime expires)
    {
        Attach();
        var timer=System.Diagnostics.Stopwatch.StartNew();
        long Lap()
        {
            var elapsed=timer.ElapsedMilliseconds;
            timer.Restart();
            return elapsed;
        }
        if(baseline.States!=null)
        {
            multiple=true;
            CompareStates(baseline,Audit(baseline));
        }
        var stateCheckMs=Lap();
        long preflightMs=0,updateMs=0,comparisonMs=0;
        var changed=Open(()=>
        {
            var current=Measure();
            Stage="preflight";
            Check(baseline.Same(current) && DateTime.UtcNow<expires && docs.All(d=>!d.Dirty));
            Check(part.IsModifiable && chain.All(a=>a.IsModifiable) && sheet.IsModifiable);
            preflightMs=Lap();
            Stage="edit";
            Exclusive();
            length.Expression=$"{mm} mm";
            Stage="part update";
            Check(part.Update2(false));
            Stage="assembly update";
            foreach(var ancestor in chain) Check(ancestor.Update2(false));
            RefreshMembers();
            Stage="drawing update";
            UpdateDrawing();
            updateMs=Lap();
            var after=Measure();
            Stage="geometry comparison";
            Check(Reading.Near(after.Mm,mm) && !Reading.Near(current.PartCm3,after.PartCm3) &&
                !Reading.Near(current.AssemblyCm3,after.AssemblyCm3));
            if(!multiple && current.Bom.Length>0)
            {
                Stage="shared occurrence volume";
                var occurrences=current.Bom.Where(r=>SamePath(r.File,Path.GetFileName(target))).Sum(r=>r.Extended);
                Check(occurrences>0 && Reading.Near(after.AssemblyCm3,
                    current.AssemblyCm3+occurrences*(after.PartCm3-current.PartCm3)));
            }
            Stage="drawing comparison";
            Check(current.Views.Length==after.Views.Length &&
                current.Views.Zip(after.Views).Any(pair=>pair.First.Assembly && pair.Second.Assembly &&
                    pair.First.Endpoints!=pair.Second.Endpoints));
            Stage="BOM invariance";
            Check(current.Bom.SequenceEqual(after.Bom));
            Stage="dimension propagation";
            Check(current.Dimensions.Length==after.Dimensions.Length);
            var pairs=current.Dimensions.Zip(after.Dimensions).ToArray();
            Check(pairs.All(p=>p.First.Sheet==p.Second.Sheet && p.First.Index==p.Second.Index &&
                p.First.Type==p.Second.Type));
            if(nested || current.Dimensions.Any(d=>d.Linear && Reading.Near(d.ModelValue*10,current.Mm)))
                Check(pairs.Any(p=>p.First.Linear && Reading.Near(p.First.ModelValue*10,current.Mm) &&
                    Reading.Near(p.Second.ModelValue*10,mm)));
            Stage="layout regression";
            Check(after.Layout.All(issue=>current.Layout.Any(old=>old.Sheet==issue.Sheet &&
                old.Kind==issue.Kind && old.Index==issue.Index && old.Other==issue.Other &&
                old.DepthMm>=issue.DepthMm)));
            Stage="save scope";
            Check(docs.All(d=>!d.Dirty || SamePath(d.FullFileName,target) ||
                chain.Any(a=>SamePath(d.FullFileName,a.FullFileName)) || SamePath(d.FullFileName,drawing)));
            ValidateFiles(app.Documents.Cast<Document>().ToArray());
            comparisonMs=Lap();
            Stage="save part";
            Exclusive();
            part.Save2(false);
            if(pause)
            {
                Stage="test checkpoint after part save";
                System.IO.File.WriteAllText(Path.Combine(Path.GetDirectoryName(drawing)!,".test-checkpoint"),pid.ToString());
                using var owner=System.Diagnostics.Process.GetProcessById(pid);
                owner.WaitForExit(30000);
                throw new IOException();
            }
            if(fault)
            {
                Stage="injected after part save";
                throw new IOException();
            }
            Stage="save assembly";
            foreach(var ancestor in chain)
            {
                Check(ancestor.Update2(false));
                Exclusive();
                ancestor.Save2(false);
            }
            RefreshMembers();
            Stage="save drawing";
            UpdateDrawing();
            WaitForViews();
            Exclusive();
            sheet.Save2(false);
            Stage="saved state";
            CheckCurrent(true);
            return after;
        });
        var saveAndCloseMs=Lap();
        var reopened=Audit(Open(Measure));
        CompareStates(baseline,reopened);
        Stage="reopen comparison";
        if(!changed.Same(reopened))
            Stage+=$" views={changed.Views.SequenceEqual(reopened.Views)} dimensions={changed.Dimensions.Length}/{reopened.Dimensions.Length} annotations={changed.Dimensions.SequenceEqual(reopened.Dimensions)} layout={changed.Layout.SequenceEqual(reopened.Layout)}";
        Check(changed.Same(reopened));
        return new {verified=true,saved=true,reopened=true,output=Path.GetDirectoryName(drawing),
            timings=new {stateCheckMs,preflightMs,updateMs,comparisonMs,saveAndCloseMs,reopenMs=Lap()},
            before=baseline,after=reopened};
    }

    void VisitSheets(bool update)
    {
        var active=sheet.ActiveSheet;
        try
        {
            foreach(Sheet page in sheet.Sheets)
            {
                page.Activate();
                if(update) page.Update();
            }
        }
        finally { active.Activate(); }
    }

    void UpdateDrawing()
    {
        Check(sheet.Update2(false));
        if(sheet.Sheets.Count>1)
        {
            VisitSheets(true);
            Check(sheet.Update2(false));
        }
    }

    DrawingView[] WaitForViews()
    {
        var views=sheet.Sheets.Cast<Sheet>().SelectMany(s=>s.DrawingViews.Cast<DrawingView>()).ToArray();
        Check(views.Length>0);
        for(int i=0;i<150;i++)
        {
            if(views.All(v=>v.IsUpdateComplete && v.UpToDate) && !sheet.RequiresUpdate) return views;
            Thread.Sleep(100);
        }
        Stage+=$" pending={sheet.RequiresUpdate} status="+string.Join(",",sheet.Sheets.Cast<Sheet>().Select(s=>(int)s.Status));
        throw new TimeoutException();
    }

    Reading Measure()
    {
        Stage="view health";
        var views=WaitForViews();
        Stage="health";
        CheckCurrent(false);
        Check(length.HealthStatus==HealthStatusEnum.kUpToDateHealth &&
            part.ComponentDefinition.Features.Cast<PartFeature>().All(f=>f.HealthStatus==HealthStatusEnum.kUpToDateHealth));
        Stage="assembly constraints";
        Check(chain.SelectMany(a=>a.ComponentDefinition.Constraints.Cast<AssemblyConstraint>())
            .All(c=>c.HealthStatus==HealthStatusEnum.kUpToDateHealth));
        Stage="solid volumes";
        double a=part.ComponentDefinition.MassProperties.Volume;
        double b=model.ComponentDefinition.MassProperties.Volume;
        Check(a>0 && b>0 && double.IsFinite(a) && double.IsFinite(b));
        Stage="projection";
        var results=views.Select(View).ToArray();
        Check(results.Any(v=>v.Assembly));
        return new(length.ModelValue*10,a,b,results,
            chain.Select(x=>Path.GetFileName(x.FullFileName)).ToArray(),ReadBom(),ReadDimensions(),Layout());
    }

    Projection View(DrawingView view)
    {
        var path=((Document)view.ReferencedDocumentDescriptor.ReferencedDocument).FullFileName;
        Check(SamePath(path,model.FullFileName) || SamePath(path,target));
        if(multiple && SamePath(path,model.FullFileName))
            Check(view.ActiveModelState==model.ComponentDefinition.ModelStates.ActiveModelState.Name);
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
        return new(curves.Count,hash,Math.Round(view.Width,5),Math.Round(view.Height,5),SamePath(path,model.FullFileName));
    }
}

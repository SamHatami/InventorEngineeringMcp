"""Site-only acceptance. Run inside the exclusive worker with an external timeout."""
from pathlib import Path
import hashlib,json,os,re,subprocess as sp,sys,tempfile,time
import win32com.client,win32process

if not __debug__:raise RuntimeError('Assertions required')
base=Path(__file__).resolve().parents[1]
source=Path(sys.argv[1]).resolve()
work=Path(tempfile.mkdtemp(dir=source))
print('Run directory',work,flush=True)
server=base/'artifacts/linked/InventorEngineeringMcp.dll'
tests=base/'Tests/bin/Release/net10.0-windows/Tests.dll'
results=[]

def hashes(folder):
    return {f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in folder.iterdir()
            if f.suffix.lower() in ('.iam','.ipt','.idw') and f.is_file()}

def inspect(app,out,report,edit=None):
    drawing=next(out.glob('*.idw'))
    d=win32com.client.Dispatch(app.Documents.Open(str(drawing),True))
    try:
        assert all(Path(x.FullFileName).parent==out for x in d.AllReferencedDocuments)
        a=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if x.FullFileName.lower().endswith('.iam'))
        original=d.ActiveSheet
        initial=sum(sh.DrawingDimensions.Count for sh in d.Sheets)
        if d.RequiresUpdate:
            for page in d.Sheets:page.Activate()
            original.Activate()
        print('Dimension count on open and after activation',initial,sum(sh.DrawingDimensions.Count for sh in d.Sheets),flush=True)
        if edit:
            assert not d.RequiresUpdate and not d.Dirty
            part=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if Path(x.FullFileName).name=='NOZ-N1.ipt')
            assert abs(part.ComponentDefinition.Parameters.Item('d1').ModelValue-(23.8 if report['parts']==19 else 26.3))<1e-6
            assert abs(part.ComponentDefinition.MassProperties.Volume-edit['part'])<.001
            assert abs(a.ComponentDefinition.MassProperties.Volume-edit['volume'])<.001
            expected=(855.631635,397057.608356) if report['parts']==19 else (886.931322,368468.046369)
            assert abs(edit['part']-expected[0])<.001 and abs(edit['volume']-expected[1])<.001
            assert all(v.UpToDate and v.IsUpdateComplete for sh in d.Sheets for v in sh.DrawingViews)
            assert all(dim.Attached and not dim.ModelValueOverridden for sh in d.Sheets for dim in sh.DrawingDimensions)
        if 'control' in sys.argv[-1]:
            boxes=[d.Sheets.Item(1).DrawingDimensions.Item(i).Text.RangeBox for i in (1,2)]
            for axis in ('X','Y'):
                lo=max(getattr(b.MinPoint,axis) for b in boxes)
                hi=min(getattr(b.MaxPoint,axis) for b in boxes)
                print('Independent overlap cm',axis,hi-lo)
                assert hi-lo>.001
        assert report['assemblies']==1 and report['parts']==len(list(out.glob('*.ipt')))
        assert report['occurrences']==a.ComponentDefinition.Occurrences.Count
        assert report['leafOccurrences']==a.ComponentDefinition.Occurrences.AllLeafOccurrences.Count
        assert report['sheets']==d.Sheets.Count
        assert [(p['number'],p['views'],p['dimensions']) for p in report['sheetDetails']]==[
            (i+1,s.DrawingViews.Count,s.DrawingDimensions.Count) for i,s in enumerate(d.Sheets)]
        assert report['views']==sum(sh.DrawingViews.Count for sh in d.Sheets)>0
        assert report['dimensions']==sum(sh.DrawingDimensions.Count for sh in d.Sheets)
        assert report['detached']==sum(not dim.Attached for sh in d.Sheets for dim in sh.DrawingDimensions)
    finally:d.Close(True)

def seed_layout(app,out,edge):
    # Mutate only this worker's disposable clone, never the source set.
    assembly=app.Documents.Open(str(out/'V12-reopen-control.iam' if edge else next(out.glob('*.iam'))),True)
    assembly.Close(True)
    drawing=win32com.client.Dispatch(app.Documents.Open(str(next(out.glob('*.idw'))),True))
    try:
        assert all(Path(x.FullFileName).parent==out for x in drawing.AllReferencedDocuments)
        sheet=drawing.Sheets.Item(1)
        if edge:
            view=sheet.DrawingViews.Item(5)
            view.Position=app.TransientGeometry.CreatePoint2d(sheet.Width-view.Width/2-.02,view.Position.Y)
            assert drawing.Update2(False)
            assert 0<sheet.Width-view.Left-view.Width<.05
            drawing.Save2(False)
            return
        dims=sheet.DrawingDimensions
        point=app.TransientGeometry.CreatePoint2d
        def center(i):
            box=dims.Item(i).Text.RangeBox
            return ((box.MinPoint.X+box.MaxPoint.X)/2,(box.MinPoint.Y+box.MaxPoint.Y)/2)
        for i in (1,2):dims.Item(i).Text.Origin=point(-4,-4)
        for _ in range(3):
            assert drawing.Update2(False)
            x,y=center(1)
            u,v=center(2)
            print('Text box centers',x,y,u,v,flush=True)
            if max(abs(x-u),abs(y-v))<.01:break
            origin=dims.Item(2).Text.Origin
            dims.Item(2).Text.Origin=point(origin.X+x-u,origin.Y+y-v)
        dims.Item(3).Text.Origin=point(-4,-4)
        other=drawing.Sheets.Item(2)
        other.Activate()
        other.DrawingViews.Item(1).Position=point(0.1,0.1)
        sheet.Activate()
        assert drawing.Update2(False)
        drawing.Save2(False)
    finally:drawing.Close(True)
    assert not app.Documents.Count

def run(folder,case,pending=None):
    baseline=hashes(folder)
    home=work/case
    os.environ['INVENTOR_ENGINEERING_HOME']=str(home)
    started=time.monotonic()
    command=['--managed-recover',pending] if pending else ['--managed',folder]
    p=sp.Popen(['dotnet',server.parent/'Linked.dll',*command],stdin=sp.PIPE,stderr=sp.PIPE,text=True)
    try:
        line=p.stderr.readline().strip()
        assert line.startswith('Private copies in '),line
        out=Path(line.removeprefix('Private copies in '))
        assert out.parent==folder and hashes(out)==baseline
        ready=p.stderr.readline().strip()
        print(ready,flush=True)
        pid=int(re.match(r'Ready for PID (\d+),',ready)[1])
        app=win32com.client.GetActiveObject('Inventor.Application')
        assert win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1]==pid
        assert app.Ready and app.SoftwareVersion.DisplayVersion=='2027.2' and not app.Documents.Count
        if case in ('control','edge'):seed_layout(app,out,case=='edge')
        inspected=hashes(out)
        report={}
        prior={}
        for i in range(2 if case=='edit' else 1):
            if i:
                p.stdin.write('next\n')
                p.stdin.flush()
                line=p.stderr.readline().strip()
                assert line.startswith('Private copies in '),line
                out=Path(line.removeprefix('Private copies in '))
                assert out.parent==folder and out not in prior and hashes(out)==baseline
            os.environ['IE_TEST_PRIVATE_COPY']=str(out)
            phase=('warm' if i else 'multi') if case=='edit' else ('nested' if pending else 'project')
            if '--vessels' in sys.argv or case in ('edge','hidden'):phase=case
            client=sp.run(['dotnet',tests,server,'--live',phase,home],stdout=sp.PIPE,text=True,timeout=160)
            if client.returncode:print(client.stdout,flush=True)
            assert client.returncode==0
            assert not app.Documents.Count
            if phase in ('edge','hidden'):
                assert hashes(out)==inspected and (out/'.ie-pending').is_file() and not (out/'.ie-verified').exists()
            elif phase in ('project','horizontal','vertical'):
                report=next(json.loads(x) for x in client.stdout.splitlines() if x.startswith('{"assemblies"'))
                print(case,report,flush=True)
                if phase=='project':
                    inspect(app,out,report)
                    assert hashes(out)==inspected and not (out/'.ie-verified').exists()
                    if case=='control':
                        flags={(x['Kind'],x['Sheet'],x['Index'],x['Other']) for x in report['layout']}
                        assert ('textOverlap',1,1,2) in flags and ('textOutside',1,3,0) in flags and ('viewOutside',2,1,0) in flags,flags
                else:
                    edit=next(json.loads(x) for x in client.stdout.splitlines() if x.startswith('{"changed"'))
                    receipt=json.loads((out/'.ie-output.json').read_text())
                    actual={str(f.relative_to(out)):hashlib.sha256(f.read_bytes()).hexdigest()
                            for f in out.rglob('*') if f.is_file() and not f.name.startswith('.ie-')}
                    delta={name for name in actual.keys()|baseline.keys() if actual.get(name)!=baseline.get(name)}
                    assert len(receipt)==len(delta) and {e['path'] for e in receipt}==delta
                    for e in receipt:
                        name=e['path']
                        assert (e['before'] or '').lower()==baseline.get(name,'')
                        assert (e['after'] or '').lower()==actual.get(name,'')
                        assert e['kind']==('backup' if name.startswith('OldVersions\\') else 'cad' if name in baseline else 'companion')
                    edit['effects']={kind:sum(e['kind']==kind for e in receipt) for kind in ('cad','backup','companion')}
                    edit['tankFiles']=sum(e['path'].lower().endswith('.tank') for e in receipt)
                    inspect(app,out,report,edit)
                    report['edit']=edit
                    changed={name for name,h in hashes(out).items() if baseline[name]!=h}
                    assert changed=={'NOZ-N1.ipt',next(out.glob('*.iam')).name,next(out.glob('*.idw')).name}
                    assert (out/'.ie-verified').exists() and not (out/'.ie-pending').exists()
                    print('Verified edit',edit,flush=True)
            else:
                assert (out/'.ie-verified').exists() and not (out/'.ie-pending').exists()
                assert all(hashes(path)==snapshot for path,snapshot in prior.items())
                prior[out]=hashes(out)
            assert hashes(folder)==baseline and not app.Documents.Count
        del app
    finally:
        if p.poll() is None:p.stdin.write('stop\n');p.stdin.flush()
        tail=p.communicate(timeout=120)[1]
        print(tail,flush=True)
    assert p.returncode==0 and 'Managed Inventor exited cleanly' in tail
    if case=='edge':assert 'Failed during layout regression' in tail
    if case=='hidden':assert 'Failed during drawing comparison' in tail
    results.append(dict(case=case,seconds=round(time.monotonic()-started,2),exitCode=p.returncode,inventory=report))
    (work/'results.json').write_text(json.dumps(results,indent=2))
    print('PASS',case,flush=True)

if sys.argv[2:]==['--layout-control']:
    run(source/'M9-HX-201','control')
    run(source/'benchmark','edge')
    run(source/'M9-HX-201','hidden')
    sys.exit(0)

if sys.argv[2:]==['--inventory']:
    run(source/'M9-HX-201','horizontal')
    run(source/'M9-PX-101','vertical')
    sys.exit(0)

if sys.argv[2:]==['--vessels']:
    for name,case in [('M9-HX-201','horizontal'),('M9-PX-101','vertical')]:
        run(source/name,case)
    sys.exit(0)

if len(sys.argv)==3:
    pending=Path(sys.argv[2]).resolve()
    origin=pending.parent
    assert (pending/'.ie-pending').is_file() and not (pending/'.ie-verified').exists()
    snapshot=hashes(pending)
    initial=hashes(origin)
    assert [k for k,v in initial.items() if snapshot[k]!=v]==['SUP-LEGS.ipt']
    run(origin,'recovery',pending)
    assert hashes(pending)==snapshot and hashes(origin)==initial and (pending/'.ie-pending').is_file()
    sys.exit(0)

for name,case in [('M9-HX-201','horizontal'),('M9-PX-101','vertical'),('benchmark','edit')]:
    run(source/name,case)

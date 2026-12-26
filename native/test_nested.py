"""Site worker test only. Source is a generated six-part Tank benchmark."""
from pathlib import Path
import subprocess as sp
import os,hashlib,time,sys,shutil,tempfile
import win32com.client,win32process
mode=sys.argv[4] if len(sys.argv)==5 else 'nested'
stage=os.environ.get('IE_REGRESSION_STAGE','standalone')
if mode not in ('nested','multi','merged','branch','batch','interrupt','resume') or len(sys.argv) not in (4,5) or not __debug__:
    raise RuntimeError("Expected owned PID, fixture source and scratch folder")
pid=str(int(sys.argv[1]))
a=win32com.client.GetActiveObject('Inventor.Application')
assert win32process.GetWindowThreadProcessId(a.MainFrameHWND)[1]==int(pid)
assert a.Ready and a.SoftwareVersion.DisplayVersion=='2027.2' and a.Documents.Count==0
base=Path(__file__).resolve().parents[1]
source=Path(sys.argv[2]).resolve()
work=Path(sys.argv[3]).resolve()
root=work if stage!='standalone' or mode in ('interrupt','resume') else Path(tempfile.mkdtemp(dir=work))
folder=root/'input'
folder.mkdir(exist_ok=mode=='resume' or stage=='verify')
names=['HEAD-BOTTOM','HEAD-TOP','NOZ-N1','SHELL-C1','SHELL-C2','SUP-LEGS']
for name in [x+'.ipt' for x in names]+['V12-reopen-control.iam']:
    if mode!="resume" and stage!="verify":shutil.copyfile(source/name,folder/name)
server=base/'artifacts/linked/InventorEngineeringMcp.dll'
tests=base/'Tests/bin/Release/net10.0-windows/Tests.dll'
home=root/('profile'+pid)
os.environ['INVENTOR_ENGINEERING_HOME']=str(home)
def hashes(folder):
    return {f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in folder.iterdir() if f.is_file()}
def prepare():
    child=folder/'V12-reopen-control.iam'
    if mode=='merged':
        for name in ('SUP-LEGS.ipt','NOZ-N1.ipt'):
            part=win32com.client.Dispatch(a.Documents.Open(str(folder/name),True))
            try:
                part.PropertySets.Item('{32853F0F-3444-11D1-9E93-0060B03C1CA6}').ItemByPropId(5).Value='SharedTest'
                part.Save2(False)
            finally:part.Close(True)
        sub=win32com.client.Dispatch(a.Documents.Open(str(child),True))
        try:
            assert sub.Update2(False)
            sub.Save2(False)
        finally:sub.Close(True)
    if mode=='branch':
        carrier=win32com.client.Dispatch(a.Documents.Add(12291,'',True))
        try:
            carrier.ComponentDefinition.Occurrences.Add(str(child),a.TransientGeometry.CreateMatrix()).Grounded=True
            assert carrier.Update2(False)
            carrier.SaveAs(str(folder/'Carrier.iam'),False)
        finally:carrier.Close(True)
    asm=win32com.client.Dispatch(a.Documents.Add(12291,'',True))
    instance=asm.ComponentDefinition.Occurrences.Add(str(child),a.TransientGeometry.CreateMatrix())
    instance.Grounded=True
    if mode=='branch':
        offset=a.TransientGeometry.CreateMatrix()
        offset.SetTranslation(a.TransientGeometry.CreateVector(300,0,0))
        asm.ComponentDefinition.Occurrences.Add(str(folder/'Carrier.iam'),offset).Grounded=True
    if mode in ('multi','merged'):
        shift=a.TransientGeometry.CreateMatrix()
        shift.SetTranslation(a.TransientGeometry.CreateVector(300,0,0))
        second=asm.ComponentDefinition.Occurrences.Add(str(child),shift)
        second.Grounded=True
        asm.SaveAs(str(folder/'Parent.iam'),False)
        states=asm.ComponentDefinition.ModelStates
        states.MemberEditScope=57601
        alternate=states.Add('Single')
        alternate.Activate()
        second.Suppress()
        asm.Save2(False)
        states.Item(1).Activate()
    bom=asm.ComponentDefinition.BOM
    if mode=='merged':bom.SetPartNumberMergeSettings(True)
    bom.StructuredViewFirstLevelOnly=False
    bom.StructuredViewEnabled=True
    if mode in ('multi','merged'):
        bom.PartsOnlyViewEnabled=True
        bom.HideSuppressedComponentsInBOM=True
    assert asm.Update2(False)
    if mode in ('multi','merged'):asm.Save2(False)
    else:asm.SaveAs(str(folder/'Parent.iam'),False)
    structured=next(v for v in bom.BOMViews if v.ViewType==62466)
    print('rows',[(r.ItemNumber,r.ItemQuantity,r.ComponentDefinitions.Item(1).Document.DisplayName) for r in structured.BOMRows.Item(1).ChildRows])
    try:
        assert all(Path(x.FullFileName).parent==folder for x in asm.AllReferencedDocuments)
        p=next(win32com.client.Dispatch(x) for x in asm.AllReferencedDocuments if x.FullFileName.endswith('SUP-LEGS.ipt'))
        d=win32com.client.Dispatch(a.Documents.Add(12292,'',True))
        try:
            for i,(doc,typ) in enumerate([(asm,10764),(asm,10755),(asm,10754),(p,10764),(p,10755)]):
                d.ActiveSheet.DrawingViews.AddBaseView(doc,a.TransientGeometry.CreatePoint2d(6+11*(i%3),17-10*(i//3)),.015 if i<3 else .05,typ,32258)
            assert d.Update2(False)
            for _ in range(150):
                if all(v.IsUpdateComplete and v.UpToDate for v in d.ActiveSheet.DrawingViews):break
                time.sleep(.1)
            else: raise RuntimeError('view stale')
            sh=d.ActiveSheet
            view=sh.DrawingViews.Item(5)
            curves=view.DrawingCurves
            candidates=[]
            for curve in curves:
                s,e=curve.StartPoint,curve.EndPoint
                if s and e and abs(s.Y-e.Y)<1e-6:
                    candidates.extend([(s.X,curve,57857),(e.X,curve,57858)])
            left=min(candidates,key=lambda x:x[0])
            right=max(candidates,key=lambda x:x[0])
            first=sh.CreateGeometryIntent(left[1],left[2])
            last=sh.CreateGeometryIntent(right[1],right[2])
            dim=sh.DrawingDimensions.GeneralDimensions.AddLinear(
                a.TransientGeometry.CreatePoint2d(view.Position.X,view.Position.Y+2),first,last,60162)
            print('dim',dim.ModelValue,dim.Attached,dim.ModelValueOverridden,dim.HideValue)
            assert abs(dim.ModelValue-103)<1e-6 and d.Update2(False)
            d.SaveAs(str(folder/'Tank.idw'),False)
        finally:d.Close(True)
    finally:asm.Close(True)
if mode!='resume' and stage!='verify':
    old=a.SilentOperation
    try:
        a.SilentOperation=True
        prepare()
    finally:a.SilentOperation=old
if stage=='prepare':
    assert all(Path(doc.FullFileName).parent==folder for doc in a.Documents)
    print('Fixture ready for cold reopen')
    sys.exit(0)
if a.Documents.Count:
    assert all(Path(doc.FullFileName).parent==folder for doc in a.Documents)
    a.Documents.CloseAll(False)
assert not a.Documents.Count

original=hashes(folder)
def check_output(out):
    assert (out/'.ie-verified').exists() and not (out/'.ie-pending').exists()
    assert all(hashes(out)[k]==v for k,v in original.items() if k.endswith('.ipt') and k!='SUP-LEGS.ipt')
    d=win32com.client.Dispatch(a.Documents.Open(str(out/'Tank.idw'),True))
    try:
        assert all(Path(x.FullFileName).parent==out for x in d.AllReferencedDocuments)
        p=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if x.FullFileName.endswith('SUP-LEGS.ipt'))
        asm=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if x.FullFileName.endswith('Parent.iam'))
        assert abs(p.ComponentDefinition.Parameters.Item('d0').Value-110)<1e-6
        assert abs(asm.ComponentDefinition.MassProperties.Volume-(2 if mode in ('multi','merged','batch','branch') else 1)*358992.552852)<.01
        assert all(v.UpToDate and v.IsUpdateComplete for v in d.ActiveSheet.DrawingViews)
        dim=d.ActiveSheet.DrawingDimensions.Item(1)
        assert dim.Attached and not dim.ModelValueOverridden and abs(dim.ModelValue-110)<1e-6
        bom=next(v for v in asm.ComponentDefinition.BOM.BOMViews if v.ViewType==62466)
        if mode=='branch':
            assert bom.BOMRows.Count==2
            assert sorted(r.ChildRows.Count for r in bom.BOMRows)==[1,6]
        rows=next(r.ChildRows for r in bom.BOMRows if r.ChildRows.Count>=5)
        assert rows.Count==(5 if mode=='merged' else 6)
        leg=next(r for r in rows if any(r.ComponentDefinitions.Item(i).Document.FullFileName.endswith('SUP-LEGS.ipt') for i in range(1,r.ComponentDefinitions.Count+1)))
        assert leg.ItemQuantity==(5 if mode=='merged' else 4)
        assert bool(leg.Merged)==(mode=='merged')
        if mode in ('multi','merged','batch'):
            assert bom.BOMRows.Item(1).ItemQuantity==2
            parts=next(v for v in asm.ComponentDefinition.BOM.BOMViews if v.ViewType==62467)
            assert next(r for r in parts.BOMRows if any(r.ComponentDefinitions.Item(i).Document.FullFileName.endswith('SUP-LEGS.ipt') for i in range(1,r.ComponentDefinitions.Count+1))).ItemQuantity==(10 if mode=='merged' else 8)
        print('Independent dimension and BOM',dim.ModelValue,leg.ItemQuantity)
        assert d.ActiveSheet.DrawingViews.Count==5
        assert abs(d.ActiveSheet.DrawingViews.Item(5).Width-5.50)<1e-5
        assert abs(p.ComponentDefinition.MassProperties.Volume-4338.815629)<.001
        assert not any(doc.RequiresUpdate for doc in a.Documents)
        print('COM',p.ComponentDefinition.MassProperties.Volume,asm.ComponentDefinition.MassProperties.Volume)
    finally:d.Close(True)
    assert not a.Documents.Count
    print('PASS independent COM and unchanged sources')

def run(mode,location,phase):
    proc=sp.Popen(['dotnet',server.parent/'Linked.dll',mode,pid,location],stdin=sp.PIPE,stderr=sp.PIPE,text=True)
    try:
        line=proc.stderr.readline().strip()
        print(line)
        assert line.startswith('Private copies in ')
        out=Path(line.removeprefix('Private copies in '))
        assert out.parent==folder
        if phase=='interrupt':(root/'run.txt').write_text(out.name)
        os.environ['IE_TEST_PRIVATE_COPY']=str(out)
        msg=proc.stderr.readline()
        print(msg)
        assert msg.startswith('Ready')
        sp.run(['dotnet',tests,server,'--live',phase,home],check=True,timeout=140)
    finally:
        print(proc.communicate('stop\n',timeout=40)[1])
        assert original==hashes(folder)
    assert proc.returncode==0 and (phase=='interrupt' or a.Documents.Count==0)
    return out

if mode=='batch':
    cmd=['dotnet',server.parent/'Linked.dll','--batch',pid,folder]
    proc=sp.Popen(cmd,stdin=sp.PIPE,stderr=sp.PIPE,text=True)
    def advance():
        proc.stdin.write('next\n')
        proc.stdin.flush()
        return proc.stderr.readline().strip()
    prior={}
    try:
        for i in range(3):
            start=time.monotonic()
            line=advance() if i else proc.stderr.readline().strip()
            assert line.startswith('Private copies in '),line
            out=Path(line.removeprefix('Private copies in '))
            assert out.parent==folder and out not in prior
            if not i:
                assert proc.stderr.readline().startswith('Ready')
                assert advance()=='Not verified'
                contender=sp.run(cmd,input='stop\n',capture_output=True,text=True,timeout=12)
                assert contender.returncode==3 and 'Linked worker busy' in contender.stderr
                assert list(folder.glob('run-*'))==[out]
                print('Confirmed competing broker and premature advance rejected')
            os.environ['IE_TEST_PRIVATE_COPY']=str(out)
            sp.run(['dotnet',tests,server,'--live','warm' if i else 'multi',home],check=True,timeout=140)
            assert not a.Documents.Count
            check_output(out)
            assert not a.Documents.Count and original==hashes(folder)
            assert all(hashes(path)==snapshot for path,snapshot in prior.items())
            prior[out]=hashes(out)
            print('Batch job ms',round(1000*(time.monotonic()-start)))
        extra=folder/'extra.ipt'
        with extra.open('xb') as f:f.write(b'test')
        try:assert advance()=='Session advance refused'
        finally:extra.unlink()
        assert len(list(folder.glob('run-*')))==3
        assert proc.wait(20)==0
        print('Confirmed batch stopped on source drift')
    finally:
        if proc.poll() is None:proc.communicate('stop\n',timeout=40)
        assert hashes(folder)==original
elif mode in ('multi','merged','branch'):
    out=run('--copy-and-save',folder,mode)
else:
    if mode=='resume':
        failed=folder/(root/'run.txt').read_text()
        assert failed.parent==folder
    elif mode=='interrupt':
        failed=run('--test-pause-after-part',folder,'interrupt')
    else:
        failed=run('--test-fail-after-part',folder,'fault')
    snapshot=hashes(failed)
    assert '.ie-pending' in snapshot and '.ie-verified' not in snapshot
    assert [k for k,v in original.items() if snapshot[k]!=v]==['SUP-LEGS.ipt']
    print('Confirmed isolated partial save')
    if mode=='interrupt':sys.exit(0)
    time.sleep(2)
    out=run('--recover',failed,'nested')
    assert failed!=out and hashes(failed)==snapshot
if mode!="batch":check_output(out)

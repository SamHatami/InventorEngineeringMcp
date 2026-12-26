"""Site worker test only. Source is a generated six-part Tank benchmark."""
from pathlib import Path
import subprocess as sp
import os,hashlib,time,sys,shutil,tempfile
import win32com.client,win32process
if len(sys.argv)!=4 or not __debug__:
    raise RuntimeError("Expected owned PID, fixture source and scratch folder")
pid=str(int(sys.argv[1]))
a=win32com.client.GetActiveObject('Inventor.Application')
assert win32process.GetWindowThreadProcessId(a.MainFrameHWND)[1]==int(pid)
assert a.Ready and a.SoftwareVersion.DisplayVersion=='2027.2' and a.Documents.Count==0
base=Path(__file__).resolve().parents[1]
source=Path(sys.argv[2]).resolve()
root=Path(tempfile.mkdtemp(dir=Path(sys.argv[3]).resolve()))
folder=root/'input'
folder.mkdir()
names=['HEAD-BOTTOM','HEAD-TOP','NOZ-N1','SHELL-C1','SHELL-C2','SUP-LEGS']
for name in [x+'.ipt' for x in names]+['V12-reopen-control.iam']:
    shutil.copyfile(source/name,folder/name)
server=base/'artifacts/linked/InventorEngineeringMcp.dll'
tests=base/'Tests/bin/Release/net10.0-windows/Tests.dll'
home=root/('profile'+pid)
os.environ['INVENTOR_ENGINEERING_HOME']=str(home)
def hashes(folder):
    return {f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in folder.iterdir() if f.is_file()}
def prepare():
    asm=win32com.client.Dispatch(a.Documents.Open(str(next(folder.glob('*.iam'))),True))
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
            d.SaveAs(str(folder/'Tank.idw'),False)
        finally:d.Close(True)
    finally:asm.Close(True)
if not (folder/'Tank.idw').exists():prepare()
original=hashes(folder)
proc=sp.Popen(['dotnet',server.parent/'Linked.dll','--copy-and-save',pid,folder],stdin=sp.PIPE,stderr=sp.PIPE,text=True)
try:
    location=proc.stderr.readline().strip()
    print(location)
    assert location.startswith('Private copies in ')
    out=Path(location.removeprefix('Private copies in '))
    assert out.parent==folder
    os.environ['IE_TEST_PRIVATE_COPY']=str(out)
    msg=proc.stderr.readline()
    print(msg)
    assert msg.startswith('Ready')
    sp.run(['dotnet',tests,server,'--live','linked',home],check=True,timeout=140)
finally:
    print(proc.communicate('stop\n',timeout=40)[1])
    assert original==hashes(folder)
assert proc.returncode==0 and a.Documents.Count==0
assert all(hashes(out)[k]==v for k,v in original.items() if k.endswith('.ipt') and k!='SUP-LEGS.ipt')
d=win32com.client.Dispatch(a.Documents.Open(str(out/'Tank.idw'),True))
try:
    assert all(Path(x.FullFileName).parent==out for x in d.AllReferencedDocuments)
    p=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if x.FullFileName.endswith('SUP-LEGS.ipt'))
    asm=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if x.FullFileName.endswith('.iam'))
    assert abs(p.ComponentDefinition.Parameters.Item('d0').Value-110)<1e-6
    assert abs(asm.ComponentDefinition.MassProperties.Volume-358992.552852)<.01
    assert all(v.UpToDate and v.IsUpdateComplete for v in d.ActiveSheet.DrawingViews)
    assert d.ActiveSheet.DrawingViews.Count==5
    assert abs(d.ActiveSheet.DrawingViews.Item(5).Width-5.50)<1e-5
    assert abs(p.ComponentDefinition.MassProperties.Volume-4338.815629)<.001
    assert not any(doc.RequiresUpdate for doc in a.Documents)
    print('COM',p.ComponentDefinition.MassProperties.Volume,asm.ComponentDefinition.MassProperties.Volume)
finally:d.Close(True)
assert not a.Documents.Count
print('PASS independent COM and unchanged sources')

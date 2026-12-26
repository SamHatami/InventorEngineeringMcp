"""Disposable COM fixture only. Invoke through the site's private Inventor worker."""
import os
from pathlib import Path
import subprocess as sp
import sys
import tempfile
import time
import win32com.client
import win32process

if not __debug__ or len(sys.argv)!=3:
    raise RuntimeError("Use python native/test_broker.py OWNED_PID SCRATCH_DIRECTORY")
pid=str(int(sys.argv[1]))
root=Path(tempfile.mkdtemp(dir=Path(sys.argv[2]).resolve()))
folder=root/'fixtures'
folder.mkdir()
a=win32com.client.GetActiveObject('Inventor.Application')
assert win32process.GetWindowThreadProcessId(a.MainFrameHWND)[1]==int(pid)
assert a.Ready and a.Documents.Count==0 and a.SoftwareVersion.DisplayVersion=='2027.2'
base=Path(__file__).resolve().parents[1]
server=base/'artifacts/server/InventorEngineeringMcp.dll'
tests=base/'Tests/bin/Release/net10.0-windows/Tests.dll'

home=root/('profile'+pid)
os.environ['INVENTOR_ENGINEERING_HOME']=str(home)
def check(phase):
    proc=sp.Popen(['dotnet',server,'--broker',pid,folder]+(['--allow-writes'] if phase=='part' else []),stdin=sp.PIPE,stderr=sp.PIPE,text=True)
    try:
        msg=proc.stderr.readline()
        print(msg)
        assert msg.startswith('Ready')
        sp.run(['dotnet',tests,server,'--live',phase,home],check=True,timeout=140)
    except Exception:
        if phase=='part': print('failed COM',val(d),d.Dirty,d.RequiresUpdate)
        raise
    finally:
        print(proc.communicate('stop\n',timeout=40)[1])
    assert proc.returncode==0
    time.sleep(2)
part=folder/'Test.ipt'
asm=folder/'Test.iam'
if not part.exists():
    d=win32com.client.Dispatch(a.Documents.Add(12290,'',True))
    d.ComponentDefinition.Parameters.UserParameters.AddByExpression('ProbeLength','12 mm','mm')
    d.Update()
    d.SaveAs(str(part),False)
    d.Close(True)
if not asm.exists():
    d=win32com.client.Dispatch(a.Documents.Add(12291,'',True))
    for i in range(51):
        oc=d.ComponentDefinition.Occurrences.Add(str(part),a.TransientGeometry.CreateMatrix())
        oc.Grounded=True
    d.Update()
    d.SaveAs(str(asm),False)
    d.Close(True)
d=a.Documents.Open(str(asm),True)
try:check('assembly')
finally:d.Close(True)
d=win32com.client.Dispatch(a.Documents.Open(str(part),True))
def val(d):return d.ComponentDefinition.Parameters.UserParameters.Item('ProbeLength').Value
assert abs(val(d)-1.2)<1e-8
check('part')
print('COM',val(d),d.Dirty,d.RequiresUpdate)
assert abs(val(d)-2.5)<1e-8 and d.Dirty and not d.RequiresUpdate
d.Close(True)
d=win32com.client.Dispatch(a.Documents.Open(str(part),True))
assert abs(val(d)-1.2)<1e-8
d.Close(True)
print('PASS verified disk unchanged and zero open docs',a.Documents.Count)
assert a.Documents.Count==0

"""Site-only, fixed Tank command on a verified private host. No command strings from MCP."""
from pathlib import Path
import hashlib,json,sys,time,subprocess,os
import win32api,pywintypes,win32com.client,win32process,win32gui,win32con,threading

if not __debug__:raise RuntimeError('Assertions required')
pid=int(sys.argv[1])
root=Path(sys.argv[2]).resolve()
assert not any(root.iterdir())
app=win32com.client.GetActiveObject('Inventor.Application')
assert win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1]==pid
handle=win32api.OpenProcess(win32con.PROCESS_QUERY_INFORMATION|win32con.PROCESS_VM_READ,False,pid)
try:exe=Path(win32process.GetModuleFileNameEx(handle,0))
finally:handle.Close()
assert exe==Path(r'C:\Program Files\Autodesk\Inventor 2027\Bin\Inventor.exe')
info=win32api.GetFileVersionInfo(str(exe),chr(92))
build='.'.join(str((info[key]>>shift)&65535) for key in ('FileVersionMS','FileVersionLS') for shift in (16,0))
assert build=='31.20.33400.0'
assert app.Ready and app.SoftwareVersion.DisplayVersion=='2027.2' and not app.Documents.Count
assert app.ApplicationAddIns.ItemById('{E7B58B01-4470-4E80-99AA-2A62C6A31027}').Activated
path=root/'trial.ipt'
d=win32com.client.Dispatch(app.Documents.Add(12290,'',True))
def read():
    return round(d.ComponentDefinition.Parameters.UserParameters.Item('LengthProbe').Value*10,6)
try:
    d.ComponentDefinition.Parameters.UserParameters.AddByExpression('LengthProbe','12 mm','mm')
    assert d.Update2(False)
    d.SaveAs(str(path),False)
    digest=hashlib.sha256(path.read_bytes()).digest()
    manager=app.TransactionManager
    values=[read()]
    for cancel in (True,False):
        t=manager.StartTransaction(d,'Disposable edit')
        try:
            d.ComponentDefinition.Parameters.UserParameters.Item('LengthProbe').Expression='25 mm'
            assert d.Update2(False) and read()==25
        except BaseException:
            t.Abort()
            raise
        if cancel:t.Abort()
        else:t.End()
        values.append(read())
    manager.UndoTransaction()
    values.append(read())
    manager.RedoTransaction()
    values.append(read())
    assert values==[12,12,25,12,25],values
    print('Transaction values',values,flush=True)
finally:d.Close(True)
d=win32com.client.Dispatch(app.Documents.Open(str(path),True))
try:
    values.append(read())
    assert values[-1]==12 and not d.Dirty and hashlib.sha256(path.read_bytes()).digest()==digest
    button=app.CommandManager.ControlDefinitions.Item('Sovelia.Tank.Rewrite.NewTank')
    assert button.Enabled
    def pane():
        return next((w for w in app.UserInterfaceManager.DockableWindows if w.InternalName.lower()=='sovelia.tank.rewrite.editor'),None)
    assert not pane() or not pane().Visible
    def answer_close(assembly,answer):
        assert win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1]==pid
        assert app.Documents.Count==2 and Path(d.FullFileName).resolve()==path
        assert not assembly.FullFileName and assembly.DocumentType==12291 and assembly.Dirty
        clicked=[]
        def respond(choice):
            until=time.monotonic()+20
            def handle(hwnd,_):
                if clicked or win32process.GetWindowThreadProcessId(hwnd)[1]!=pid:return
                if win32gui.GetClassName(hwnd)!='#32770' or win32gui.GetWindowText(hwnd)!='Sovelia Tank':return
                texts=[]
                def collect(child,_):
                    if win32gui.GetClassName(child)=='Static':
                        texts.append(win32gui.GetDlgItemText(hwnd,win32gui.GetDlgCtrlID(child)))
                win32gui.EnumChildWindows(hwnd,collect,None)
                if 'This document has unapplied Sovelia Tank changes. Close and discard them?' not in texts:return
                target=win32gui.GetDlgItem(hwnd,choice)
                if win32gui.GetClassName(target)=='Button':
                    win32gui.PostMessage(target,win32con.BM_CLICK,0,0)
                    clicked.append(choice)
            while time.monotonic()<until and not clicked:
                win32gui.EnumWindows(handle,None)
                time.sleep(.1)
        watcher=threading.Thread(target=respond,args=(answer,))
        checkpoint=root/'owned-close.json'
        checkpoint.write_text(json.dumps([pid,os.getpid(),int(app.MainFrameHWND),str(path),digest.hex()]))
        suppress='--hold-close' in sys.argv[3:]
        if not suppress:watcher.start()
        try:assembly.Close(True)
        except pywintypes.com_error:
            if answer!=win32con.IDNO:raise
        finally:
            checkpoint.unlink()
            if not suppress:watcher.join()
        assert clicked==[answer]

    assembly=None
    try:
        button.Execute2(True)
        deadline=time.monotonic()+20
        while time.monotonic()<deadline and app.Documents.Count!=2:time.sleep(.15)
        assert app.Documents.Count==2 and Path(d.FullFileName).resolve()==path
        new=app.ActiveDocument
        assert new.DocumentType==12291 and not new.FullFileName and new.Dirty
        assembly=new
        while time.monotonic()<deadline and not (pane() and pane().Visible):time.sleep(.15)
        assert pane() and pane().Visible
        pane().Visible=False
        assert not pane().Visible and not d.Dirty
        print('Tank private unsaved assembly and pane verified',flush=True)
        answer_close(assembly,win32con.IDNO)
        assert app.Documents.Count==2 and assembly.Dirty
        print('Verified cancel close',flush=True)
    finally:
        if assembly is not None and app.Documents.Count==2:
            answer_close(assembly,win32con.IDYES)
    assert app.Documents.Count==1 and not d.Dirty
    print('Verified discard',flush=True)
finally:d.Close(True)
assert not app.Documents.Count and hashlib.sha256(path.read_bytes()).digest()==digest
(root/'lifecycle.json').write_text(json.dumps(dict(build=build,command='NewTank',cancelledClose=True,confirmedDiscard=True,valuesMm=values,openDocuments=0,unchanged=True)))
base=Path(__file__).resolve().parents[1]
subprocess.run(['dotnet',base/'Tests/bin/Release/net10.0-windows/Tests.dll',
                base/'artifacts/server/InventorEngineeringMcp.dll','--lifecycle',root/'lifecycle.json'],
               check=True,timeout=30,env={**os.environ,'INVENTOR_ENGINEERING_HOME':str(root/'profile')})
print('PASS lifecycle')

"""Site-only, fixed Tank command on a verified private host. No command strings from MCP."""
from pathlib import Path
import hashlib,json,sys,time
import pywintypes,win32com.client,win32process,win32gui,win32con,threading

if not __debug__:raise RuntimeError('Assertions required')
pid=int(sys.argv[1])
root=Path(sys.argv[2]).resolve()
assert not any(root.iterdir())
app=win32com.client.GetActiveObject('Inventor.Application')
assert win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1]==pid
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
    button.Execute2(True)
    deadline=time.monotonic()+20
    while time.monotonic()<deadline and not (pane() and pane().Visible):time.sleep(.15)
    assert app.Documents.Count==2 and pane() and pane().Visible
    assembly=app.ActiveDocument
    assert assembly.DocumentType==12291 and not assembly.FullFileName and assembly.Dirty
    pane().Visible=False
    assert not pane().Visible and not d.Dirty
    print('Tank private unsaved assembly and pane verified',flush=True)
    for answer in (win32con.IDNO,win32con.IDYES):
        assert app.Documents.Count==2 and not assembly.FullFileName and assembly.Dirty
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
        watcher.start()
        try:assembly.Close(True)
        except pywintypes.com_error:
            if answer!=win32con.IDNO:raise
        watcher.join()
        assert clicked==[answer]
        assert app.Documents.Count==(2 if answer==win32con.IDNO else 1)
        print('Verified close answer',answer,flush=True)
finally:d.Close(True)
assert not app.Documents.Count and hashlib.sha256(path.read_bytes()).digest()==digest
(root/'lifecycle.json').write_text(json.dumps(dict(command='NewTank',cancelledClose=True,confirmedDiscard=True,valuesMm=values,openDocuments=0,unchanged=True)))
print('PASS lifecycle')

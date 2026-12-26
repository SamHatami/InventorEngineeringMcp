"""Run within a licensed, exclusive site worker with an external timeout."""
import argparse
import gc
import hashlib
import os
import json
from pathlib import Path
import subprocess as sp
import sys
import tempfile
import time
import win32com.client
import win32process

native = Path(__file__).resolve().parent
exe = Path(r'C:\Program Files\Autodesk\Inventor 2027\Bin\Inventor.exe')
parser = argparse.ArgumentParser()
parser.add_argument('source', type=Path)
parser.add_argument('scratch', type=Path)
parser.add_argument('--include-host-loss', action='store_true')
parser.add_argument('--case',choices=('branch','merged','multi','nested','flat','standard','lifecycle','close-timeout'))
parser.add_argument('--paired-batch',action='store_true')
parser.add_argument('--benchmark-repeats',type=int,choices=range(1,11))
args = parser.parse_args()
if not __debug__ or not exe.is_file():
    raise RuntimeError('Requires Python assertions and Inventor 2027')
if not args.paired_batch and not args.benchmark_repeats and args.case in (None,'standard'):
    artifacts=native.parent/'artifacts'
    binaries=[artifacts/name/'InventorEngineeringMcp.dll' for name in ('linked','server')]
    if len({hashlib.sha256(p.read_bytes()).digest() for p in binaries})!=1:
        raise RuntimeError('Publish matching linked and standard server builds before launching Inventor')
root = Path(tempfile.mkdtemp(dir=args.scratch.resolve()))
print('Run directory', root, flush=True)
results = []

def idle():
    check = sp.run(['pwsh','-NoProfile','-Command',
        'if(Get-Process -Name Inventor -ErrorAction SilentlyContinue){exit 1} else {exit 0}'])
    if check.returncode:
        raise RuntimeError('Another Inventor process exists')

def connect(proc):
    for _ in range(90):
        assert proc.poll() is None
        try:
            app = win32com.client.GetActiveObject('Inventor.Application')
            if win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1] == proc.pid and app.Ready:
                return app
        except Exception:
            pass
        time.sleep(1)
    raise TimeoutError('Private host did not become ready')

def check_loss(proc, app, scratch, client):
    deadline = time.monotonic()+120
    while time.monotonic()<deadline and client.poll() is None:
        location = scratch/'run.txt'
        if location.exists():
            copy = (scratch/'input'/location.read_text()).resolve()
            assert copy.parent == scratch/'input' and copy.name.startswith('run-')
            signal = copy/'.test-checkpoint'
            if signal.exists() and signal.read_text()==str(proc.pid):
                assert (copy/'.ie-pending').is_file() and not (copy/'.ie-verified').exists()
                expected = {p.resolve() for p in copy.iterdir() if p.suffix.lower() in ('.iam','.ipt','.idw')}
                assert win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1]==proc.pid
                assert len(expected)==9 and {Path(d.FullFileName).resolve() for d in app.Documents}==expected
                assert Path(app.ActiveDocument.FullFileName).resolve() == copy/'Tank.idw'
                assert proc.poll() is None
                # Only this launcher owns the process handle. Never terminate by name or supplied PID.
                proc.kill()
                assert proc.wait(20)!=0
                print('Confirmed private Inventor exit after IPT save',flush=True)
                return
        time.sleep(.2)
    raise RuntimeError('Checkpoint not reached')

def run(case, scratch, stage="verify"):
    idle()
    started=time.monotonic()
    info=sp.STARTUPINFO()
    info.dwFlags|=sp.STARTF_USESHOWWINDOW
    info.wShowWindow=sp.SW_HIDE
    proc=sp.Popen([exe],startupinfo=info)
    app=None
    ok=False
    try:
        app=connect(proc)
        assert app.SoftwareVersion.DisplayVersion=='2027.2' and not app.Documents.Count
        time.sleep(8)
        print("Private host ready",proc.pid,flush=True)
        window=int(app.MainFrameHWND)
        script={'close-timeout':'test_lifecycle.py','lifecycle':'test_lifecycle.py','standard':'test_broker.py','flat':'test_linked.py'}.get(case,'test_nested.py')
        argv=[sys.executable,'-X','utf8','-u',native/script,str(proc.pid)]
        if case not in ('standard','lifecycle','close-timeout'):
            argv.append(args.source.resolve())
        argv.append(scratch)
        if case=='close-timeout':argv.append('--hold-close')
        if script=='test_nested.py':
            argv.append(case)
        print('Running',case,stage,proc.pid,flush=True)
        client=sp.Popen(argv,env={**os.environ,'IE_REGRESSION_STAGE':stage})
        deliberate = case=='interrupt' and stage=='verify'
        if deliberate:
            check_loss(proc,app,scratch,client)
        if case in ('lifecycle','close-timeout'):
            checkpoint=scratch/'owned-close.json'
            deadline=time.monotonic()+180
            seen=None
            while client.poll() is None and time.monotonic()<deadline:
                if checkpoint.exists():
                    if seen is None:seen=time.monotonic()
                    if time.monotonic()-seen>(6 if case=='close-timeout' else 35):break
                else:seen=None
                time.sleep(.2)
        try:assert client.wait(0 if case in ('lifecycle','close-timeout') else 220)==0
        except sp.TimeoutExpired:
            client.kill()
            client.wait(10)
            if case not in ('lifecycle','close-timeout') or not checkpoint.is_file():raise
            # The owned client attests to exactly our test IPT and new unsaved assembly
            # immediately before Close. A blocked modal call cannot answer COM queries.
            part=scratch/'trial.ipt'
            assert json.loads(checkpoint.read_text())==[proc.pid,client.pid,window,str(part),hashlib.sha256(part.read_bytes()).hexdigest()]
            assert proc.poll() is None and win32process.GetWindowThreadProcessId(window)[1]==proc.pid
            proc.kill()
            assert proc.wait(20)!=0
            print('Recovered owned private close timeout',flush=True)
            if case!='close-timeout':raise
            ok=True
            return
        assert case!='close-timeout','Expected a deliberately blocked close'
        if case!='interrupt' and stage=='verify':
            assert not app.Documents.Count
        ok=True
    finally:
        if app is not None and proc.poll() is None:
            assert win32process.GetWindowThreadProcessId(app.MainFrameHWND)[1]==proc.pid
            if app.Documents.Count:
                assert all(d.FullFileName and Path(d.FullFileName).resolve().is_relative_to(root) for d in app.Documents)
                app.Documents.CloseAll(False)
            assert all(d.FullFileName and Path(d.FullFileName).resolve().is_relative_to(root) for d in app.Documents)
            if not app.Documents.Count:
                app.SilentOperation=False
                time.sleep(2)
            else:
                app.SilentOperation=True
            app.Quit()
            app=None
            gc.collect()
            proc.wait(90)
        idle()
        expected_loss = (case=='interrupt' and stage=='verify') or case=='close-timeout'
        ok=ok and (proc.returncode!=0 if expected_loss else proc.returncode==0)
        results.append(dict(case=case,stage=stage,passed=ok,exitCode=proc.returncode,
                            expectedLoss=expected_loss,seconds=round(time.monotonic()-started,2)))
        (root/'results.json').write_text(json.dumps(results,indent=2))
    if not ok:
        raise RuntimeError(f"Unexpected {case} host exit {proc.returncode}")
    time.sleep(3)

def hashes(folder):
    return {p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in folder.iterdir()
            if p.is_file() and p.suffix.lower() in ('.ipt','.iam','.idw')}

baseline=hashes(args.source)
if args.case in ('lifecycle','close-timeout'):
    private=root/'lifecycle'
    private.mkdir()
    run(args.case,private)
    assert results[-1]['passed']
    assert hashes(args.source)==baseline
    print('PASS',results)
    sys.exit(0)
if args.include_host_loss:
    private=root/'host-loss'
    private.mkdir()
    run('interrupt',private,'prepare')
    originals=hashes(private/'input')
    run('interrupt',private)
    assert hashes(private/'input')==originals
    run('resume',private)
    pending=private/'input'/(private/'run.txt').read_text()
    assert pending.parent==private/'input' and pending.name.startswith('run-')
    sp.run([sys.executable,'-X','utf8','-u',native/'managed.py',private,pending],check=True,timeout=300)
    idle()
    assert hashes(private/'input')==originals
    assert hashes(args.source)==baseline
if args.paired_batch or args.benchmark_repeats:
    import shutil
    trials=['multi']*3+['batch'] if args.paired_batch else [args.case or 'multi']*args.benchmark_repeats
    for i,trial in enumerate(trials):
        dest=root/str(i)/'input'
        dest.mkdir(parents=True)
        for name in baseline:shutil.copyfile(args.source/name,dest/name)
        assert hashes(dest)==baseline
        assert args.case in (None,'merged','multi')
        run(trial,dest.parent)
        assert hashes(args.source)==baseline
    print('PASS',results)
    sys.exit(0)
for case in ('branch','merged','multi','nested','flat','standard'):
    if args.case and case!=args.case:continue
    scratch=root/case
    scratch.mkdir()
    if case in ('branch','nested','multi','merged'):
        run(case,scratch,'prepare')
    run(case,scratch)
    assert hashes(args.source)==baseline
print('PASS',results)

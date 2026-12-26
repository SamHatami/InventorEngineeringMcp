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

def inspect(app,out,report):
    drawing=next(out.glob('*.idw'))
    d=win32com.client.Dispatch(app.Documents.Open(str(drawing),True))
    try:
        assert all(Path(x.FullFileName).parent==out for x in d.AllReferencedDocuments)
        a=next(win32com.client.Dispatch(x) for x in d.AllReferencedDocuments if x.FullFileName.lower().endswith('.iam'))
        assert report['assemblies']==1 and report['parts']==len(list(out.glob('*.ipt')))
        assert report['occurrences']==a.ComponentDefinition.Occurrences.Count
        assert report['leafOccurrences']==a.ComponentDefinition.Occurrences.AllLeafOccurrences.Count
        assert report['sheets']==d.Sheets.Count
        assert report['views']==sum(sh.DrawingViews.Count for sh in d.Sheets)>0
        assert report['dimensions']==sum(sh.DrawingDimensions.Count for sh in d.Sheets)
        assert report['detached']==sum(not dim.Attached for sh in d.Sheets for dim in sh.DrawingDimensions)
    finally:d.Close(True)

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
            client=sp.run(['dotnet',tests,server,'--live',phase,home],stdout=sp.PIPE,text=True,timeout=160)
            assert client.returncode==0
            assert not app.Documents.Count
            if phase=='project':
                report=next(json.loads(x) for x in client.stdout.splitlines() if x.startswith('{"assemblies"'))
                print(case,report,flush=True)
                inspect(app,out,report)
                assert hashes(out)==baseline and not (out/'.ie-verified').exists()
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
    results.append(dict(case=case,seconds=round(time.monotonic()-started,2),exitCode=p.returncode,inventory=report))
    (work/'results.json').write_text(json.dumps(results,indent=2))
    print('PASS',case,flush=True)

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

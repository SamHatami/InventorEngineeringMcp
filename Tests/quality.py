"""Independent stdio quality fixture. Run after publishing Server. No CAD access."""
import json,os,re,subprocess,sys,tempfile
from pathlib import Path

if not __debug__:raise RuntimeError('Assertions required')
root=Path(__file__).resolve().parents[1]
cases=[
    ('T2','d.Update2(true);','if(!d.Update2(false)) return;'),
    ('T2','d?.Update2(true);','if(d?.Update2(false)!=true) return;'),
    ('R1','d?.Rebuild2(true);','if(d?.Rebuild2(false)!=true) return;'),
    ('T1','m?.StartTransaction((_Document)d,"test");','var tx=m?.StartTransaction((_Document)d,"test"); tx?.Abort();'),
    ('H2','d?.Close(true);','d?.Close(false);'),
    ('F2','d.Save2();','d.Save2(false);'),
    ('T1','m.StartTransaction((_Document)d,"test");','var tx=m.StartTransaction((_Document)d,"test"); tx.Abort();'),
    ('H1','Task.Run(()=>d.DisplayName);','var n=d.DisplayName; Task.Run(()=>n);'),
    ('H1','Task.Run(()=>d?.DisplayName);','var n=d?.DisplayName; Task.Run(()=>n);'),
    ('H2','d.Close(true);','d.Close(false);'),
    ('V1','b.OnExecute+=x=>{};','b.OnExecute+=h;b.OnExecute-=h;')
]
cases+=[
    ["R1","d.Rebuild2(false);","var result=d.Rebuild2(false);"],
    ["R2","u.CompatibleUnits(\"1 mm\",\"mm\",\"2 mm\",\"mm\");","var result=u.CompatibleUnits(\"1 mm\",\"mm\",\"2 mm\",\"mm\");"],
    ["R3","u.IsExpressionValid(\"1 mm\",\"mm\");","var result=u.IsExpressionValid(\"1 mm\",\"mm\");"],
    ["R4","u.ConvertUnits(3,\"mm\",\"cm\");","var result=u.ConvertUnits(3,\"mm\",\"cm\");"],
    ["R5","u.GetValueFromExpression(\"1 mm\",\"mm\");","var result=u.GetValueFromExpression(\"1 mm\",\"mm\");"],
    ["R6","u.GetLocaleCorrectedExpression(\"1 mm\",\"mm\");","var result=u.GetLocaleCorrectedExpression(\"1 mm\",\"mm\");"],
    ["R7","k.CreateKeyContext();","var result=k.CreateKeyContext();"],
    ["R8","r.Copy(body);","var result=r.Copy(body);"],
    ["R9","r.CreateIntersectionWithPlane(body,plane);","var result=r.CreateIntersectionWithPlane(body,plane);"],
    ["R10","ac.AnalyzeInterference(objects);","var result=ac.AnalyzeInterference(objects);"],
    ["R11","matrix.IsEqualTo(other,0.001);","var result=matrix.IsEqualTo(other,0.001);"],
    ["R12","p.DistanceTo(q);","var result=p.DistanceTo(q);"],
    ["R13","measures.GetLoopLength(loop);","var result=measures.GetLoopLength(loop);"],
    ["R14","fm.GetLastActiveModelState(\"test.iam\");","var result=fm.GetLastActiveModelState(\"test.iam\");"],
    ["R15","fm.GetModelStates(\"test.iam\");","var result=fm.GetModelStates(\"test.iam\");"],
    ["R16","matrix.Copy();","var result=matrix.Copy();"],
    ["R17","p.VectorTo(q);","var result=p.VectorTo(q);"],
    ["R18","r.CreateSolidBlock(box);","var result=r.CreateSolidBlock(box);"],
    ["R19","docs.Open(\"trial.ipt\",false);","docs.Open(\"trial.ipt\",true);"],
    ["R20","docs.OpenWithOptions(\"trial.ipt\",options,false);","docs.OpenWithOptions(\"trial.ipt\",options,true);"],
    ["R21","occ.Replace(\"p.ipt\",true);","occ.Replace(\"p.ipt\",false);"],
    ["R22","docs.CloseAll(false);","docs.CloseAll(true);"],
    ["R23","app.Quit();","var ready=app.Ready;"],
    ["R24","occ.SetTransformWithoutConstraints(matrix);","var placed=occ.Transformation;"]
]
signature='using Inventor; using System.Threading.Tasks; class Fixture {void Run(Document d, TransactionManager m, ButtonDefinition b,ButtonDefinitionSink_OnExecuteEventHandler h,UnitsOfMeasure u, ReferenceKeyManager k, TransientBRep r, SurfaceBody body, Plane plane, AssemblyComponentDefinition ac, ObjectCollection objects, Matrix matrix, Matrix other, Inventor.Point p, Inventor.Point q, MeasureTools measures, EdgeLoop loop, Inventor.FileManager fm, Box box, Documents docs, NameValueMap options, ComponentOccurrence occ, Application app){'
with tempfile.TemporaryDirectory() as home:
    p=subprocess.Popen(['dotnet',Path(sys.argv[1]) if len(sys.argv)>1 else root/'artifacts/server/InventorEngineeringMcp.dll'],text=True,
        encoding='utf8',stdin=subprocess.PIPE,stdout=subprocess.PIPE,env={**os.environ,'INVENTOR_ENGINEERING_HOME':home,'INVENTOR_ENGINEERING_SYNC':'bundled'})
    sequence=0
    def send(method,params,notify=False):
        global sequence
        sequence+=1
        frame=dict(jsonrpc='2.0',method=method,params=params)
        if not notify:frame['id']=sequence
        p.stdin.write(json.dumps(frame)+'\n')
        p.stdin.flush()
        if notify:return
        while True:
            result=json.loads(p.stdout.readline())
            if result.get('id')==sequence:return result['result']
    scores={}
    try:
        send('initialize',dict(protocolVersion='2025-06-18',capabilities={},clientInfo=dict(name='quality',version='1')))
        send('notifications/initialized',{},True)
        def call(name,**args):
            result=send('tools/call',dict(name=name,arguments=args))
            assert not result.get('isError'),result
            return result['content'][0]['text']
        trialData=json.loads((root/'knowledge/measurements.json').read_text(encoding='utf8'))
        assert len(trialData['trials'])==50
        for group in {t['operation'] for t in trialData['trials']}:
            rows=json.loads(call('performance_evidence',query=group))['micro']
            assert len(rows)==10
            for row in rows:
                assert row['trial'] in trialData['trials']
                for side in ('baseline','candidate'):
                    samples=row['trial'][side+'Ms']
                    assert len(samples)==5 and min(samples)>0
                    assert row['statistics'][side]['medianMs']==sorted(samples)[2]
        versions=call('inventor_versions')
        policy=(root/'knowledge/api-practices.md').read_text(encoding='utf8')
        members=re.findall(r'^\| (A\d+) .*?\[(\w+)\.(\w+)\]\(',policy,re.M)
        assert len(members)==32
        for year in (2026,2027):
            for rule,owner,member in members:
                doc=json.loads(call('api_reference',year=year,type=owner,member=member))
                assert doc['year']==year and any(
                    e['name']==owner+'.'+member and e['summary'] and
                    any(s.startswith(rule+' ') for s in e['policy'])
                    for e in doc['entries']),(year,rule,owner,member)
            task=json.loads(call('consult_inventor',task='controlled-review-marker',year=year))['consultationId']
            observed=dict(truePositive=0,falsePositive=0,falseNegative=0,trueNegative=0,withSource=0,errors=0)
            for rule,bad,good in cases:
                for expect,body in ((True,bad),(False,good)):
                    text=call('review_csharp',year=year,source=signature+body+'}}',consultationId=task)
                    if 'Compilation errors: 0.' not in text:observed['errors']+=1
                    found=re.findall(r'^L\d+ ([A-Z]\d+): (.+)$',text,re.M)
                    if ('Compilation errors: 0.' not in text or bool(found)!=expect or (expect and found[0][0]!=rule)):
                        print(year,rule,text.splitlines()[:3],file=sys.stderr)
                    if expect:
                        observed['truePositive' if any(r==rule for r,_ in found) else 'falseNegative']+=1
                    elif not found:observed['trueNegative']+=1
                    observed['falsePositive']+=sum(not expect or r!=rule for r,_ in found)
                    observed['withSource']+=sum('https://help.autodesk.com/' in msg for _,msg in found)
            usage=json.loads(call('adoption_report',year=year))
            assert usage['reviews']==usage['bound']==usage['linked']==2*len(cases)
            assert usage['consultations']==1 and sum(r['count'] for r in usage['decisions'])==len(cases)
            scores[str(year)]=observed
        print(json.dumps(dict(versions=versions,metrics=scores),indent=2))
        assert all(m==dict(truePositive=len(cases),trueNegative=len(cases),falsePositive=0,falseNegative=0,
                           withSource=len(cases),errors=0) for m in scores.values())
    finally:
        p.stdin.close()
        try:p.wait(15)
        except subprocess.TimeoutExpired:
            p.kill()
            p.wait()
            raise
    import sqlite3
    with sqlite3.connect(Path(home)/'contributions.db') as db:
        data=' '.join(db.iterdump())
        assert 'controlled-review-marker' not in data and 'class Fixture' not in data
    db.close()

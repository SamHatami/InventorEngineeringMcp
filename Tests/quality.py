"""Independent stdio quality fixture. Run after publishing Server. No CAD access."""
import json,os,re,subprocess,sys,tempfile
from pathlib import Path

if not __debug__:raise RuntimeError('Assertions required')
root=Path(__file__).resolve().parents[1]
cases=[
    ('T2','d.Update2(true);','if(!d.Update2(false)) return;'),
    ('F2','d.Save2();','d.Save2(false);'),
    ('T1','m.StartTransaction((_Document)d,"test");','var tx=m.StartTransaction((_Document)d,"test"); tx.Abort();'),
    ('H1','Task.Run(()=>d.DisplayName);','var n=d.DisplayName; Task.Run(()=>n);'),
    ('H1','Task.Run(()=>d?.DisplayName);','var n=d?.DisplayName; Task.Run(()=>n);'),
    ('H2','d.Close(true);','d.Close(false);'),
    ('V1','b.OnExecute+=x=>{};','b.OnExecute+=h;b.OnExecute-=h;')
]
signature='using Inventor; using System.Threading.Tasks; class Fixture {void Run(Document d, TransactionManager m, ButtonDefinition b,ButtonDefinitionSink_OnExecuteEventHandler h){'
with tempfile.TemporaryDirectory() as home:
    p=subprocess.Popen(['dotnet',root/'artifacts/server/InventorEngineeringMcp.dll'],text=True,
        encoding='utf8',stdin=subprocess.PIPE,stdout=subprocess.PIPE,env={**os.environ,'INVENTOR_ENGINEERING_HOME':home})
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
        versions=call('inventor_versions')
        for year in (2026,2027):
            observed=dict(truePositive=0,falsePositive=0,falseNegative=0,trueNegative=0,withSource=0,errors=0)
            for rule,bad,good in cases:
                for expect,body in ((True,bad),(False,good)):
                    text=call('review_csharp',year=year,source=signature+body+'}}')
                    if 'Compilation errors: 0.' not in text:observed['errors']+=1
                    found=re.findall(r'^L\d+ ([A-Z]\d+): (.+)$',text,re.M)
                    if expect:
                        observed['truePositive' if any(r==rule for r,_ in found) else 'falseNegative']+=1
                    elif not found:observed['trueNegative']+=1
                    observed['falsePositive']+=sum(not expect or r!=rule for r,_ in found)
                    observed['withSource']+=sum('https://help.autodesk.com/' in msg for _,msg in found)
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

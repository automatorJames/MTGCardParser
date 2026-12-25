"""Each bot report of games played to win, judged: the play the bot made and the better one, both played out by strong players.
judge.py [parallel=3] [strong=80] [cores=16] [only=PART,PART] [data=C:/tmp/pt/data/] [server=C:/tmp/pt/judge/MTGDuel.Server.dll] [decks=C:/tmp/pt/src/decks] [rules=C:/tmp/cov/fast.jsonl]
(data holds the pilot server's reports folder; the verdicts go to judged/ beside it, with table.json. + means the better play won more, in points.)"""
import json,os,re,subprocess,sys,glob,concurrent.futures as F
o=dict(x.split('=') for x in sys.argv[1:]); D=o.get('data','C:/tmp/pt/data/'); os.makedirs(D+'judged',exist_ok=True)
def field(t,k):
    m=re.search(rf'^\W*{k}\W*:\s*\**\s*(.+?)\s*\**$',t or '',re.M); return m[1].strip().strip('`"') if m else None
def read(f):
    d=json.load(open(f,encoding='utf-8-sig')); t=d.get('description') or ''
    return dict(name=os.path.basename(f)[:-5],title=d.get('title'),category=d.get('category'),turn=(d.get('position') or {}).get('turn'),
                **{k.lower():field(t,k) for k in ('DECISION','CHOSE','BETTER','KIND','COST','SURE')})
def clean(p): return re.sub(r'^\s*\d+%\s*(of\s*\d+)?\s*:\s*','',p or '').strip()
def judge(r):
    out=D+'judged/'+r['name']+'.txt'
    if os.path.exists(out) and 'strong\t' in open(out,encoding='utf-8',errors='replace').read(): return
    n=re.search(r'\d+',r['decision'] or '')
    if not n or not r['better'] or r['better'].upper().startswith('NOT LISTED'): return
    cmd=['dotnet',o.get('server','C:/tmp/pt/judge/MTGDuel.Server.dll'),'rethink',D+'reports/'+r['name']+'.log.jsonl','at='+n[0],f"plays={clean(r['better'])}|{clean(r['chose'])}",'played=200','strong='+o.get('strong','80'),
         '--Duel:DecksFolder='+o.get('decks','C:/tmp/pt/src/decks'),'--Duel:RulesPath='+o.get('rules','C:/tmp/cov/fast.jsonl')]
    with open(out,'w',encoding='utf-8') as f:
        p=subprocess.Popen(cmd,stdout=f,stderr=subprocess.STDOUT,env={**os.environ,'DOTNET_PROCESSOR_COUNT':str(int(o.get('cores','16'))//int(o.get('parallel','3')))},creationflags=0x4000)
        p.wait()
R=[read(f) for f in sorted(glob.glob(D+'reports/*.json'))]
if 'only' in o: R=[r for r in R if any(x in r['name'] for x in o['only'].split(','))]
with F.ThreadPoolExecutor(int(o.get('parallel','3'))) as x: list(x.map(judge,[r for r in R if r['category']=='bot']))
for r in R:
    out=D+'judged/'+r['name']+'.txt'; v='by hand' if r['category']=='bot' else '-'
    if os.path.exists(out):
        t=open(out,encoding='utf-8',errors='replace').read(); m=re.search(r'^strong\t.*?\t(\S+)\t(\d+)\t([+-][\d.]+) \S*?([\d.]+)\t',t,re.M)
        if m: g,e=-float(m[3]),float(m[4]); v=f'{g*100:+.0f} +-{e*100:.0f}'
        else: v='NOT PLAYED: '+(re.findall(r'not played|stopped[^\n]*|error[^\n]*',t) or [t[-120:].replace('\n',' ')])[0]
    r['verdict']=v
    print(f"{r['name'][9:]} | {r['category']} T{r['turn']} | {r['kind']} {r['cost']} {r['sure']} | {v} | {r['title'][:110]}")
json.dump(R,open(D+'judged/table.json','w',encoding='utf-8'),indent=1,ensure_ascii=False)

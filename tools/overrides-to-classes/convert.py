"""Move overrides into card classes: python convert.py CUT.json (from cut.py). Writes glyph files, and moved.json (which line went where).
The overrides themselves are taken out by unmove.py once the lines are shown to read the same."""
import os
W=os.environ.get('WORK','C:/tmp/overrides')+'/'; RULES=os.environ.get('RULES','C:/Users/James/source/forge-study/lower-r15/rules.jsonl')
import sys,json,re,os,glob,subprocess,collections
sys.path.insert(0,'tools/coverage'); import settle
key=settle.key; D='MTGGlyphs/GlyphDefinitions/'
R=json.load(open(sys.argv[1],encoding='utf-8')); O=settle.overrides()
note={}
for f in glob.glob('MTGRulesIR/Overrides/*.jsonl'):
    for l in open(f,encoding='utf-8-sig'):
        if l.startswith('{'):
            o=json.loads(l); note[o['Card'].lower(),o['Text'].lower()]=(o.get('Note') or '').strip()
where={}
for f in glob.glob('MTGGlyphs/**/*.cs',recursive=True):
    s=open(f,encoding='utf-8-sig',newline='').read()
    for m in re.finditer(r'\bclass (\w+)',s): where.setdefault(m[1],f)
taken={x.lower() for x in where}
def one(ir,effect):
    """what a cut has there, as one node"""
    if isinstance(ir,list):
        if len(ir)==1: return ir[0]
        return {'$kind':'Sequence','Steps':ir} if effect or ir and all(x['$kind']+'' in EFFECTS for x in ir) else {'$kind':'AbilityGroup','Abilities':ir}
    return ir
src=''.join(open(f,encoding='utf-8-sig').read() for f in glob.glob('MTGRulesModel/*.cs'))
ABILITIES=set(re.findall(r'record (\w+)[^;{]*\) : Ability\b',src))
class K:  # everything that isn't an ability is taken for an effect
    def __contains__(s,x): return x not in ABILITIES
EFFECTS=K()
bad=set(); by=collections.defaultdict(list)
for i,r in enumerate(R):
    for q in r['cuts']: by[(q['glyph'],'') if q['glyph']!='Unmatched' else ('',q['text'])].append((i,q))
for g,v in by.items():
    if len({key(q['ir']) for _,q in v})>1 or g[0] and (g[0] not in where or not re.search(r'ICardSpecific',open(where[g[0]],encoding='utf-8-sig').read())) or any(q['ir'] is None for _,q in v): bad|={i for i,_ in v}
# lines tried by the clause and found to read otherwise (notsame.json of an earlier try, kept as whole.json) are held whole
if os.path.exists(W+'whole.json'):
    W={tuple(x) for x in json.load(open(W+'whole.json',encoding='utf-8'))}; bad|={i for i,r in enumerate(R) if (r['card'].lower(),r['line'].lower()) in W}
again=True
while again:  # a line is moved whole or not at all, and a glyph only when all its lines are
    again=False
    for g,v in by.items():
        if any(i in bad for i,_ in v) and not all(i in bad for i,_ in v) and g[0]: bad|={i for i,_ in v}; again=True
def name(card,end):
    b=''.join(w[:1].upper()+w[1:] for w in re.findall(r"[a-z0-9]+",re.sub(r"['’]",'',card.split(' // ')[0].lower())))
    b=('The'+b) if b[:1].isdigit() else b
    for n in [b+end]+[f'{b}{x}{end}' for x in ('Second','Third','Fourth','Fifth','Sixth')]:
        if n.lower() not in taken: taken.add(n.lower()); return n
    raise Exception(card)
esc=lambda s:s.replace('\\','\\\\').replace('"','\\"')
def nibs(t):
    t=re.sub(r'''\.[)\]"']*$''','',t)  # the period that ends a clause, and what closes after it, are the clause break's
    out=[]
    for i,p in enumerate(t.split('{this}')):
        if i: out.append('Nib.This')
        if p: out.append(f'"{esc(p)}"')
    return ', '.join(out)
def tight(t):
    # a closing quote straight after a period inside the line, or an ending on {this}, would be joined with a space
    b=re.sub(r'''\.[)\]"']*$''','',t)
    return '\n    public override Joiner Joiner => Joiner.None;\n' if re.search(r'''\.[)\]"'.]|\{this\}[a-z]|[(\["]\{this\}|\w\{this\}''',b) else ''
jobs=[]; moved={}
for g,v in by.items():
    v=[x for x in v if x[0] not in bad]
    if not v: continue
    i,q=v[0]; r=R[i]
    n=g[0] or name(r['card'],'Rule' if not q['effect'] else 'Effect')
    ab=one(q['ir'],q['effect']); jobs.append((n,ab,ab.get('$kind') not in ABILITIES,None if g[0] else (r['card'],g[1],'clause'),{note.get((R[j]['card'].lower(),R[j]['line'].lower()),'') for j,_ in v}))
    for j,_ in v: moved.setdefault(j,[]).append(n)
lines={}
for i,r in enumerate(R):
    if i in bad or not r['cuts']:
        k=r['line'].lower(); ir=O[r['card'].lower(),k]
        if k in lines:
            if lines[k][1]!=key(ir): print('one line, two meanings:',r['card'],'|',k[:90]); continue
            moved[i]=[lines[k][0]]; continue
        n=name(r['card'],'Line'); lines[k]=(n,key(ir)); jobs.append((n,one(ir,False) if ir else {'$kind':'AbilityGroup','Abilities':[]},False,(r['card'],r['line'],'line'),{note.get((r['card'].lower(),k),'')})); moved[i]=[n]
with open(W+'ir-in.jsonl','w',encoding='utf-8') as f:
    for n,ab,eff,_,_ in jobs: f.write(json.dumps({'Name':n,'Node':ab,'Effect':eff})+'\n')
p=subprocess.run(['dotnet','ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll','irsource',W+'ir-in.jsonl',W+'ir-out.txt'],capture_output=True,text=True,encoding='utf-8'); print(p.stderr[-900:])
code=dict(l.rstrip('\n').split('\t',1) for l in open(W+'ir-out.txt',encoding='utf-8-sig'))
def said(ns):
    out=[]
    for t in sorted(ns):
        t=re.sub(r'^literal \w+[;.,:]?\s*','',t).strip().replace('\n',' ')
        if t and not re.match(r'As "|Batch |round \d|unit \d',t,re.I) and t not in out: out.append(t)
    t=' '.join(out)
    return f'    // {t[0].upper()+t[1:]}{"" if t[-1] in ".!)" else "."}\n' if t else ''
new=0
for n,ab,eff,make,ns in jobs:
    means=said(ns)+'    public Ir.IrNode Means => '+code[n].replace('\\n','\n')+';\n'
    if make:
        card,text,kind=make; new+=1
        s=f'''namespace MTGGlyphs.GlyphDefinitions;

/// <summary>{'A line' if kind=='line' else 'Rules text'} of {card.split(' // ')[0].replace('&','&amp;')}, held whole with what it means.</summary>
/// <exampledoc>{card.replace('&','&amp;')}</exampledoc>
[{'WholeLine' if kind=='line' else 'Fallback'}]
public class {n} : Glyph, ICardSpecific
{{
    public override Nib[] Nibs => [{nibs(text)}];
{tight(text)}
{means}}}
'''
        open(D+n+'.cs','w',encoding='utf-8',newline='').write(s.replace('\n','\r\n'))
    else:
        f=where[n]; raw=open(f,encoding='utf-8',newline='').read(); nl='\r\n' if '\r\n' in raw else '\n'
        if re.search(r'\b(Means|Reads) =>',raw): print('says it already:',n); continue
        i=raw.rstrip().rindex('}'); open(f,'w',encoding='utf-8',newline='').write(raw[:i].rstrip()+nl+nl+means.replace('\n',nl)+raw[i:])
json.dump([dict(card=R[i]['card'],line=R[i]['line'],glyphs=v) for i,v in sorted(moved.items())],open(W+'moved.json','w',encoding='utf-8'),ensure_ascii=False)
print(len(moved),'lines moved into',len(jobs),'classes,',new,'of them new;',len(lines),'whole lines')

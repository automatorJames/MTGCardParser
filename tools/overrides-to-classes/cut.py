"""How much of each override a card class could say: python cut.py READING.jsonl OUT.json
READING: the lines lowered by the grammar alone (ConsoleUtility lowerlines). Changes nothing in the repository."""
import os
W=os.environ.get('WORK','C:/tmp/overrides')+'/'; RULES=os.environ.get('RULES','C:/Users/James/source/forge-study/lower-r15/rules.jsonl')
import sys,json,collections,re
sys.path.insert(0,'tools/coverage'); import settle
O=settle.overrides(); key=settle.key
def op(n): return isinstance(n,dict) and str(n.get('$kind','')).startswith('Opaque')
def has(n): return '"$kind": "Opaque' in json.dumps(n)
def hole(m,o):
    """[(unread node, what the override has there)] where all else agrees, else None"""
    if op(m): return [(m,o)]
    if not has(m): return [] if key(m)==key(o) else None
    if isinstance(m,dict) and isinstance(o,dict):
        out=[]
        for k in set(m)|set(o):
            h=hole(m.get(k),o.get(k))
            if h is None: return None
            out+=h
        return out
    if isinstance(m,list) and isinstance(o,list):
        if len(m)==len(o):
            out=[]
            for a,b in zip(m,o):
                h=hole(a,b)
                if h is None: break
                out+=h
            else: return out
        # one unread item standing for several, or for none
        at=[i for i,a in enumerate(m) if op(a)]
        if len(at)==1:
            i=at[0]; tail=len(m)-i-1
            if len(o)>=len(m)-1 and key(m[:i])==key(o[:i]) and key(m[i+1:])==key(o[len(o)-tail:]): return [(m[i],o[i:len(o)-tail])]
    return None
steps=lambda e:e['Steps'] if e and e.get('$kind')=='Sequence' else [e]
def tail(m,o):
    """the unread clause last, merged into the ability before it"""
    if len(m)>=2 and op(m[-1]) and len(o)==len(m)-1 and isinstance(m[-2],dict) and m[-2].get('Effect') and o[-1].get('Effect') and not has(m[:-1]):
        a,b=steps(m[-2]['Effect']),steps(o[-1]['Effect']); rest=lambda x:{k:v for k,v in x.items() if k!='Effect'}
        if len(b)>len(a) and key(a)==key(b[:len(a)]) and key(m[:-2])==key(o[:-1]) and key(rest(m[-2]))==key(rest(o[-1])): return [(m[-1],b[len(a):])]
rows=[]; c=collections.Counter()
for l in open(sys.argv[1],encoding='utf-8'):
    d=json.loads(l)
    for x in d['Lines']:
        k=(d['Name'].lower(),x['Text'].lower()); o=O.get(k)
        if o is None: c['no override']+=1; continue
        m=x['Abilities']; how='reads in full'
        got=None
        if has(m):
            if len(m)==1 and op(m[0]): got,how=[(m[0],o)],'whole line'
            else:
                got=hole(m,o); how='part'
                if not got: got=tail(m,o); how='tail'
                if not got: how='not cut: '+('several unread' if json.dumps(m).count('"$kind": "Opaque')>1 else 'one unread')
        elif not m: how='not cut: nothing read'
        named=got and all(a.get('Glyph')!='Unmatched' for a,_ in got)
        c[how+(', glyph there' if named else ', new glyph' if got else '')]+=1
        rows.append(dict(card=d['Name'],line=x['Text'],how=how,cuts=[dict(glyph=a.get('Glyph'),text=a.get('Text'),effect=a['$kind']!='OpaqueAbility',ir=b) for a,b in got or []]))
json.dump(rows,open(sys.argv[2],'w',encoding='utf-8'),ensure_ascii=False)
for a,n in c.most_common(): print(n,a)
g=collections.defaultdict(set)
for r in rows:
    for q in r['cuts']: g[q['glyph'] if q['glyph']!='Unmatched' else q['text']].add(key(q['ir']))
print(len(g),'glyph classes,',sum(len(v)>1 for v in g.values()),'asked to mean two things')
s=sorted(len(json.dumps(q['ir'])) for r in rows for q in r['cuts']); print('IR size, tenth/half/nine tenths:',s[len(s)//10],s[len(s)//2],s[-len(s)//10])

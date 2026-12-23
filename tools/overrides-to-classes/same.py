"""Compare the moved lines, read by their classes, with what their overrides gave: python same.py READING.jsonl (differences to notsame.json)."""
import os
W=os.environ.get('WORK','C:/tmp/overrides')+'/'; RULES=os.environ.get('RULES','C:/Users/James/source/forge-study/lower-r15/rules.jsonl')
import json,sys,collections; sys.path.insert(0,'tools/coverage'); import settle
O=settle.overrides()
for l in open(RULES,encoding='utf-8'):
    c=json.loads(l)
    def walk(x):
        if isinstance(x,dict):
            if 'Text' in x and 'Abilities' in x and (c['Name'].lower(),x['Text'].lower()) in O: O[c['Name'].lower(),x['Text'].lower()]=x['Abilities']
            for v in x.values(): walk(v)
        elif isinstance(x,list):
            for v in x: walk(v)
    walk(c)
mv={(m['card'].lower(),m['line'].lower()):m['glyphs'] for m in json.load(open(W+'moved.json',encoding='utf-8'))}
c=collections.Counter(); bad=[]
for l in open(sys.argv[1],encoding='utf-8'):
    d=json.loads(l)
    for x in d['Lines']:
        k=(d['Name'].lower(),x['Text'].lower())
        if k not in mv: continue
        kind='whole line' if mv[k][0].endswith('Line') else 'clause'; t=json.dumps(x['Abilities'])
        v='same' if settle.key(x['Abilities'])==settle.key(O[k]) else 'still unread' if '"Opaque' in t else 'other'
        c[kind,v]+=1
        if v!='same': bad.append(dict(card=d['Name'],line=x['Text'],glyphs=mv[k],why=v,now=x['Abilities'],ovr=O[k]))
for a,n in sorted(c.items()): print(n,*a)
json.dump(bad,open(W+'notsame.json','w',encoding='utf-8'),ensure_ascii=False)

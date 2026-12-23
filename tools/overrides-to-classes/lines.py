"""The overridden lines as input for lowerlines: card, its types, the line."""
import os
W=os.environ.get('WORK','C:/tmp/overrides')+'/'; RULES=os.environ.get('RULES','C:/Users/James/source/forge-study/lower-r15/rules.jsonl')
import json,glob
types={}
def walk(x,name,t):
    if isinstance(x,dict):
        n=x.get('Name') if isinstance(x.get('Name'),str) and 'Lines' in x else name; t=x.get('Types') or t if 'Lines' in x else t
        if 'Lines' in x: types.setdefault(n.lower(),t)
        for v in x.values(): walk(v,n,t)
    elif isinstance(x,list):
        for v in x: walk(v,name,t)
for l in open(RULES,encoding='utf-8'): c=json.loads(l); walk(c,c['Name'],c.get('Types') or 'Creature')
rows=[];miss=0
for f in sorted(glob.glob('MTGRulesIR/Overrides/*.jsonl')):
    for l in open(f,encoding='utf-8-sig'):
        if l.startswith('{'):
            o=json.loads(l); t=types.get(o['Card'].lower()); miss+=t is None; rows.append(f"{o['Card']}\t{t or 'Creature'}\t{o['Text']}\n")
open(W+'in-l.tsv','w',encoding='utf-8',newline='').writelines(dict.fromkeys(rows)); print(len(rows),'lines;',miss,'cards without types')

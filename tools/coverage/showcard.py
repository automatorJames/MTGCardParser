import json, sys
import os
D=os.environ.get('CORPUS_OUT','C:/Users/James/source/forge-study/lower-r15').rstrip('/')+'/'
names=set(sys.argv[2:]); mx=int(sys.argv[1])
def strip(n):
    if isinstance(n,dict): return {k:strip(v) for k,v in n.items() if not (k in ('UpTo','Other','Negated','Binding','AtRandom','Additional') and v in (False,None)) and k!='Vocabulary'}
    if isinstance(n,list): return [strip(v) for v in n]
    return n
import os
for l in open(D+os.environ.get('RULES','rules.jsonl'),encoding='utf-8'):
    card=json.loads(l)
    if card['Name'] in names:
        for line in card['Lines']:
            print('---',card['Name'],'::',line['Text'][:260])
            print(json.dumps(strip(line['Abilities']),separators=(',',':'))[:mx])

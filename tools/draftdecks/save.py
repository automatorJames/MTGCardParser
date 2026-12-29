import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
import json,urllib.request as u,os,re
D=os.path.join(os.environ['LOCALAPPDATA'],'MTGDuel','decks'); B='http://localhost:5385/api/mydecks'
before={f:open(os.path.join(D,f),'rb').read() for f in os.listdir(D) if f.endswith('.json')}
have={d['name'] for d in json.load(u.urlopen(B+'?bots=true'))}
for d in json.load(open(W+'/decks.json',encoding='utf-8')):
    if d['name'] in have: print('already there, left alone:',d['name']); continue
    r=u.Request(B,json.dumps(d).encode(),{'Content-Type':'application/json'}); a=json.load(u.urlopen(r)); print(a['deck']['id'],sum(c['count'] for c in a['deck']['main']),a['problems'],'PRINTINGS LOST' if [c.get('printing') for c in a['deck']['main']].count(None)>[c.get('printing') for c in d['main']].count(None) else '')
print('older decks unchanged:',all(open(os.path.join(D,f),'rb').read()==b for f,b in before.items()),len(before),'->',len([f for f in os.listdir(D) if f.endswith('.json')]))

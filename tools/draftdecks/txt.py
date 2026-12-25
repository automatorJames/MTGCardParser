import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
import json,os,sys
for d in json.load(open(W+'/decks.json',encoding='utf-8')):
    S=d['name'][:3].lower(); k=d['name'][len('DSK Curated '):]; s=k.lower().replace('/','-').replace(' ','-'); p=f'{sys.argv[1]}/decks/{S}/{s}'; os.makedirs(p,exist_ok=True)
    open(f'{p}/curated.txt','w',encoding='utf-8',newline='\n').write(f"# {d['name']}\n# {d['notes']}\n"+'\n'.join(f"{c['count']} {c['name']}" for c in d['main'])+'\n')

import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
import pickle,json,numpy as np,re
res,names,R,land,basic,creat,rare,unc=pickle.load(open(W+'/res.pkl','rb'))
SET=os.environ.get('DRAFT_SET','dsk').lower()
SETS=dict(
 dsk=('Sept-Oct 2024',dict(WU=(920863,'W/U Eerie'),UB=(959983,'U/B Eerie Control'),BR=(130987,'B/R Sacrifice'),RG=(703319,'R/G Delirium Aggro'),WG=(826014,'G/W Survival'),WB=(613250,'W/B Reanimator'),UR=(33890,'U/R Rooms'),BG=(402162,'B/G Delirium'),WR=(924298,'R/W Aggro'),UG=(375686,'G/U Manifest Dread')),
  dict(Plains='dsk:277',Island='dsk:279',Swamp='dsk:281',Mountain='dsk:283',Forest='dsk:285')),
 blb=('July-Sept 2024',dict(WU=(559786,'W/U Birds'),UB=(538621,'U/B Rats'),BR=(446755,'B/R Lizards'),RG=(532343,'R/G Raccoons'),WG=(547084,'G/W Rabbits'),WB=(426624,'W/B Bats'),UR=(606153,'U/R Otters'),BG=(139104,'B/G Squirrels'),WR=(506203,'R/W Mice'),UG=(46300,'G/U Frogs')),
  dict(Plains='blb:262',Island='blb:266',Swamp='blb:270',Mountain='blb:274',Forest='blb:278')))
when,pick,pr=SETS[SET]
pool={}
for c in json.load(open(W+'/pool.json',encoding='utf-8'))['cards']:
    pool[c['name']]=c['name']
    for f in c['faces']: pool.setdefault(f,c['name'])
# A card the client would show from another set gets this set's printing: its regular one, the lowest number.
import gzip
elsewhere={c['name'] for c in json.load(open(W+'/pool.json',encoding='utf-8'))['cards'] if c['set']!=SET}; ours={}
for l in gzip.open(os.environ['LOCALAPPDATA']+'/MTGDuel/assets/bulk/default-cards.jsonl.gz','rt',encoding='utf-8'):
    if f'"set":"{SET}"' in l.replace(' ',''):
        c=json.loads(l.strip().rstrip(','))
        if c['set']==SET and c['name'] in elsewhere and c['collector_number'].isdigit(): ours[c['name']]=min(ours.get(c['name'],10**6),int(c['collector_number']))
for n,k in ours.items(): pr.setdefault(n,f'{SET}:{k}')
out=[]; allc=set()
for p,(row,nm) in pick.items():
    r=res[p]; j=np.flatnonzero(r['l'].idx.to_numpy()==row)[0]; x=r['X'][j]; l=r['l'].iloc[j]
    o=sorted(np.flatnonzero(x>0),key=lambda i:(bool(land[i]),bool(basic[i]) and -x[i],not creat[i],names[i]))
    main=[dict(name=pool[names[i]],count=int(x[i]),printing=pr.get(pool[names[i]])) for i in o]; assert sum(c['count'] for c in main)==40
    allc|={c['name'] for c in main}
    out.append(dict(name=f'{SET.upper()} Curated {nm}',main=main,sideboard=[],notes=f"Drafted and played by a strong drafter in an Arena Premier Draft, {when} (17Lands public data, CC BY 4.0): went {l.w}-{l.g-l.w}. Chosen as typical of its pair, two colors, with one or two rares."))
json.dump(out,open(W+'/decks.json','w',encoding='utf-8'),ensure_ascii=False,indent=1)
print(len(allc),'different cards in',len(out),'decks')

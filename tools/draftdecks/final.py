import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
import pickle,json,numpy as np,re
res,names,R,land,basic,creat,rare,unc=pickle.load(open(W+'/res.pkl','rb'))
pick=dict(WU=(920863,'W/U Eerie'),UB=(959983,'U/B Eerie Control'),BR=(130987,'B/R Sacrifice'),RG=(703319,'R/G Delirium Aggro'),WG=(826014,'G/W Survival'),WB=(613250,'W/B Reanimator'),UR=(33890,'U/R Rooms'),BG=(402162,'B/G Delirium'),WR=(924298,'R/W Aggro'),UG=(375686,'G/U Manifest Dread'))
pool={}
for c in json.load(open(W+'/pool.json',encoding='utf-8'))['cards']:
    pool[c['name']]=c['name']
    for f in c['faces']: pool.setdefault(f,c['name'])
pr=dict(Plains='dsk:277',Island='dsk:279',Swamp='dsk:281',Mountain='dsk:283',Forest='dsk:285')
out=[]; allc=set()
for p,(row,nm) in pick.items():
    r=res[p]; j=np.flatnonzero(r['l'].idx.to_numpy()==row)[0]; x=r['X'][j]; l=r['l'].iloc[j]
    o=sorted(np.flatnonzero(x>0),key=lambda i:(bool(land[i]),bool(basic[i]) and -x[i],not creat[i],names[i]))
    main=[dict(name=pool[names[i]],count=int(x[i]),printing=pr.get(names[i])) for i in o]; assert sum(c['count'] for c in main)==40
    allc|={c['name'] for c in main}
    out.append(dict(name=f'DSK Curated {nm}',main=main,sideboard=[],notes=f"Drafted and played by a strong drafter in an Arena Premier Draft, Sept-Oct 2024 (17Lands public data, CC BY 4.0): went {l.w}-{l.g-l.w}. Chosen as typical of its pair, two colors, with one or two rares."))
json.dump(out,open(W+'/decks.json','w',encoding='utf-8'),ensure_ascii=False,indent=1)
print(len(allc),'different cards in',len(out),'decks')

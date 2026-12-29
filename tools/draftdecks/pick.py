import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
SET=os.environ.get('DRAFT_SET','dsk').lower()
import pandas as pd,numpy as np,json,collections
m=pd.read_pickle(W+'/meta.pkl'); z=np.load(W+'/decks.npz'); D=z['D'];G=z['G'];names=[str(n) for n in z['names']]
pool={}
for c in json.load(open(W+'/pool.json',encoding='utf-8'))['cards']:
    pool[c['name']]=c
    for f in c['faces']: pool.setdefault(f,c)
print('missing from the pool:',[n for n in names if n not in pool])
C=[pool.get(n) for n in names]; land=np.array(['Land' in c['types'] if c else False for c in C]); basic=np.array([n in('Plains','Island','Swamp','Mountain','Forest') for n in names])
import gzip
rar={}
for l in gzip.open(os.environ['LOCALAPPDATA']+'/MTGDuel/assets/bulk/default-cards.jsonl.gz','rt',encoding='utf-8'):
    if f'"set":"{SET}"' in l.replace(' ','') or '"set":"spg"' in l.replace(' ',''):
        c=json.loads(l.strip().rstrip(','))
        for n in [c['name']]+c['name'].split(' // '):
            if c['set']==SET or n not in rar: rar[n]=c['rarity']
R=[rar.get(n,'?') for n in names]; print('no rarity',[n for n,r in zip(names,R) if r=='?'][:9])
rare=np.array([r in('rare','mythic') for r in R]); unc=np.array([r=='uncommon' for r in R]); creat=np.array(['Creature' in c['types'] if c else False for c in C])
wr=m.user_game_win_rate_bucket.fillna(0).to_numpy(); n=m.user_n_games_bucket.to_numpy(); won=m.won.to_numpy().astype(bool)
good=(wr>=.58)&(n>=100); two=m.splash_colors.isna().to_numpy()&(m.main_colors.str.len()==2).to_numpy()
print('good drafters games',good.sum(),'their win rate',won[good].mean())
pairs=['WU','UB','BR','RG','WG','WB','UR','BG','WR','UG']
gw=G*1; 
def gihs(sel): g=G[sel]; w=won[sel]; k=g.sum(0); return (g*w[:,None]).sum(0)/np.maximum(k,1),k
base,_=gihs(good)
last=m[good&two].reset_index().groupby('draft_id').agg(idx=('index','last'),w=('won','sum'),g=('won','size'))
res={}
for p in pairs:
    sel=good&two&(m.main_colors==p).to_numpy()
    gi,k=gihs(sel); w=won[sel].mean(); gi=(gi*k+ base*200)/(k+200)
    l=last[last.idx.isin(np.flatnonzero(sel))]; X=D[l.idx.to_numpy()].astype(float); 
    idx=[i for i in range(len(names)) if not land[i]]
    okc=np.array([C[i] is None or not(set(C[i]['colors'])-set(p)) for i in range(len(names))])
    nl=~land; size=X.sum(1); nr=X[:,rare&nl].sum(1); lands=X[:,land].sum(1)
    incl=(X>0).mean(0); copies=X.mean(0)
    sup=np.array([c is not None for c in C])
    ok=(size==40)&(X[:,~okc&nl].sum(1)==0)&(X[:,~sup].sum(1)==0)&(nr>=1)&(nr<=2)&(X[:,nl].max(1)<=3)&(lands>=16)&(lands<=17)
    q=(X[:,nl]*gi[nl]).sum(1)/X[:,nl].sum(1)
    # typical: how common its cards are among this pair's decks (cosine to the mean deck, nonlands weighted by copies)
    cen=copies*nl; cos=(X*nl)@cen/(np.linalg.norm(X*nl,axis=1)*np.linalg.norm(cen))
    allq=pd.Series(q).rank(pct=True).to_numpy(); allc=pd.Series(cos).rank(pct=True).to_numpy()
    res[p]=dict(l=l,X=X,q=q,pq=allq,pc=allc,ok=ok,gi=gi)
    top=sorted([(gi[i]-w,names[i],R[i][0]) for i in range(len(names)) if nl[i] and okc[i] and k[i]>400],reverse=True)
    print(f'\n== {p}: {sel.sum()} games, win rate {w:.3f}, decks {len(l)}, fit the rules {ok.sum()}; creatures {X[:,creat&nl].sum(1).mean():.1f}, lands {lands.mean():.2f}, rares {nr.mean():.1f}, uncommons {X[:,unc&nl].sum(1).mean():.1f}')
    print('  most played:',', '.join(f'{names[i]} {copies[i]:.1f}' for i in np.argsort(-copies*nl)[:22]))
    print('  best uncommon/common:',', '.join(f'{a} {g:+.3f}' for g,a,r in [t for t in top if t[2] in'uc'][:12]))
import pickle; pickle.dump((res,names,R,land,basic,creat,rare,unc),open(W+'/res.pkl','wb'))

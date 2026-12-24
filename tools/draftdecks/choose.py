import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
import pickle,numpy as np
res,names,R,land,basic,creat,rare,unc=pickle.load(open(W+'/res.pkl','rb')); nl=~land
used={}
for p,r in res.items():
    s=np.where(r['ok']&(r['pq']>=.65)&(r['pq']<=.93),r['pc']+.35*r['pq'],-9); o=np.argsort(-s)
    print(f'\n######## {p}')
    seen=[];k=0
    for j in o:
        x=r['X'][j]; rr=[names[i] for i in np.flatnonzero((x>0)&rare&nl)]
        if any(a in seen for a in rr): continue
        seen+=rr; k+=1; l=r['l'].iloc[j]
        f=lambda mask:', '.join(f'{int(x[i])} {names[i]}' if x[i]>1 else names[i] for i in np.flatnonzero((x>0)&mask))
        print(f"-- {k}. row {l.idx} quality {r['pq'][j]:.2f} typical {r['pc'][j]:.2f} went {l.w}-{l.g-l.w}; creatures {int(x[creat&nl].sum())}, spells {int(x[~creat&nl].sum())}, uncommons {int(x[unc&nl].sum())}")
        print('   RARE',f(rare&nl)); print('   C',f(creat&nl&~rare)); print('   S',f(~creat&nl&~rare)); print('   L',f(land))
        if k==4: break

import os
W=os.environ.get('DRAFT_WORK','C:/tmp/draftdecks')  # the work folder: see README.md
import pandas as pd,numpy as np,sys,time
from concurrent.futures import ThreadPoolExecutor
t=time.time(); f=sys.argv[1]
h=pd.read_csv(f,nrows=0).columns
print([c for c in h if not c.split('_')[0] in('deck','drawn','tutored','sideboard','opening')])
meta=['draft_id','draft_time','game_time','rank','main_colors','splash_colors','opp_colors','on_play','num_turns','won','user_n_games_bucket','user_game_win_rate_bucket']
deck=[c for c in h if c.startswith('deck_')]; names=[c[5:] for c in deck]
gih=[c for c in h if c.startswith('drawn_') or c.startswith('opening_hand_')]
types={c:'int8' for c in deck+gih}; parts=[]; D=[];G=[]
ip={n:i for i,n in enumerate(names)}
for ch in pd.read_csv(f,usecols=meta+deck+gih,dtype=types,chunksize=100000):
    parts.append(ch[meta]); D.append(ch[deck].to_numpy('int8'))
    G.append((ch[['drawn_'+n for n in names]].to_numpy('int8')+ch[['opening_hand_'+n for n in names]].to_numpy('int8')))
m=pd.concat(parts,ignore_index=True); D=np.vstack(D); G=np.vstack(G)
m.to_pickle(W+'/meta.pkl'); np.savez_compressed(W+'/decks.npz',D=D,G=G,names=np.array(names))
print(len(m),'games',m.draft_id.nunique(),'drafts',m.draft_time.min(),m.draft_time.max(),round(time.time()-t),'s')
print('deck sizes',pd.Series(D.sum(1)).value_counts().head(5).to_dict()); print('basics in columns',[n for n in names if n in('Plains','Island','Swamp','Mountain','Forest')])
print(m.user_game_win_rate_bucket.describe()); print(m.won.mean())

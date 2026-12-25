"""The pixel art of the overworld's cards: assets/art/<id>.jpg -> assets/pixel/<id>.png, 112 by 82, one picture for every card, and one for the back
of a card that has a picture there.

Each picture is gathered into cells that follow the drawing's own edges, given twenty colors of its own, cleaned of
stray pixels and outlined where its strongest edges are. The tokens a duel makes have theirs in a folder of their own. Those already made are left alone, so it can be stopped and
started again, and run after new cards have come. All 32,000 take over an hour on twelve cores.

    python -X utf8 tools/world/pixel_art.py
"""
import ctypes, io, json, os, sys, time
from multiprocessing import Pool
import cv2
import numpy as np
from PIL import Image
cv2.setNumThreads(1)
A=os.path.join(os.environ['LOCALAPPDATA'],'MTGDuel','assets').replace('\\','/')+'/'; OUT=A+'pixel/'
lab=lambda im: cv2.cvtColor(im.astype(np.float32)/255,cv2.COLOR_RGB2Lab)
rgb=lambda l: np.clip(cv2.cvtColor(l.astype(np.float32),cv2.COLOR_Lab2RGB)*255,0,255).astype(np.uint8)
def load(id):
    im=cv2.imdecode(np.fromfile(A+'art/'+id+'.jpg',np.uint8),cv2.IMREAD_COLOR); return cv2.cvtColor(im,cv2.COLOR_BGR2RGB)
def fit(im,W,H,over):
    h,w=im.shape[:2]; r=W/H
    if w/h>r: c=int(h*r); x=(w-c)//2; im=im[:,x:x+c]
    else: c=int(w/r); y=int((h-c)*.35); im=im[y:y+c]
    return cv2.resize(im,(W*over,H*over),interpolation=cv2.INTER_AREA)
def kmeans(px,k,weight=None,seed=1):
    cv2.setRNGSeed(seed)
    _,_,c=cv2.kmeans(px.astype(np.float32),k,None,(3,25,.3),2,cv2.KMEANS_PP_CENTERS); return c
def nearest(l,pal):
    d=((l[...,None,:]-pal)**2).sum(-1); return d.argmin(-1),d
def punch(l,sat=1.18,con=1.12):
    l=l.copy(); lo,hi=np.percentile(l[...,0],[1.5,98.5]); L=(l[...,0]-lo)/max(20,hi-lo)*90+5
    l[...,0]=np.clip(50+(L-50)*con,3,98); l[...,1:]*=sat; return l
def cells(l,W,H,o,rounds=4,space=.55):
    """Each pixel of the small picture gathers the pixels of the large one that are like it, from its own square and those around, so that its edges follow the drawing's."""
    hh,ww=l.shape[:2]; yy,xx=np.mgrid[0:hh,0:ww].astype(np.float32); gy,gx=(yy//o).astype(int),(xx//o).astype(int)
    col=cv2.resize(l,(W,H),interpolation=cv2.INTER_AREA); cy,cx=np.mgrid[0:H,0:W].astype(np.float32); cy=cy*o+(o-1)/2; cx=cx*o+(o-1)/2; homey,homex=cy.copy(),cx.copy()
    for _ in range(rounds):
        best=np.full((hh,ww),1e9,np.float32); who=np.zeros((hh,ww),int)
        for v in (-1,0,1):
            for u in (-1,0,1):
                j,i=np.clip(gy+v,0,H-1),np.clip(gx+u,0,W-1)
                d=((l-col[j,i])**2).sum(-1)+((yy-cy[j,i])**2+(xx-cx[j,i])**2)*(space*22/o)**2
                m=d<best; best[m]=d[m]; who[m]=(j*W+i)[m]
        n=np.bincount(who.ravel(),minlength=W*H).astype(np.float32); ok=n>0; n1=np.maximum(n,1)
        for c in range(3): t=np.bincount(who.ravel(),l[...,c].ravel(),W*H)/n1; col[...,c]=np.where(ok,t,col[...,c].ravel()).reshape(H,W)
        for arr,src,home in ((cy,yy,homey),(cx,xx,homex)): t=np.bincount(who.ravel(),src.ravel(),W*H)/n1; arr[:]=np.where(ok.reshape(H,W),t.reshape(H,W)*.6+home*.4,arr)
        # Neighbors that are alike are drawn together, those that aren't are left apart.
        col=cv2.bilateralFilter(col.astype(np.float32),3,7,1)
    return col
def tidy(ix,pal):
    """Single pixels that match nothing about them go the way of most of their neighbours, unless they stand out, as an eye or a spark does."""
    H,W=ix.shape; p=np.pad(ix,1,mode='edge'); nb=np.stack([p[1+v:H+1+v,1+u:W+1+u] for v,u in ((-1,0),(1,0),(0,-1),(0,1),(-1,-1),(-1,1),(1,-1),(1,1))],-1)
    alone=(nb!=ix[...,None]).all(-1); cnt=np.stack([(nb==k).sum(-1) for k in range(len(pal))],-1); most=cnt.argmax(-1)
    far=np.sqrt(((pal[ix]-pal[most])**2).sum(-1)); out=ix.copy(); m=alone&(far<26); out[m]=most[m]; return out
def outline(col,ix,pal,strength):
    """A dark line on the darker side of the strongest edges."""
    L=cv2.GaussianBlur(col.astype(np.float32),(0,0),.6); g=np.zeros(ix.shape,np.float32)
    for ax in (0,1):
        d=np.sqrt((np.diff(L,axis=ax)**2).sum(-1)); darker=np.diff(L[...,0],axis=ax)
        a=np.zeros_like(g); 
        if ax==0: a[:-1]=np.maximum(a[:-1],np.where(darker>0,d,0)); a[1:]=np.maximum(a[1:],np.where(darker<=0,d,0))
        else: a[:,:-1]=np.maximum(a[:,:-1],np.where(darker>0,d,0)); a[:,1:]=np.maximum(a[:,1:],np.where(darker<=0,d,0))
        g=np.maximum(g,a)
    m=g>max(strength,np.percentile(g,90)); out=pal[ix].copy(); out[m]=out[m]*[.45,.8,.8]+[4,2,-3]; return out
def smart(im,W,H,k=20,o=5,line=26):
    l=punch(lab(fit(im,W,H,o))); l=cv2.bilateralFilter(l,5,9,3); col=cells(l,W,H,o)
    pal=kmeans(col.reshape(-1,3),k)
    ix,_=nearest(col,pal); ix=tidy(ix,pal); return rgb(outline(col,ix,pal,line))
def low(): 
    k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass(ctypes.c_void_p(k.GetCurrentProcess()),0x4000)
def one(id):
    try:
        im=smart(load(id),112,82); c,ix=np.unique(im.reshape(-1,3),axis=0,return_inverse=True)
        p=Image.fromarray(ix.reshape(82,112).astype(np.uint8),'P'); p.putpalette(c.tobytes()); b=io.BytesIO(); p.save(b,'PNG',optimize=True)
        with open(OUT+id+'.part','wb') as f: f.write(b.getvalue())
        os.replace(OUT+id+'.part',OUT+id+'.png'); return id,None
    except Exception as e: return id,repr(e)
if __name__=='__main__':
    os.makedirs(OUT+'tokens',exist_ok=True); have=set(os.listdir(OUT))|{'tokens/'+f for f in os.listdir(OUT+'tokens')}
    cat=json.load(open(A+'catalog.json',encoding='utf-8'))
    ids=list(dict.fromkeys([c['scryfallId'] for c in cat.values()]+[f['art'][4:-4] for c in cat.values() for f in c['faces'] if f.get('art')]))+['tokens/'+f[:-4] for f in os.listdir(A+'art/tokens') if f.endswith('.jpg')]; todo=[i for i in ids if i+'.png' not in have]
    print(len(ids),'pictures,',len(todo),'to do',flush=True); t=time.time(); bad=[]
    with Pool(12,low) as pool:
        for n,(id,e) in enumerate(pool.imap_unordered(one,todo,chunksize=4),1):
            if e: bad.append((id,e)); print('FAILED',id,e,flush=True)
            if n%1000==0 or n==len(todo): s=time.time()-t; print(f'{n} of {len(todo)}, {s/60:.1f} min, about {(len(todo)-n)*s/n/60:.0f} min left, {len(bad)} failed',flush=True)
    print('done,',len([f for f in os.listdir(OUT) if f.endswith('.png')]),'files in the folder,',len(bad),'failed',flush=True)

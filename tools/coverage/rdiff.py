import json,sys
def load(p):
  d={}
  for l in open(p,encoding='utf8'):
    x=json.loads(l); d[(x['Name'],x['Types'])]=x
  return d
# (The back face too: Invasion of Zendikar // Awakened Skyclave.)
def lines(x): return json.dumps([x['Lines'],(x.get('Back') or {}).get('Lines')])
a=load(sys.argv[1]); b=load(sys.argv[2])
gain=[];lost=[];changed=[]
for k,x in b.items():
  y=a.get(k)
  if not y: continue
  if x['EngineClosed'] and not y['EngineClosed']: gain.append(k[0])
  elif y['EngineClosed'] and not x['EngineClosed']: lost.append(k[0])
  elif lines(x)!=lines(y): changed.append(k[0])
print('gained',len(gain),gain)
print('lost',len(lost),lost)
print('changed',len(changed),changed[:40])

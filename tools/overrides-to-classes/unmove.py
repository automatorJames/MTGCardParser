"""Take the moved overrides out of the JSON files: python unmove.py [--do]. Only lines whose class was shown to read the same
(moved.json without notsame.json); a file left with no line goes too."""
import os
W=os.environ.get('WORK','C:/tmp/overrides')+'/'; RULES=os.environ.get('RULES','C:/Users/James/source/forge-study/lower-r15/rules.jsonl')
import json,glob,os,sys
low=lambda a,b:(a.lower(),b.lower())
mv={low(m['card'],m['line']) for m in json.load(open(W+'moved.json',encoding='utf-8'))}
bad={low(m['card'],m['line']) for m in json.load(open(W+'notsame.json',encoding='utf-8'))}
seen={low(json.loads(l)['Name'],x['Text']) for l in open(W+'out-c.jsonl',encoding='utf-8') for x in json.loads(l)['Lines']}
print(len(mv),'moved;',len(bad),'not the same;',len(mv-seen),'never read back')
go=(mv&seen)-bad; n=left=files=0
for f in sorted(glob.glob('MTGRulesIR/Overrides/*.jsonl')):
    raw=open(f,'rb').read(); keep=[]; out=0
    for l in raw.splitlines(keepends=True):
        t=l.decode('utf-8-sig').strip()
        if t.startswith('{'):
            o=json.loads(t)
            if low(o['Card'],o['Text']) in go: out+=1; continue
            left+=1
        keep.append(l)
    n+=out
    if out and '--do' in sys.argv:
        if any(l.decode('utf-8-sig').strip().startswith('{') for l in keep): open(f,'wb').write(b''.join(keep))
        else: os.remove(f); files+=1
print(n,'taken out,',left,'left,',files,'files gone')

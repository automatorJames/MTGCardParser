"""siblings.py out.jsonl batch-number: blocked lines whose text equals another card's overridden line (up to how the card names itself) get that card's IR."""
import json,glob,re,sys
def norm(t,names):
    t=t.lower()
    for n in sorted(names,key=len,reverse=True):
        n=n.lower()
        if n: t=t.replace(n,'{this}')
    return re.sub(r"\bthis (creature|artifact|enchantment|land|permanent|card|spell|equipment|aura|vehicle|planeswalker|saga)\b","{this}",t)
def names_of(card):
    ns=set()
    for f in card.split(' // '):
        ns.add(f); ns.add(f.split(',')[0])
        if ' of ' in f.split(',')[0]: ns.add(f.split(',')[0].split(' of ')[0])
    return {n for n in ns if len(n)>=3}
ov={}
for f in sorted(glob.glob('MTGRulesIR/Overrides/*.jsonl')):
    for l in open(f,encoding='utf-8-sig'):
        l=l.strip()
        if not l or l.startswith('//'): continue
        o=json.loads(l)
        ov.setdefault(norm(o['Text'],names_of(o['Card'])),[]).append((o,f.replace('\\','/').split('/')[-1]))
out=[]
for l in open('C:/Users/James/source/forge-study/lower-r15/rules.jsonl',encoding='utf-8'):
    r=json.loads(l)
    for face in [r]+([r['Back']] if r.get('Back') else []):
        card=face.get('Name') if face is not r and face.get('Name') else r['Name']
        for L in face.get('Lines',[]):
            if L['EngineClosed']: continue
            c=ov.get(norm(L['Text'],names_of(r['Name'])),[])
            if c and not any(o['Card'] in set([r['Name']]+r['Name'].split(' // ')) for o,_ in c):
                src,f=c[0]
                out.append({"Card":card,"Text":L['Text'],"Abilities":src['Abilities'],"Note":f"Same text and IR as {src['Card']} ({f}), up to how the card names itself."})
hdr=f"// Batch {sys.argv[2]}: {len(out)} lines whose text is another card's overridden line up to how the card names itself (its name or \"this creature\" for {{this}}), given that card's IR by .agents/siblings.py: "+", ".join(o['Card'] for o in out)+"."
with open(sys.argv[1],'w',encoding='utf-8',newline='\n') as fh:
    fh.write(hdr+'\n')
    for o in out: fh.write(json.dumps(o,ensure_ascii=False,separators=(',',':'))+'\n')
print(len(out))

import re,glob,os
D='MTGGlyphs/GlyphDefinitions/'
props={}
for p in glob.glob(D+'**/*.cs',recursive=True):
    t=open(p,encoding='utf-8-sig').read()
    m=re.search(r'class (\w+)[^\n{]*(Glyph|GlyphOneOf|BackReference)',t)
    if not m or 'enum ' in t: continue
    props[m[1]]=(re.findall(r'public (?:override )?[\w<>?, .]+ (\w+) \{ get;',t),'GlyphOneOf' in t)
rules={}
for f in glob.glob('MTGRulesIR/Lowering/*.cs'):
    t=open(f,encoding='utf-8-sig').read()
    ms=list(re.finditer(r'(?<!//)[ \t]+Rule<G\.(\w+)>\(\((\w+), (?:ctx|_)\) =>',t))
    for i,m in enumerate(ms):
        e=ms[i+1].start() if i+1<len(ms) else m.end()+4000
        rules[m[1]]=(os.path.basename(f),m[2],t[m.end():e])
out=[]
for n,(f,v,b) in rules.items():
    if n not in props: continue
    ps,one=props[n]
    # the glyph handed on whole: someone else may read it
    whole=re.search(r'(?<!TextOf)\((?:[^()]*, )?'+v+r'[,)]',re.sub(r'(TextOf|Reference)\('+v+r'\)','',re.sub(r', '+v+r'\)','',b)))
    miss=[p for p in ps if not re.search(r'\b'+v+r'\??\.'+p+r'\b',b) and not re.search(r'\{[^}]*\b'+p+r'\b',b)]
    if miss and not one: out.append((n,f,miss,bool(whole),'TextOf('+v+')' in b))
print(len(rules),len(out))
for o in sorted(out,key=lambda x:(x[3],x[4])): print(o[0],'|',o[1][6:-3],'|',','.join(o[2]),'| whole' if o[3] else '','text' if o[4] else '')
import sys
if len(sys.argv)>1:
    print('=========')
    for n in sys.argv[1:]:
        p=[x for x in glob.glob(D+'**/'+n+'.cs',recursive=True)][0]; t=open(p,encoding='utf-8-sig').read()
        doc=re.search(r'<summary>(.*?)</summary>',t,re.S)
        o=[x for x in out if x[0]==n][0]
        b=rules[n][2]; b=b[:b.find(');\n')+2] if ');\n' in b else b
        print('##',n,'!',','.join(o[2]),'\n  doc:',re.sub(r'\s+',' ',doc[1])[:330] if doc else '','\n  nibs:',(re.search(r'Nibs =>(.*?);',t,re.S) or [0,''])[1].strip()[:200],'\n  rule:',re.sub(r'\s+',' ',b)[:420])

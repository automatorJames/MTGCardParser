import sys, collections
path = sys.argv[1]
sets = collections.Counter(); ex = {}
opq = collections.Counter()
for line in open(path, encoding='utf-8'):
    parts = line.rstrip('\n').split('\t')
    name, kinds = parts[0], parts[1:]
    eng = tuple(sorted(k for k in kinds if 'Opaque' not in k and k != '(not engine-closed)'))
    hasopq = any('Opaque' in k or k == '(not engine-closed)' for k in kinds)
    key = (eng, hasopq)
    sets[key] += 1
    ex.setdefault(key, []).append(name)
for (eng, hasopq), n in sets.most_common(int(sys.argv[2]) if len(sys.argv) > 2 else 80):
    print(n, 'OPQ+' if hasopq else '', ' | '.join(eng) or '(opaque only)', ' e.g. ', '; '.join(ex[(eng, hasopq)][:3]))

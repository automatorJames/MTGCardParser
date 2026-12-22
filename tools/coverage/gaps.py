"""What the grammar leaves unread in the overridden lines, by how many lines each phrase stands in: gaps.py [lines.jsonl] [count]

A phrase is a run of up to 4 words (numbers and mana written as #) in an unread stretch that at most one line the grammar reads by
itself has, the shortest such; so it is where the reading fails and not merely what the line is about. "with no other" is how many of
those lines have only that phrase: about what reading it would free.
"""
import collections, glob, json, os, re, sys

sys.path.insert(0, os.path.dirname(__file__))
from settle import CORPUS, overrides

path = sys.argv[1] if len(sys.argv) > 1 else 'C:/tmp/cov/now/lines.jsonl'
count = int(sys.argv[2]) if len(sys.argv) > 2 else 60
kept = overrides()


def opaque(n):
    if isinstance(n, dict):
        if str(n.get('$kind', '')).startswith('Opaque'):
            yield n
        for v in n.values():
            yield from opaque(v)
    elif isinstance(n, list):
        for v in n:
            yield from opaque(v)


def words(text):
    text = re.sub(r'\([^()]*\)', '', text)
    text = re.sub(r'(\{[^}]*\})+', '#', text.replace('{this}', 'this'))
    text = re.sub(r'\b(\d+|one|two|three|four|five|six|seven|eight|nine|ten|x)\b|[+-](\d+|x)/[+-](\d+|x)|\b\d+/\d+\b', '#', text)
    return re.findall(r"#|[\w'’+/-]+|[.,;:\"—•]", text)


lines, glyphs = [], collections.Counter()
for l in open(path, encoding='utf-8'):
    d = json.loads(l)
    for x in d['Lines']:
        if (d['Name'].lower(), x['Text'].lower()) not in kept:
            continue
        found = list(opaque(x['Abilities']))
        if found:
            lines.append((d['Name'], x['Text'], [words(o.get('Text') or '') for o in found]))
            glyphs.update({'Unmatched' if o.get('Glyph') == 'Unmatched' else 'a glyph of one card or none lowered' for o in found})
print(len(lines), 'overridden lines hold something unread;', sum(len(o) == 1 for _, _, o in lines), 'of them one stretch only;', dict(glyphs))
# The words that stand together in lines the grammar reads by itself. What an unread line has and none of these do is where it fails.
read = collections.Counter()
for l in open(CORPUS, encoding='utf-8'):
    d = json.loads(l)
    for face in (d, d.get('Back') or {}):
        for x in face.get('Lines') or []:
            if any((n, x['Text'].lower()) in kept for n in (d['Name'].lower(), (face.get('Name') or '').lower())) or list(opaque(x['Abilities'])):
                continue
            w = words(x['Text'])
            read.update({' '.join(w[j:j + n]) for n in (1, 2, 3, 4) for j in range(len(w) - n + 1)})
holds = collections.defaultdict(set)
nothing_new = []
for i, (_, _, stretches) in enumerate(lines):
    new = set()
    for w in stretches:
        for n in (1, 2, 3, 4):
            for j in range(len(w) - n + 1):
                run = ' '.join(w[j:j + n])
                # (The shortest: a longer run around one already found says no more.)
                if read[run] < 2 and not any(f' {s} ' in f' {run} ' for s in new):
                    new.add(run)
    for run in new:
        holds[run].add(i)
    if not new:
        nothing_new.append(i)
print(len(nothing_new), 'of them say nothing the grammar has not read elsewhere: the frame around the words fails, not a phrase')
for i in nothing_new[:12]:
    print('      ', lines[i][0], '|', lines[i][1][:170])
for phrase, where in sorted(holds.items(), key=lambda x: (-len(x[1]), x[0]))[:count]:
    sole = sum(1 for i in where if sum(i in w for w in holds.values()) == 1) if len(where) > 3 else 0
    e = lines[min(where, key=lambda i: len(lines[i][1]))]
    print(f'{len(where):4} ({sole:3} with no other)  {phrase}   e.g. {e[0]}: {e[1][:150]}')

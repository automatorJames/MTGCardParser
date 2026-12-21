"""Print the first fully-lowered corpus line containing each phrase, with its abilities JSON: corpus_examples.py <rules.jsonl> <maxchars> <phrase>..."""
import json, sys
rules, maxc, phrases = sys.argv[1], int(sys.argv[2]), [p.lower() for p in sys.argv[3:]]
found = {}
for raw in open(rules, encoding='utf-8'):
    card = json.loads(raw)
    for line in card['Lines']:
        t = line['Text'].lower()
        for p in phrases:
            if p in found or p not in t or not line['FullyLowered']: continue
            found[p] = (card['Name'], line['Text'], json.dumps(line['Abilities'], separators=(',', ':')))
    if len(found) == len(phrases): break
for p in phrases:
    if p in found:
        n, t, a = found[p]
        print(f"## {p} :: {n} :: {t}\n{a[:maxc]}\n")
    else:
        print(f"## {p} :: (none fully lowered)\n")

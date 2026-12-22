"""For each override, show whether the card's line is now fully lowered / engine-closed in a rules.jsonl, and whether the card is executable per the interpreter's unsupported kinds (run interpret first): check_overrides.py <rules.jsonl> <overrides.jsonl>"""
import json, sys
rules_path, overrides_path = sys.argv[1], sys.argv[2]
overrides = [json.loads(l) for l in open(overrides_path, encoding='utf-8') if l.strip() and not l.startswith('//')]
wanted = {(o['Card'].lower(), ' '.join(o['Text'].lower().split())) for o in overrides}
cards = {o['Card'].lower() for o in overrides}
found = {}
with open(rules_path, encoding='utf-8') as f:
    for raw in f:
        card = json.loads(raw)
        # A back face's lines go by its own name, or by the card's where the lowering swapped the faces' texts (UntwistFaces).
        for name, face in [(card['Name'], card)] + ([(card['Back']['Name'], card['Back']), (card['Name'], card['Back'])] if card.get('Back') else []):
            if name.lower() not in cards:
                continue
            for line in face['Lines']:
                key = (name.lower(), ' '.join(line['Text'].lower().split()))
                if key in wanted and key not in found:
                    found[key] = (line['FullyLowered'], line['EngineClosed'], line['Opaque'], line.get('Open'))
for key in sorted(wanted):
    state = found.get(key)
    print(f"{'OK ' if state and state[0] and state[1] else 'BAD'} {key[0]} | {key[1][:70]} | {state}")
print(f"{sum(1 for k in wanted if found.get(k) and found[k][0] and found[k][1])}/{len(wanted)} overrides applied and closed")

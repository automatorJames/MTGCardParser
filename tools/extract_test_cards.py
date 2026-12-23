"""Copies named cards' lowered rules (one CardRules per line) out of a rules.jsonl into a fixture file for the engine tests.

usage: python extract_test_cards.py <rules.jsonl> <out.jsonl> [--also=<more.jsonl> ...] <name> [<name> ...]
Picks the earliest printing (first occurrence) of each name. A name written @<file> stands for the names in that file,
one to a line (a long list doesn't fit on a command line). A name not in <rules.jsonl> is looked for in each --also
file in turn (decks/vanilla.jsonl: the cards with no rules text, which the corpus leaves out).
"""
import json, os, sys, time

source, out, *given = sys.argv[1:]
sources = [source] + [x[len("--also="):] for x in given if x.startswith("--also=")]
given = [x for x in given if not x.startswith("--also=")]
names = []
for name in given:
    if name.startswith("@"):
        with open(name[1:], encoding="utf-8") as listed:
            names += [line.rstrip("\n") for line in listed if line.strip()]
    else:
        names.append(name)
wanted = {n.lower(): n for n in names}
found = {}
for path in sources:
    with open(path, encoding="utf-8") as f:
        for row in f:
            if not row.strip():
                continue
            card = json.loads(row)
            key = card["Name"].lower()
            if key in wanted and key not in found:
                found[key] = row.rstrip("\n")
missing = [wanted[k] for k in wanted if k not in found]
# Beside the file and then in its place: something else may have it open for a moment (a test run just over, a virus scanner), and a
# half-written fixture would be worse than an old one.
with open(out + ".new", "w", encoding="utf-8") as f:
    for k in wanted:
        if k in found:
            f.write(found[k] + "\n")
for attempt in range(20):
    try:
        os.replace(out + ".new", out)
        break
    except OSError:
        if attempt == 19:
            raise
        time.sleep(0.5)
print(f"wrote {len(found)} cards; missing: {missing}")

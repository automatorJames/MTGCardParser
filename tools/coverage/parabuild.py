"""Rows for ConsoleUtility paraphrase from a spec file, looked up in the to-do lists.

Usage: parabuild.py <rules.jsonl> <todo-prefix> <spec.txt> <out.tsv>
Each spec line is "face ~ text fragment ~ paraphrase[ ~ note]"; # starts a comment. The fragment must pick one blocked line of
the card. The face names a back face by its own name. Run todo.py first.
"""
import json, sys


def main(rules, prefix, spec, out):
    items = [[p.strip() for p in l.split("~")] for l in open(spec, encoding="utf-8") if l.strip() and not l.startswith("#")]
    todo = {tuple(l.rstrip("\n").split("\t", 1)) for k in "ABC" for l in open(f"{prefix}-{k}.tsv", encoding="utf-8")}
    lines = {}
    for raw in open(rules, encoding="utf-8"):
        card = json.loads(raw)
        for face in [card] + ([card["Back"]] if card.get("Back") else []):
            for line in face["Lines"]:
                if (card["Name"], line["Text"]) in todo:
                    lines.setdefault(face["Name"], []).append((face.get("Types") or "", line["Text"]))
    rows = []
    for item in items:
        face, part, para = item[:3]
        hits = {h for h in lines.get(face, []) if part in h[1]}
        if not hits:
            hits = {h for name, hs in lines.items() if name.split(" // ")[0] == face for h in hs if part in h[1]}
        if len(hits) != 1:
            print(f"NO UNIQUE MATCH ({len(hits)}): {face} | {part}")
            continue
        types, text = hits.pop()
        rows.append("\t".join([face, types, text, para, item[3] if len(item) > 3 else para]))
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(rows) + "\n")
    print(f"{len(rows)} rows")


if __name__ == "__main__":
    main(*sys.argv[1:5])

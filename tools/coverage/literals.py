"""literals.py out.names override.jsonl [...]: card-specific literal glyphs for the text the grammar leaves unmatched in overridden lines.

Each override's line is lowered by the grammar alone (ConsoleUtility lowerlines, no overrides); every unmatched span of three or more
words becomes a <Card>Rule[N] literal glyph in MTGGlyphs/GlyphDefinitions ({this} as Nib.This), the glyph names written to out.names
(comma-separated, for evalfiles.py). Spans already covered by an existing literal's exact text are skipped."""
import json, os, re, subprocess, sys, unicodedata

REPO = "C:/Users/James/source/repos/MTGCardParser"
GLYPHS = f"{REPO}/MTGGlyphs/GlyphDefinitions"
RULES = "C:/Users/James/source/forge-study/lower-r15/rules.jsonl"
TMP = os.environ.get("TEMP", "C:/Users/James/AppData/Local/Temp")

out_names, *files = sys.argv[1:]
wanted = []
for path in files:
    for line in open(path, encoding="utf-8"):
        if line.strip() and not line.lstrip().startswith("//"):
            o = json.loads(line)
            wanted.append((o["Card"], o["Text"]))

cards = {}
for line in open(RULES, encoding="utf-8"):
    d = json.loads(line)
    cards[d["Name"]] = d
    for face in d["Name"].split(" // "):
        cards.setdefault(face, d)

rows, docs = [], []
for card, text in wanted:
    d = cards.get(card)
    if d is None:
        print("NO CARD", card)
        continue
    rows.append("\t".join([d["Name"], d["Types"], text]))
    docs.append((d["Name"], text))
tsv, jsonl = f"{TMP}/literals-in.tsv", f"{TMP}/literals-out.jsonl"
open(tsv, "w", encoding="utf-8").write("\n".join(rows) + "\n")
subprocess.run(["dotnet", f"{REPO}/ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll", "lowerlines", tsv, jsonl], check=True)

def unmatched(node, into):
    if isinstance(node, dict):
        if node.get("Glyph") == "Unmatched" and "Text" in node:
            into.append(node["Text"])
        for v in node.values():
            unmatched(v, into)
    elif isinstance(node, list):
        for v in node:
            unmatched(v, into)

def pascal(name):
    ascii_ = unicodedata.normalize("NFKD", name).encode("ascii", "ignore").decode().replace("'", "")
    return "".join(w[:1].upper() + w[1:] for w in re.split(r"[^A-Za-z0-9]+", ascii_) if w)

existing = set()
for f in os.listdir(GLYPHS):
    if f.endswith(".cs"):
        m = re.search(r'Nibs => \[(.*)\];', open(os.path.join(GLYPHS, f), encoding="utf-8-sig").read())
        if m and "ICardSpecific" in open(os.path.join(GLYPHS, f), encoding="utf-8-sig").read():
            existing.add(m.group(1))

def nibs(span):
    parts = []
    for i, piece in enumerate(span.split("{this}")):
        if i:
            parts.append("Nib.This")
        piece = piece.strip()
        if piece:
            parts.append('"' + piece.replace("\\", "\\\\").replace('"', '\\"') + '"')
    return ", ".join(parts)

made, skipped = [], []
for (doc, text), out in zip(docs, open(jsonl, encoding="utf-8")):
    spans = []
    unmatched(json.loads(out), spans)
    for span in spans:
        span = span.strip()
        if len(span.split()) < 3:
            skipped.append((doc, span, "short"))
            continue
        body = nibs(span)
        if body in existing:
            skipped.append((doc, span, "exists"))
            continue
        base = pascal(doc.split(" // ")[0]) + "Rule"
        name, n = base, 1
        while os.path.exists(os.path.join(GLYPHS, name + ".cs")):
            n += 1
            name = f"{base}{n}"
        esc = lambda s: s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
        capture = esc(span)
        src = (
            "namespace MTGGlyphs.GlyphDefinitions;\n\n"
            f"/// <summary>Card-specific rules text of {esc(doc)}, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>\n"
            f"/// <exampledoc>{esc(doc)}</exampledoc>\n"
            f"/// <examplecapture>{capture}</examplecapture>\n"
            "[TokenizationOrder(-9)]\n"
            f"public class {name} : Glyph, ICardSpecific\n"
            "{\n"
            f"    public override Nib[] Nibs => [{body}];\n"
            "}\n"
        )
        open(os.path.join(GLYPHS, name + ".cs"), "w", encoding="utf-8-sig", newline="").write(src.replace("\n", "\r\n"))
        existing.add(body)
        made.append(name)

open(out_names, "w", encoding="utf-8").write(",".join(made))
print(f"{len(made)} literals written, {len(skipped)} spans skipped")
for s in skipped:
    print("  skipped", s)

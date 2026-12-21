"""redundant.py override.jsonl [...]: overrides whose line the grammar now lowers by itself, and whether its IR equals the override's."""
import json, subprocess, sys, os
REPO = "C:/Users/James/source/repos/MTGCardParser"
RULES = "C:/Users/James/source/forge-study/lower-r15/rules.jsonl"
TMP = os.environ.get("TEMP")
cards = {}
for line in open(RULES, encoding="utf-8"):
    d = json.loads(line); cards[d["Name"]] = d
    for face in d["Name"].split(" // "): cards.setdefault(face, d)
recs = []
for path in sys.argv[1:]:
    for line in open(path, encoding="utf-8"):
        if line.strip() and not line.lstrip().startswith("//"):
            o = json.loads(line); recs.append((path, o))
rows = [f"{cards[o['Card']]['Name']}\t{cards[o['Card']]['Types']}\t{o['Text']}" for _, o in recs]
open(f"{TMP}/red-in.tsv", "w", encoding="utf-8").write("\n".join(rows) + "\n")
subprocess.run(["dotnet", f"{REPO}/ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll", "lowerlines", f"{TMP}/red-in.tsv", f"{TMP}/red-out.jsonl"], check=True)
for (path, o), out in zip(recs, open(f"{TMP}/red-out.jsonl", encoding="utf-8")):
    line = json.loads(out)["Lines"][0]
    if line["Opaque"] or not line["EngineClosed"]:
        continue
    same = json.dumps(line["Abilities"], sort_keys=True) == json.dumps(o["Abilities"], sort_keys=True)
    print("SAME" if same else "DIFF", os.path.basename(path), o["Card"], "|", o["Text"][:90])
    if not same:
        print("   grammar ", json.dumps(line["Abilities"])[:600]); print("   override", json.dumps(o["Abilities"])[:600])

"""Do the plays really show what the ledger says? mute.py <NNN> <parcel.txt> <rules.jsonl>

Takes from each card of the parcel what one of its lines does (all the first lines, then all the second, ...), runs the parcel's plays, and lists the
lines whose loss no play of the card noticed. Run it from a checkout whose MTGEngine.CardTests is built. Reminder lines without a record are left out.
"""
import json, os, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2]
number, parcel, rules = sys.argv[1:4]
starred = {}
for block in re.split(r"^## ", Path(parcel).read_text(encoding="utf-8"), flags=re.M)[1:]:
    head, *lines = block.rstrip("\n").split("\n")
    starred[head.split(" | ")[0]] = {x[2:] for x in lines if x.startswith("* ")}
rows = [(x.split("\t") + ["", ""])[:3] for x in (root / f"tools/validate/ledger/{number}.tsv").read_text(encoding="utf-8-sig").splitlines()]
tests = {c: re.split(r"[ ,;]+", t.strip()) for c, v, t in rows if v in ("ok", "fixed")}
lines = {}
for raw in open(rules, encoding="utf-8"):
    card = json.loads(raw)
    if card["Name"] in tests:
        lines[card["Name"]] = [(x["Text"], bool(x["Abilities"])) for f in (card, card.get("Back") or {}) for x in f.get("Lines") or []]
folder = Path(tempfile.mkdtemp())
(folder / "cards.txt").write_text("\n".join(tests), encoding="utf-8")


def failed(n):
    env = dict(os.environ, CARD_CORPUS=rules, CARD_MUTED=str(folder / "cards.txt"), CARD_MUTE=str(n), DOTNET_DefaultStackSize="1000000")
    subprocess.run(["dotnet", "test", str(root / "MTGEngine.CardTests"), "--no-build", "--nologo", "--filter", f"FullyQualifiedName~Parcel{number}", "--logger", f"trx;LogFileName={folder / f'{n}.trx'}"],
                   env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=300)
    return {x.get("testName").split("(")[0].rsplit(".", 1)[-1] for x in ET.parse(folder / f"{n}.trx").iter() if x.tag.endswith("UnitTestResult") and x.get("outcome") == "Failed"}


most = max(map(len, lines.values()))
with ThreadPoolExecutor(3) as pool:
    lost = list(pool.map(failed, range(-1, most)))
print("failing with nothing muted:", sorted(lost[0]))
total = 0
for card, found in sorted(lines.items()):
    for n, (text, does) in enumerate(found):
        if does:
            total += 1
            if not lost[n + 1] & set(tests[card]):
                mark = "*" if any(text in x for k, x in starred.items() if k in (card, *card.split(" // "))) else " "
                print(f"unnoticed {mark} {card} | {text[:150]}")
print(total, "lines muted")

"""Do the plays really show what the ledger says? mute.py <NNN> <parcel.txt> <rules.jsonl> [card ...]

Takes from each card of the parcel what one of its lines does (all the first lines, then all the second, ...), runs the parcel's plays, and lists the
lines whose loss no play of the card noticed. A test that the ledger gives to one card alone counts with all its rows. Where it's given to several,
only the rows that name the card count for it, and "doubtful" are the lines only a row that doesn't name it noticed. Run it from a checkout whose
MTGEngine.CardTests is built. Reminder lines without a record are left out. All cards of the parcel lose their line in the same run, so a play may
fail for a helper that is a card of the parcel too: name cards at the end, and only those lose theirs.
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
alone = set(sys.argv[4:]) or set(tests)
lines = {}
for raw in open(rules, encoding="utf-8"):
    card = json.loads(raw)
    if card["Name"] in alone & set(tests):
        lines[card["Name"]] = [(x["Text"], bool(x["Abilities"])) for f in (card, card.get("Back") or {}) for x in f.get("Lines") or []]
folder = Path(tempfile.mkdtemp())
(folder / "cards.txt").write_text("\n".join(lines), encoding="utf-8")


def ran(n):
    """Each test that ran, by its method: what its row says, and whether it failed."""
    env = dict(os.environ, CARD_CORPUS=rules, CARD_MUTED=str(folder / "cards.txt"), CARD_MUTE=str(n), DOTNET_DefaultStackSize="1000000")
    subprocess.run(["dotnet", "test", str(root / "MTGEngine.CardTests"), "--no-build", "--nologo", "--filter", f"FullyQualifiedName~Parcel{number}", "--logger", f"trx;LogFileName={folder / f'{n}.trx'}"],
                   env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=300)
    found = {}
    for x in ET.parse(folder / f"{n}.trx").iter():
        if x.tag.endswith("UnitTestResult"):
            method, _, row = x.get("testName").partition("(")
            found.setdefault(method.rsplit(".", 1)[-1], []).append((row.replace('\\"', '"'), x.get("outcome") == "Failed"))
    return found


def names(row, card):
    return any(x in row for x in (card, *card.split(" // ")))


def noticed(card, results):
    """True, False, or None where only a row that names another card of the parcel failed."""
    doubtful = False
    for method in tests[card]:
        rows = results.get(method, [])
        others = [x for x in tests if x != card and method in tests[x]]
        own = [x for x in rows if names(x[0], card)] if others else rows
        for row, lost in own or rows:
            if lost and (own or not any(names(row, x) for x in others)):
                return True
            doubtful |= lost
    return None if doubtful else False


most = max(map(len, lines.values()))
with ThreadPoolExecutor(3) as pool:
    results = list(pool.map(ran, range(-1, most)))
print("failing with nothing muted:", sorted(m for m, rows in results[0].items() if any(x[1] for x in rows)))
total = 0
for card, found in sorted(lines.items()):
    for n, (text, does) in enumerate(found):
        if does:
            total += 1
            if not (seen := noticed(card, results[n + 1])):
                mark = "*" if any(text in x for k, x in starred.items() if k in (card, *card.split(" // "))) else " "
                print(f"{'unnoticed' if seen is False else 'doubtful'} {mark} {card} | {text[:150]}")
print(total, "lines muted")

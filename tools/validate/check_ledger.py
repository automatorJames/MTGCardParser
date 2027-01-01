"""Checks an agent's ledger against its parcel and its tests: check_ledger.py <NNN> <parcel.txt>

Every card of the parcel has one row in ledger/NNN.tsv (card, verdict, tests, note); ok and fixed rows name tests that stand in Parcels/ParcelNNNTests.cs, aren't
skipped, and say the card's name in their body or data; open and skipped rows say why.
"""
import collections, re, sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
number, parcel = sys.argv[1:3]
# (A row may name a play of LooseEndsTests too, which went back to cards already done, or of CompanionTests or ParcelR13Tests.)
# (R07 is no parcel: the leads of castcheck and abilitycheck, played in LeadsTests. Give it a file of "## Card" lines made from its ledger.)
source = "\n\n".join((root / f"MTGEngine.CardTests/Parcels/{x}.cs").read_text(encoding="utf-8-sig").replace("\r\n", "\n") for x in ("LeadsTests" if number == "R07" else f"Parcel{number}Tests", "LooseEndsTests", "CompanionTests", "ParcelR13Tests"))
# A test is its attributes, its signature and its body, up to the next attribute at the same depth.
tests = {}
for block in re.split(r"\n\n(?=(?:    ///[^\n]*\n)*    \[(?:Fact|Theory))", source)[1:]:
    if m := re.search(r"public (?:async Task|void) (\w+)\(", block):
        tests[m[1]] = block
cards, seen = [], set()
for block in re.split(r"^## ", Path(parcel).read_text(encoding="utf-8"), flags=re.M)[1:]:
    name = block.split(" | ")[0].strip()
    # The back face follows its front with a heading of its own.
    if cards and name in cards[-1].split(" // ")[1:]:
        continue
    cards.append(name)
faults, rows = [], collections.Counter()
for i, row in enumerate((root / f"tools/validate/ledger/{number}.tsv").read_text(encoding="utf-8-sig").splitlines(), 1):
    cells = (row.split("\t") + ["", "", ""])[:4]
    card, verdict, named, note = (x.strip() for x in cells)
    if card not in cards: faults.append(f"row {i}: {card!r} isn't in the parcel")
    if card in seen: faults.append(f"row {i}: {card} twice")
    seen.add(card); rows[verdict] += 1
    if verdict in ("ok", "fixed"):
        if not named: faults.append(f"{card}: no test")
        for t in re.split(r"[ ,;]+", named) if named else []:
            if t not in tests: faults.append(f"{card}: no test {t}")
            elif "Skip" in re.sub(r"///.*", "", tests[t].split("public ")[0]): faults.append(f"{card}: {t} is skipped")
        bodies = "".join(tests.get(t, "") for t in re.split(r"[ ,;]+", named))
        if not any(f'"{x}' in bodies for x in [card, *card.split(" // ")]): faults.append(f"{card}: its tests never name it")
    elif verdict in ("open", "skipped"):
        if len(note) < 8: faults.append(f"{card}: {verdict} without a reason")
    else: faults.append(f"{card}: verdict {verdict!r}")
faults += [f"{c}: no row" for c in cards if c not in seen]
print(f"{number}: {len(cards)} cards, {dict(rows)}, {len(tests)} tests, {len(faults)} faults")
print("\n".join(faults[:40]))
sys.exit(bool(faults))

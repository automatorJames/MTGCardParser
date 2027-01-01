"""Which abilities of the corpus a test has proved, and what is left, cut into parcels for agents that play cards.

    parcels.py <rules.jsonl> [--strict] [--out <folder>] [--size 150]

Two abilities have the same shape when their records differ only in numbers, colors, subtypes and names. A shape counts as proved when a card that
has it is in the ledger (tools/validate/ledger/*.tsv: card, verdict, tests, note) as ok or fixed, or when a test of MTGEngine.Tests was seen to fail
without it (old-tests.tsv, by mute_old.py; a row whose card has the shape no longer is void). Without --strict it's also enough that a test of
MTGEngine.Tests names a card that has it (which says less: the test may be about the card's other ability). A card the ledger calls open or skipped
isn't handed out again. With --out the fewest cards that show all the shapes left are written as parcel-NNN.txt, alike ones side by side,
with * before the lines to prove.
"""
import argparse, collections, glob, hashlib, heapq, json, re, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root / "tools" / "coverage"))
import todo

KEEP = {"$kind", "Quantifier", "Kind", "Events", "Event", "Relation", "Action", "Comparison", "Span", "Tense", "Cant", "Characteristic", "Zone", "Phase", "Direction", "Change"}
SKIP = {"Vocabulary", "Antecedent", "Binding", "Text", "Name", "Subtypes", "Colors", "Power", "Toughness", "Symbols", "Word"}


def shape(n):
    if isinstance(n, dict):
        return "(" + ",".join(f"{k}:{v}" if k in KEEP and isinstance(v, str) else f"{k}:{shape(v)}" if isinstance(v, (dict, list)) else k
                              for k, v in sorted(n.items(), key=lambda x: (x[0] != "$kind", x[0])) if v not in (None, False, {}, []) and k not in SKIP) + ")"
    return "[" + ",".join(sorted({shape(v) if isinstance(v, (dict, list)) else v if isinstance(v, str) else "#" for v in n})) + "]"


def read(raw):
    """The card's name, whether it plays, and its faces: heading and lines, each line's text with its shapes."""
    card, faces, front = json.loads(raw), [], None
    face = card
    while face:
        info = face.get("Info") or {}
        size = f"{info.get('Power')}/{info.get('Toughness')}" if info.get("Power") is not None else info.get("Loyalty") and f"loyalty {info['Loyalty']}"
        types = " ".join(str(x) for x in (info.get("Supertypes"), face.get("Types"), info.get("Subtypes") and "- " + str(info["Subtypes"])) if x)
        faces.append((" | ".join(str(x) for x in (face["Name"], types, info.get("ManaCost"), size) if x),
                      [(x["Text"], [shape(a) for a in x["Abilities"]] if todo.included(x["Text"]) else []) for x in face.get("Lines") or []]))
        face = face.get("Back")
    return card["Name"], bool(card.get("EngineClosed")), faces


def hashed(shape):
    return hashlib.sha256(shape.encode()).hexdigest()[:10]


def corpus(rules):
    """The cards, each as read() has it, and the verdicts of the ledger."""
    with ProcessPoolExecutor(8) as pool:
        cards = list(pool.map(read, open(rules, encoding="utf-8"), chunksize=500))
    verdicts = collections.defaultdict(set)
    for path in glob.glob(str(root / "tools/validate/ledger/*.tsv")):
        for row in open(path, encoding="utf-8-sig"):
            cells = row.rstrip("\r\n").split("\t")
            if len(cells) > 1:
                verdicts[cells[0]].add(cells[1])
    return cards, verdicts


def left(rules):
    """The shapes of cards in scope that no ledger proves, whatever older tests show."""
    cards, verdicts = corpus(rules)
    out, every, proved = todo.PINNED | todo.NOT_LEGAL | todo.ARENA_ONLY, set(), set()
    for name, closed, faces in cards:
        if closed and name.split(" // ")[0] not in out:
            shapes = {s for _, lines in faces for _, found in lines for s in found}
            every |= shapes
            if verdicts[name] & {"ok", "fixed"}:
                proved |= shapes
    return every - proved


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("rules"); ap.add_argument("--strict", action="store_true"); ap.add_argument("--out"); ap.add_argument("--size", type=int, default=150)
    args = ap.parse_args()
    cards, verdicts = corpus(args.rules)
    table = root / "tools/validate/old-tests.tsv"
    shown = collections.defaultdict(set)
    for row in table.read_text(encoding="utf-8").splitlines() if table.exists() else []:
        name, _, _, known, _ = row.split("\t")
        shown[name].add(known)
    quoted = set()
    if not args.strict:
        for path in (root / "MTGEngine.Tests").glob("*.cs"):
            quoted.update(re.findall(r'"([^"\n]{2,120})"', path.read_text(encoding="utf-8-sig")))
    out = todo.PINNED | todo.NOT_LEGAL | todo.ARENA_ONLY
    proved, of, count = set(), {}, collections.Counter()
    for name, closed, faces in cards:
        front = name.split(" // ")[0]
        shapes = {s for _, lines in faces for _, found in lines for s in found}
        if not closed or front in out:
            count["out of scope"] += 1
            continue
        of[name] = shapes
        if verdicts[name] & {"ok", "fixed"} or name in quoted or front in quoted:
            proved |= shapes
        elif name in shown:
            proved |= {s for s in shapes if hashed(s) in shown[name]}
    every = set().union(*of.values())
    print(f"{len(of):,} cards in scope ({count['out of scope']} out); {len(every):,} shapes of ability, {len(every & proved):,} proved ({len(every & proved) / len(every):.1%})")
    print(f"{sum(s <= proved for s in of.values()):,} cards have every ability proved, on themselves or on a card alike; {sum(bool(v) for v in verdicts.values()):,} cards in the ledger")
    if not args.out:
        return
    left = {n: s - proved for n, s in of.items() if s - proved and not verdicts[n]}
    heap, taken, picked = [(-len(s), n) for n, s in left.items()], set(), []
    heapq.heapify(heap)
    while heap:
        k, n = heapq.heappop(heap)
        s = left[n] - taken
        if len(s) == -k:
            taken |= s; picked.append((n, s))
        elif s:
            heapq.heappush(heap, (-len(s), n))
    byname = {n: faces for n, _, faces in cards}
    # Alike ones side by side: by the longest shape each has to prove.
    picked.sort(key=lambda x: max(x[1], key=len))
    folder = Path(args.out); folder.mkdir(parents=True, exist_ok=True)
    parcels, weight = [[]], 0
    for n, s in picked:
        if weight + len(s) > args.size:
            parcels.append([]); weight = 0
        weight += len(s)
        parcels[-1].append("\n".join(f"## {head}\n" + "\n".join(("* " if s & set(found) else "  ") + text for text, found in lines) for head, lines in byname[n]))
    for i, p in enumerate(parcels, 1):
        (folder / f"parcel-{i:03}.txt").write_text("\n".join(p) + "\n", encoding="utf-8", newline="\n")
    print(f"{len(taken):,} shapes left, on {len(picked):,} cards, in {len(parcels)} parcels")


if __name__ == "__main__":
    main()

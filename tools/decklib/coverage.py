"""How much of the card pool the deck library (and the player's own decks) covers.

Usage: python -I tools/decklib/coverage.py [--by tag-prefix] [--missing N] [--write uncovered.txt]

Counts the distinct pool cards in at least one deck, overall and per source folder (or per value of a tag prefix, such as
"product:" or "year:"), with how many cards each adds that no earlier group did, and lists cards still uncovered.
"""
import argparse
import collections
import glob
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import LIBRARY, LOCAL, Pool  # noqa: E402

BASICS = {"Plains", "Island", "Swamp", "Mountain", "Forest", "Wastes"}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--by", default=None, help="group by a tag prefix (e.g. product:, year:, format:) instead of source folder")
    ap.add_argument("--missing", type=int, default=0, help="print this many uncovered cards")
    ap.add_argument("--write", default=None, help="write every uncovered card name to this file")
    args = ap.parse_args()
    pool = Pool()
    target = {n for n in pool.cards if n not in BASICS and not n.startswith("Snow-Covered ")}

    groups = collections.defaultdict(set)
    decks = collections.Counter()
    playable = collections.Counter()
    for path in glob.glob(os.path.join(LIBRARY, "**", "*.json"), recursive=True):
        d = json.load(open(path, encoding="utf-8"))
        cards = {e["name"] for e in d["main"] + d["sideboard"]} & target
        keys = [os.path.relpath(path, LIBRARY).split(os.sep)[0]] if not args.by else [t for t in d["tags"] if t.startswith(args.by)] or ["(none)"]
        for k in keys:
            groups[k] |= cards
            decks[k] += 1
            playable[k] += not d["unknown"]
    for path in glob.glob(os.path.join(LOCAL, "MTGDuel", "decks", "*.json")):
        d = json.load(open(path, encoding="utf-8"))
        groups["(player decks)"] |= {e["name"] for e in d.get("main", [])} & target
        decks["(player decks)"] += 1

    covered = set()
    print(f"{'group':40} {'decks':>6} {'playable':>8} {'cards':>6} {'new':>6}")
    for k in sorted(groups, key=lambda k: -len(groups[k])):
        new = groups[k] - covered
        covered |= groups[k]
        print(f"{k[:40]:40} {decks[k]:6} {playable[k]:8} {len(groups[k]):6} {len(new):6}")
    print(f"\ncovered {len(covered)} of {len(target)} pool cards ({100 * len(covered) / len(target):.1f}%), {len(target) - len(covered)} uncovered")
    rest = sorted(target - covered)
    if args.missing:
        print(rest[:args.missing])
    if args.write:
        open(args.write, "w", encoding="utf-8").write("\n".join(rest) + "\n")


if __name__ == "__main__":
    main()

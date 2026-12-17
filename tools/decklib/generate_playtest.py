"""Generates playtest decks: playable, cohesive in color, and made of the cards the deck library holds least, so playtests
put every card in the pool into play. Into library/playtest.

Usage: python -I tools/decklib/generate_playtest.py [--decks N] [--seed S] [--copies 2] [--only-uncovered]

Each deck is mono- or two-colored by default, three- or five-colored with --colors 3,5 (colorless cards go in any): 24 lands (the colors' basics, with up to four nonbasic lands
of its colors) and 36 spells, two copies of each by default, in the proportions of an average deck (about 16 creature
slots, then instants, sorceries, artifacts, enchantments, a planeswalker or battle) along an ordinary mana curve. A card is
chosen with a weight that falls with the number of library decks already holding it, uncovered cards far first, and each
card is used once across a run before any is used again. The decks are tagged playtest and generated, with their colors.
"""
import argparse
import collections
import glob
import itertools
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import LIBRARY, Pool, build, save  # noqa: E402

BASIC = {"W": "Plains", "U": "Island", "B": "Swamp", "R": "Mountain", "G": "Forest"}
# Slots of 36 spell cards by main type (a card of two types fills the first that fits), and a curve by mana value.
TYPES = [("Creature", 16), ("Instant", 5), ("Sorcery", 5), ("Artifact", 3), ("Enchantment", 4), ("Planeswalker", 1), ("Battle", 1), ("Kindred", 1)]
CURVE = {0: 1, 1: 4, 2: 9, 3: 9, 4: 7, 5: 4, 6: 2}  # 6 = six or more


def usage(seed):
    """How many library decks hold each card (the playtest decks of this seed, about to be made again, left out)."""
    count = collections.Counter()
    for path in glob.glob(os.path.join(LIBRARY, "**", "*.json"), recursive=True):
        if os.path.basename(path).startswith(f"playtest-{seed}-"):
            continue
        d = json.load(open(path, encoding="utf-8"))
        count.update({e["name"] for e in d["main"] + d["sideboard"]})
    return count


def kind(card):
    types = card.get("types", [])
    for t, _ in TYPES:
        if t in types:
            return t
    return "Land" if "Land" in types else None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--decks", type=int, default=200)
    ap.add_argument("--seed", type=int, default=1)
    ap.add_argument("--copies", type=int, default=2)
    ap.add_argument("--colors", default="1,2", help="how many colors a deck has, in turns (\"3,5\": three-color and five-color decks)")
    ap.add_argument("--only-uncovered", action="store_true", help="only cards no library deck holds (besides lands and fillers)")
    args = ap.parse_args()
    rng = random.Random(args.seed)
    pool = Pool()
    used = usage(args.seed)
    cards = [c for c in pool.cards.values() if c["name"] not in BASIC.values() and not c["name"].startswith("Snow-Covered ")]
    spent = collections.Counter()  # times generated decks already used a card this run

    def weight(c):
        n = used[c["name"]] + 10 * spent[c["name"]]
        return 1000.0 if n == 0 else 1.0 / (1 + n) ** 2

    combos = [combo for k in map(int, args.colors.split(",")) for combo in itertools.combinations("WUBRG", k)]
    written = 0
    for i in range(args.decks):
        colors = combos[i % len(combos)]
        fits = [c for c in cards if set(c.get("identity", [])) <= set(colors)]
        # A deck of its colors: colorless cards (artifacts, mostly) are a few of its spells, not most of them.
        spells, chosen = [], set()

        def tint(c):
            return 1.0 if c.get("identity") else 0.0 if sum(1 for x in spells if not x.get("identity")) >= 4 else 0.15

        per_value = collections.Counter()
        for t, slots in TYPES:
            candidates = [c for c in fits if kind(c) == t and c["name"] not in chosen and (not args.only_uncovered or used[c["name"]] == 0)]
            for _ in range(max(1, slots // args.copies) if slots else 0):
                if not candidates:
                    break
                # Keep to the curve: a mana value whose slots are full weighs little.
                ws = [weight(c) * tint(c) * (0.05 if per_value[min(int(c.get("manaValue") or 0), 6)] * args.copies >= CURVE[min(int(c.get("manaValue") or 0), 6)] * 1.3 else 1) for c in candidates]
                pick = rng.choices(candidates, ws)[0]
                candidates.remove(pick)
                chosen.add(pick["name"])
                spells.append(pick)
                per_value[min(int(pick.get("manaValue") or 0), 6)] += 1
        # Fill to 36 spell cards with anything of its colors.
        rest = [c for c in fits if kind(c) not in (None, "Land") and c["name"] not in chosen and c.get("identity")]
        while len(spells) * args.copies < 36 and rest:
            pick = rng.choices(rest, [weight(c) for c in rest])[0]
            rest.remove(pick)
            chosen.add(pick["name"])
            spells.append(pick)
        lands = [c for c in fits if kind(c) == "Land" and c["name"] not in chosen and "Basic" not in c.get("typeLine", "")]
        nonbasic = []
        for _ in range(4 // args.copies):
            if lands:
                pick = rng.choices(lands, [weight(c) for c in lands])[0]
                lands.remove(pick)
                nonbasic.append(pick)
        main = [{"name": c["name"], "count": min(args.copies, c.get("limit") or args.copies)} for c in spells]
        main += [{"name": c["name"], "count": args.copies} for c in nonbasic]
        basics = 60 - sum(e["count"] for e in main)
        for k, color in enumerate(colors):
            main.append({"name": BASIC[color], "count": basics // len(colors) + (1 if k < basics % len(colors) else 0)})
        for c in spells + nonbasic:
            spent[c["name"]] += 1
        code = "".join(colors)
        name = f"Playtest {code} #{args.seed}-{i + 1}: " + ", ".join(c["name"].split(" // ")[0] for c in spells[:2])
        deck = build(pool, f"playtest-{args.seed}-{i + 1:04d}-{code.lower()}", name, main, [],
                     tags=["playtest", "generated", "colors:" + code.lower(), "seed:" + str(args.seed)],
                     source={"site": "generated"}, notes=f"Generated (seed {args.seed}) from the cards the library holds least, to put them in play.")
        save(deck, "playtest")
        written += 1
    fresh = sum(1 for n in spent if used[n] == 0)
    print(f"{written} decks; {len(spent)} distinct cards used, {fresh} of them in no other library deck")


if __name__ == "__main__":
    main()

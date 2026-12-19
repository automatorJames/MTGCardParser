"""Imports MTGJSON's preconstructed products (AllDeckFiles) into the deck library, under the source "mtgjson".

Usage: python -I tools/decklib/import_mtgjson.py [AllDeckFiles folder]

Keeps every product that is a deck to play: theme decks, intro packs, duel decks, Commander decks, World Championship
decks and the like as they are; half-decks (Jumpstart packs, Halfdecks, Portal-era starter halves) paired within their
set into one deck, as they're played. Products that are card collections rather than decks (Secret Lair drops, set
redemptions, land packs, deck builder's toolkits) are left out.
"""
import collections
import glob
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import WORK, Pool, build, save, slug  # noqa: E402

NOT_DECKS = {
    "Secret Lair Drop", "MTGO Redemption", "Deck Builder's Toolkit", "Bundle Land Pack", "Box Set",
    "Booster Battle Pack Packet", "Welcome Booster", "Demo Deck", "Advanced Pack", "San Diego Comic Con Promos",
    "Addon", "Enemy Deck", "Challenge Deck",
}
TOURNAMENT = {"World Championship Deck": "worlds", "Pro Tour Deck": "pro-tour"}
SINGLETON = {"Commander Deck": "commander", "MTGO Commander Deck": "commander", "Historic Brawl Precon Deck": "brawl", "Brawl Deck": "brawl"}


def entries(cards):
    return [{"name": c["name"], "count": c["count"],
             "printing": f"{c['setCode'].lower()}:{c['number']}" if c.get("setCode") and c.get("number") else None} for c in cards]


def size(d):
    return sum(c["count"] for c in d["mainBoard"]) + sum(c["count"] for c in d.get("commander", []))


def tags_of(d):
    kind = d["type"]
    tags = ["precon", "source:mtgjson", "product:" + slug(kind), "set:" + d["code"].lower(), "year:" + d["releaseDate"][:4]]
    if kind in TOURNAMENT:
        tags += ["tournament", TOURNAMENT[kind]]
    if kind in SINGLETON:
        tags += ["singleton", SINGLETON[kind]]
    if kind == "Shandalar Enemy Deck":
        tags.append("shandalar")
    return tags


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(WORK, "dl-mtgjson", "decks", "AllDeckFiles")
    pool = Pool()
    whole, halves, skipped = [], collections.defaultdict(list), collections.Counter()
    for path in sorted(glob.glob(os.path.join(folder, "*.json"))):
        d = json.load(open(path, encoding="utf-8"))["data"]
        d["file"] = os.path.splitext(os.path.basename(path))[0]
        if d["type"] in NOT_DECKS:
            skipped[d["type"]] += 1
        elif size(d) >= 40:
            whole.append(d)
        elif size(d) >= 15:
            halves[(d["code"], d["type"])].append(d)
        else:
            skipped["(too small) " + d["type"]] += 1

    written, unknown = 0, collections.Counter()
    for d in whole:
        fmt = SINGLETON.get(d["type"])
        deck = build(pool, slug(d["file"]), d["name"], entries(d.get("commander", []) + d["mainBoard"]), entries(d.get("sideBoard", [])),
                     tags=tags_of(d), fmt=fmt, commanders=[c["name"] for c in d.get("commander", [])],
                     source={"site": "mtgjson", "product": d["type"], "date": d["releaseDate"], "url": d.get("source") if isinstance(d.get("source"), str) else None},
                     notes=f"{d['type']} from {d['code']} ({d['releaseDate']}), from MTGJSON.")
        save(deck, "mtgjson")
        written += 1
        unknown.update(deck["unknown"])

    paired = 0
    for (code, kind), packs in sorted(halves.items()):
        packs.sort(key=lambda x: x["name"])
        random.Random(code + kind).shuffle(packs)
        for a, b in zip(packs[0::2], packs[1::2]):
            names = f"{a['name']} + {b['name']}"
            deck = build(pool, slug(f"{a['file']}-{b['name']}"), names, entries(a["mainBoard"]) + entries(b["mainBoard"]), [],
                         tags=tags_of(a) + ["half-deck", "paired"], fmt=None,
                         source={"site": "mtgjson", "product": kind, "date": a["releaseDate"]},
                         notes=f"Two {kind} products from {code} ({a['releaseDate']}) played together, from MTGJSON.")
            save(deck, "mtgjson")
            paired += 1
            unknown.update(deck["unknown"])

    print(f"{written} decks, {paired} paired half-decks; skipped {sum(skipped.values())}: {dict(skipped)}")
    print(f"{len(unknown)} card names not in the pool, most common: {unknown.most_common(15)}")


if __name__ == "__main__":
    main()

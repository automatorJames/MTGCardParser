"""Imports tournament decklists from a clone of Badaro/MTGODecklistCache (MTGO, Melee, Topdeck, Manatraders) into the
deck library, under library/<site>.

Usage: python -I tools/decklib/import_tournaments.py [cache Tournaments folder] [--quota N]

The cache holds hundreds of thousands of lists, most of them near-copies of the same few decks a month, so not all are
kept: oldest first, a deck is kept when it holds a card no deck in the library has yet (coverage), and besides those up
to --quota of the best finishes per format a month (variety); exact copies of a kept list are left out. Player names
are not kept. A deck is named by its format, its colors and its two most-played spells, with the event it came from.
"""
import argparse
import collections
import glob
import hashlib
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import LIBRARY, WORK, Pool, build, save, slug  # noqa: E402

FORMATS = ["premodern", "pauper", "vintage", "legacy", "modern", "pioneer", "standard", "explorer", "historic", "alchemy",
           "timeless", "oldschool", "old-school", "duel-commander", "commander", "limited", "sealed", "draft", "peasant"]
SITES = {"mtgo.com": "mtgo", "mtgo.com_limited_data": "mtgo", "melee.gg": "melee", "topdeck.gg": "topdeck", "manatraders.com": "manatraders"}


def format_of(name):
    s = slug(name)
    for f in FORMATS:
        if f in s:
            return {"old-school": "oldschool", "sealed": "limited", "draft": "limited", "duel-commander": "commander"}.get(f, f)
    return None


def rank(result):
    """Smaller is better: "1st Place" 1, "5-0" 0 (a perfect league), "3-2" 2, otherwise 99."""
    if not result:
        return 99
    m = re.match(r"(\d+)(st|nd|rd|th)", result)
    if m:
        return int(m.group(1))
    m = re.match(r"(\d+)-(\d+)", result)
    if m:
        return int(m.group(2))
    return 99


def library_cards():
    cards = set()
    for path in glob.glob(os.path.join(LIBRARY, "**", "*.json"), recursive=True):
        d = json.load(open(path, encoding="utf-8"))
        cards.update(e["name"] for e in d["main"] + d["sideboard"])
    return cards


def describe(pool, main, fmt, colors):
    spells = [e for e in sorted(main, key=lambda e: -e["count"])
              if (c := pool.cards.get(e["name"])) and "Land" not in c.get("types", [])]
    top = ", ".join(e["name"].split(" // ")[0] for e in spells[:2])
    return f"{(fmt or 'Constructed').capitalize()} {''.join(colors) or 'C'}: {top}"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folder", nargs="?", default=os.path.join(WORK, "dl-mtgodecklistcache", "Tournaments"))
    ap.add_argument("--quota", type=int, default=6, help="best finishes kept per format a month, besides decks that add cards")
    args = ap.parse_args()
    pool = Pool()
    covered = library_cards()
    seen = set()
    quota = collections.Counter()
    kept = collections.Counter()
    why = collections.Counter()
    unknown = collections.Counter()

    files = []
    for site_folder, site in SITES.items():
        for path in glob.glob(os.path.join(args.folder, site_folder, "**", "*.json"), recursive=True):
            files.append((os.path.relpath(path, os.path.join(args.folder, site_folder)).replace(os.sep, "/"), site_folder, site, path))
    files.sort()
    print(f"{len(files)} tournaments")
    for n, (rel, site_folder, site, path) in enumerate(files):
        try:
            t = json.load(open(path, encoding="utf-8"))
        except (json.JSONDecodeError, UnicodeDecodeError):
            continue
        event = t.get("Tournament") or {}
        name, date = event.get("Name") or "", (event.get("Date") or "")[:10]
        fmt = "limited" if site_folder.endswith("limited_data") and "limited" in slug(name) else format_of(name)
        decks = sorted(t.get("Decks") or [], key=lambda d: rank(d.get("Result")))
        for d in decks:
            main_raw = [{"name": c["CardName"], "count": c["Count"]} for c in d.get("Mainboard") or [] if c.get("CardName")]
            side_raw = [{"name": c["CardName"], "count": c["Count"]} for c in d.get("Sideboard") or [] if c.get("CardName")]
            if sum(e["count"] for e in main_raw) < 40:
                continue
            resolved = {pool.resolve(e["name"]) for e in main_raw + side_raw} - {None}
            signature = hashlib.sha1(json.dumps(sorted((e["name"], e["count"]) for e in main_raw + side_raw)).encode()).hexdigest()
            if signature in seen:
                continue
            adds = resolved - covered
            month = (fmt, date[:7])
            if adds:
                why["adds cards"] += 1
            elif quota[month] < args.quota and rank(d.get("Result")) <= 8:
                quota[month] += 1
                why["quota"] += 1
            else:
                continue
            seen.add(signature)
            covered |= resolved
            tags = ["netdeck", "tournament", "source:" + site, "year:" + date[:4]] + (["format:" + fmt] if fmt else [])
            if fmt == "commander":
                tags += ["commander", "singleton"]
            elif fmt == "limited":
                tags.append("limited")
            deck_id = slug(f"{date}-{name}")[:80] + "-" + signature[:8]
            deck = build(pool, deck_id, "", main_raw, side_raw, tags=tags, fmt=fmt,
                         source={"site": site, "url": d.get("AnchorUri") if site == "mtgo" else event.get("Uri"), "date": date, "event": name, "placing": d.get("Result")},
                         notes=f"{d.get('Result') or 'Played'} at {name} ({date}), from the MTGODecklistCache.")
            colors = sorted({c for e in deck["main"] for c in (pool.cards.get(e["name"]) or {}).get("colors", [])}, key="WUBRG".index)
            deck["name"] = f"{describe(pool, deck['main'], fmt, colors)} ({name} {date})"
            save(deck, site)
            kept[site] += 1
            unknown.update(deck["unknown"])
        if n % 2000 == 0:
            print(f"  {n} tournaments read, {sum(kept.values())} decks kept, {len(covered)} cards covered", flush=True)
    print(f"kept {dict(kept)}: {dict(why)}; {len(covered)} card names covered")
    print(f"{len(unknown)} names not in the pool, most common: {unknown.most_common(10)}")


if __name__ == "__main__":
    main()

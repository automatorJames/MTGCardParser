"""Imports MTGTop8's tournament top-8 decklists into the deck library, under the source "mtgtop8", in two passes.

Usage:
  python -I tools/decklib/import_mtgtop8.py index [FORMAT ...]     every deck's archetype, event, rank and date (25 a page)
  python -I tools/decklib/import_mtgtop8.py fetch [--per N] [--limit N]   the chosen decks' lists, into the library

MTGTop8 has some 640,000 decks, too many to fetch at one request a second, and most are copies of the same archetypes.
The index is cheap (a page lists 25); the fetch then picks, per format, the best-placed --per decks of each archetype
each year, and more of the rogue ones ("Other - ...", "Rogue", "Unknown") and of the singleton formats, whose every list
differs. Formats are taken in turns, the old and odd ones (Extended, Block, Highlander, Peasant, Premodern, Duel
Commander) first, so a fetch stopped early still has breadth. Everything fetched is cached: a rerun resumes. Player
names are not kept.
"""
import argparse
import collections
import html
import json
import os
import re
import sys
from datetime import datetime

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import WORK, Fetcher, Pool, build, save, slug  # noqa: E402

BASE = "https://mtgtop8.com/"
FORMATS = {  # code: (library format, singleton)
    "EX": ("extended", False), "BL": ("block", False), "HIGH": ("highlander", True), "CHL": ("canadian-highlander", True),
    "PEA": ("peasant", False), "PREM": ("premodern", False), "EDH": ("duel-commander", True), "cEDH": ("cedh", True),
    "VI": ("vintage", False), "HI": ("historic", False), "ALCH": ("alchemy", False), "EXP": ("explorer", False),
    "ST": ("standard", False), "LE": ("legacy", False), "PAU": ("pauper", False), "PI": ("pioneer", False), "MO": ("modern", False),
}
INDEX = os.path.join(WORK, "mtgtop8-index.jsonl")
ROW = re.compile(r"deck_ref\[\d+\] value=(\d+)>.*?<a href=event\?e=(\d+)&d=\d+&f=(\w+)>([^<]*)</a>.*?"
                 r"<a href=event\?e=\d+&f=\w+>([^<]*)</a>.*?<td class=S12 align=center>([^<]*)</td>\s*<td class=S11>([^<]*)</td>", re.S)
ROGUE = re.compile(r"^(other|rogue|unknown)", re.I)


def decode(data):
    try:
        return data.decode("utf-8")
    except UnicodeDecodeError:
        return data.decode("cp1252", errors="replace")


def index(fetch, codes):
    done = set()
    if os.path.exists(INDEX):
        done = {json.loads(line)["deck"] for line in open(INDEX, encoding="utf-8")}
    with open(INDEX, "a", encoding="utf-8", newline="\n") as out:
        for code in codes:
            page, pages = 1, None
            while pages is None or page <= pages:
                text = decode(fetch.post(BASE + "search", {"format": code, "current_page": page}, binary=True))
                if pages is None:
                    total = int(re.search(r"([\d,]+) decks matching", text).group(1).replace(",", ""))
                    pages = (total + 24) // 25
                    print(f"{code}: {total} decks, {pages} pages", flush=True)
                for deck, event, f, archetype, event_name, rank, date in ROW.findall(text):
                    if deck in done:
                        continue
                    done.add(deck)
                    try:
                        iso = datetime.strptime(date.strip(), "%d/%m/%y").strftime("%Y-%m-%d")
                    except ValueError:
                        iso = None
                    out.write(json.dumps({"deck": deck, "event": event, "format": f, "archetype": html.unescape(archetype.strip()),
                                          "eventName": html.unescape(event_name.strip()), "rank": rank.strip(), "date": iso}) + "\n")
                out.flush()
                if page % 100 == 0:
                    print(f"  {code} page {page}/{pages}", flush=True)
                page += 1


def rank_key(rank):
    m = re.match(r"(\d+)", rank or "")
    return int(m.group(1)) if m else 99


def choose(rows, per):
    """Per format, in turns: the best-placed `per` of each archetype a year (four times that for rogue archetypes and in singleton formats)."""
    by_format = collections.defaultdict(list)
    groups = collections.defaultdict(list)
    for r in rows:
        groups[(r["format"], r["archetype"], (r["date"] or "????")[:4])].append(r)
    for (f, archetype, _), group in groups.items():
        take = per * (4 if ROGUE.match(archetype) or FORMATS.get(f, ("", False))[1] else 1)
        by_format[f] += sorted(group, key=lambda r: rank_key(r["rank"]))[:take]
    queues = [sorted(by_format[c], key=lambda r: (rank_key(r["rank"]), r["date"] or "")) for c in FORMATS if by_format.get(c)]
    order = []
    while any(queues):
        for q in queues:
            if q:
                order.append(q.pop(0))
    return order


def parse(text):
    main, side, target = [], [], "main"
    for line in text.replace("\r\n", "\n").split("\n"):
        line = line.strip()
        if not line:
            continue
        if line.lower().startswith("sideboard"):
            target = "side"
            continue
        m = re.match(r"^(\d+)\s+(.+)$", line)
        if m:
            (main if target == "main" else side).append({"name": m.group(2).strip(), "count": int(m.group(1))})
    return main, side


def fetch_decks(fetch, per, limit):
    pool = Pool()
    rows = [json.loads(line) for line in open(INDEX, encoding="utf-8")]
    chosen = choose(rows, per)
    print(f"{len(rows)} decks indexed, {len(chosen)} chosen", flush=True)
    written = 0
    unknown = collections.Counter()
    for n, r in enumerate(chosen[:limit] if limit else chosen):
        text = decode(fetch.get(f"{BASE}mtgo?d={r['deck']}", binary=True))
        main, side = parse(text)
        if sum(e["count"] for e in main) < 40:
            continue
        fmt, singleton = FORMATS.get(r["format"], (r["format"].lower(), False))
        year = (r["date"] or "")[:4]
        tags = ["netdeck", "tournament", "source:mtgtop8", "format:" + fmt, "archetype:" + slug(r["archetype"])] + (["year:" + year] if year else [])
        if singleton:
            tags.append("singleton")
        if fmt in ("duel-commander", "cedh"):
            tags.append("commander")
        if ROGUE.match(r["archetype"]):
            tags.append("rogue")
        deck = build(pool, f"{slug(r['format'])}-{r['deck']}", f"{r['archetype']} ({r['eventName']} {r['date'] or ''})".replace(" )", ")"), main, side,
                     tags=tags, fmt=fmt,
                     source={"site": "mtgtop8", "url": f"{BASE}event?e={r['event']}&d={r['deck']}&f={r['format']}", "date": r["date"], "event": r["eventName"], "placing": r["rank"]},
                     notes=f"{r['archetype']}, placed {r['rank']} at {r['eventName']} ({r['date']}), from MTGTop8.")
        save(deck, "mtgtop8")
        written += 1
        unknown.update(deck["unknown"])
        if n % 500 == 0:
            print(f"  {n}/{len(chosen)} fetched, {written} written", flush=True)
    print(f"{written} decks written; {len(unknown)} names not in the pool, most common: {unknown.most_common(10)}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("command", choices=["index", "fetch"])
    ap.add_argument("formats", nargs="*", default=list(FORMATS))
    ap.add_argument("--per", type=int, default=3)
    ap.add_argument("--limit", type=int, default=0)
    args = ap.parse_args()
    fetch = Fetcher("dl-mtgtop8", delay=1.0, agent="Mozilla/5.0 (compatible; deck-library-builder/1.0; personal, non-commercial)")
    if args.command == "index":
        index(fetch, args.formats)
    else:
        fetch_decks(fetch, args.per, args.limit)


if __name__ == "__main__":
    main()

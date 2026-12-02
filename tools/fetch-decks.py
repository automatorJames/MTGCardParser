"""Fetch recent tournament decklists by archetype from MTGTop8 into decks/<format>/<archetype>/<deck id>.txt.

Usage: python tools/fetch-decks.py [format=PREM] [per_archetype=4]
Formats: PREM (Premodern), PAU (Pauper). Each file is the main deck and sideboard as MTGTop8 exports them, after
comment lines naming the archetype, the event and the source. Already-fetched decks are skipped; one request a second.
"""
import os
import re
import sys
import time
import urllib.request

FORMATS = {"PREM": "premodern", "PAU": "pauper"}
BASE = "https://mtgtop8.com/"


def get(path):
    request = urllib.request.Request(BASE + path, headers={"User-Agent": "Mozilla/5.0"})
    with urllib.request.urlopen(request, timeout=30) as response:
        raw = response.read()
        charset = response.headers.get_content_charset() or "utf-8"
        text = raw.decode(charset, errors="replace")
    time.sleep(1)
    return text


def slug(name):
    return re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-")


def main():
    fmt = sys.argv[1] if len(sys.argv) > 1 else "PREM"
    per = int(sys.argv[2]) if len(sys.argv) > 2 else 4
    root = os.path.join("decks", FORMATS[fmt])
    page = get(f"format?f={fmt}")
    archetypes = []
    for a, meta, name in re.findall(r"archetype\?a=(\d+)&meta=(\d+)&f=" + fmt + r"[^>]*>([^<]+)<", page):
        if name.startswith("Other") or any(x[0] == a for x in archetypes):
            continue
        archetypes.append((a, meta, name.strip()))
    print(f"{len(archetypes)} archetypes")
    for a, meta, name in archetypes:
        folder = os.path.join(root, slug(name))
        os.makedirs(folder, exist_ok=True)
        listing = get(f"archetype?a={a}&meta={meta}&f={fmt}")
        decks = []
        for e, d in re.findall(r"event\?e=(\d+)&d=(\d+)&f=" + fmt, listing):
            if d not in [x[1] for x in decks]:
                decks.append((e, d))
        for e, d in decks[:per]:
            path = os.path.join(folder, f"{d}.txt")
            if os.path.exists(path):
                continue
            text = get(f"mtgo?d={d}").replace("\r\n", "\n").strip()
            if not re.match(r"^\d+ ", text):
                print(f"  {name} {d}: not a decklist, skipped")
                continue
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.write(f"# {name}\n# {BASE}event?e={e}&d={d}&f={fmt}\n{text}\n")
        print(f"  {name}: {min(per, len(decks))} decks")


if __name__ == "__main__":
    main()

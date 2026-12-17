"""Shared pieces of the deck library: where it lives, resolving card names to the pool's, writing a deck, polite fetching.

The library is a folder of decks gathered from the net (preconstructed products, tournament lists, community lists,
generated playtest decks), one JSON file each, in the same shape as the duel's saved decks plus where the deck came from
and its tags:

    {"id", "name", "main": [{"name", "count", "printing"}], "sideboard": [...], "notes", "format",
     "tags": [...], "source": {"site", "url", "date", "event", "placing", "product"}, "commanders": [...],
     "unknown": [names the pool doesn't have]}

Tags say what kind of deck it is, so thousands of them stay sortable: the kind (precon, netdeck, tournament, community,
playtest, custom), the construction (singleton, commander, half-deck), the format (format:pauper), the source
(source:mtgjson), the product (product:theme-deck), the era (year:1997) and the set (set:tmp). The player names in
tournament lists are not kept.
"""
import json
import os
import re
import time
import unicodedata
import urllib.error
import urllib.parse
import urllib.request

LOCAL = os.environ.get("LOCALAPPDATA", os.path.expanduser("~"))
LIBRARY = os.path.join(LOCAL, "MTGDuel", "library")
WORK = os.path.join(LOCAL, "MTGDuel", "library-work")
POOL_URL = "http://localhost:5385/api/pool"
USER_AGENT = "deck-library-builder/1.0 (personal, non-commercial; one request a second)"


def slug(text):
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode()
    return re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")


def loose(name):
    text = unicodedata.normalize("NFKD", name).encode("ascii", "ignore").decode().lower()
    return re.sub(r"[^a-z0-9]+", "", text)


class Pool:
    """The cards a deck may hold (the duel's pool: every card the engine runs, basic lands and vanilla cards included)."""

    def __init__(self, path=None):
        path = path or os.path.join(WORK, "pool.json")
        if not os.path.exists(path):
            os.makedirs(os.path.dirname(path), exist_ok=True)
            with urllib.request.urlopen(POOL_URL, timeout=120) as r, open(path, "wb") as f:
                f.write(r.read())
        cards = json.load(open(path, encoding="utf-8"))["cards"]
        self.cards = {c["name"]: c for c in cards}
        self._exact = {}
        self._loose = {}
        # A card's own name before any face of another's: "Regrowth" is Regrowth, not Emeritus of Abundance // Regrowth.
        for faces in (False, True):
            for c in cards:
                for k in (c.get("faces", []) if faces else [c["name"]]):
                    self._exact.setdefault(k.lower(), c["name"])
                    self._loose.setdefault(loose(k), c["name"])

    def resolve(self, name):
        """A name as a list writes it ("Delver of Secrets", "Fire/Ice", "lim-dul's vault") as the pool names it, or None."""
        if not name:
            return None
        name = name.strip()
        for candidate in (name, name.replace("/", " // ") if "//" not in name else name, name.split(" // ")[0]):
            hit = self._exact.get(candidate.lower()) or self._exact.get(re.sub(r"\s+", " ", candidate).lower())
            if hit:
                return hit
        return self._loose.get(loose(name)) or self._loose.get(loose(name.split(" // ")[0]))


def merge(entries):
    """Entries with the same name and printing added together, in first-seen order."""
    out = {}
    for e in entries:
        key = (e["name"], e.get("printing"))
        if key in out:
            out[key]["count"] += e["count"]
        else:
            out[key] = dict(e)
    return list(out.values())


def build(pool, deck_id, name, main, sideboard=(), *, tags, source, fmt=None, notes="", commanders=()):
    """A library deck from raw entries (name, count, optional printing); names resolved to the pool's, the unknown kept."""
    unknown = []

    def fix(entries):
        fixed = []
        for e in entries:
            resolved = pool.resolve(e["name"])
            if resolved is None:
                unknown.append(e["name"])
            fixed.append({"name": resolved or e["name"], "count": int(e["count"]), "printing": e.get("printing")})
        return merge(fixed)

    deck = {
        "id": deck_id,
        "name": name,
        "main": fix(main),
        "sideboard": fix(sideboard),
        "notes": notes,
        "format": fmt,
        "tags": sorted(set(t for t in tags if t)),
        "source": {k: v for k, v in source.items() if v},
        "commanders": [pool.resolve(c) or c for c in commanders],
        "unknown": sorted(set(unknown)),
    }
    return deck


def colors_of(pool, entries):
    return sorted({c for e in entries for c in (pool.cards.get(e["name"]) or {}).get("colors", [])}, key="WUBRG".index)


def describe(pool, main, fmt, colors):
    """A deck named by what's in it: its format, colors and two most-played spells ("Modern UR: Murktide Regent, Ragavan")."""
    spells = [e for e in sorted(main, key=lambda e: -e["count"])
              if (c := pool.cards.get(e["name"])) and "Land" not in c.get("types", [])]
    top = ", ".join(e["name"].split(" // ")[0] for e in spells[:2])
    return f"{(fmt or 'Constructed').capitalize()} {''.join(colors) or 'C'}: {top}" if fmt else f"{''.join(colors) or 'C'}: {top}"


def save(deck, folder):
    """Writes a deck into the library under its source folder; returns its path."""
    path = os.path.join(LIBRARY, folder, deck["id"] + ".json")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    temp = path + ".tmp"
    with open(temp, "w", encoding="utf-8", newline="\n") as f:
        json.dump(deck, f, indent=1, ensure_ascii=False)
    os.replace(temp, path)
    return path


class Fetcher:
    """Polite HTTP: one request per `delay` seconds per fetcher, raw responses cached on disk so a rerun asks nothing twice."""

    def __init__(self, cache, delay=1.0, agent=USER_AGENT):
        self.cache = os.path.join(WORK, cache)
        self.agent = agent
        self.delay = delay
        self._last = 0.0
        os.makedirs(self.cache, exist_ok=True)

    def post(self, url, form, **kw):
        """A form POST (urllib-encoded), cached by the URL and the form."""
        return self.get(url, data=urllib.parse.urlencode(form).encode(), **kw)

    def get(self, url, *, binary=False, refresh=False, data=None):
        key = re.sub(r"[^A-Za-z0-9._-]+", "_", url + ("?" + data.decode() if data else ""))[-180:]
        path = os.path.join(self.cache, key)
        if os.path.exists(path) and not refresh:
            data = open(path, "rb").read()
        else:
            wait = self._last + self.delay - time.time()
            if wait > 0:
                time.sleep(wait)
            request = urllib.request.Request(url, data=data, headers={"User-Agent": self.agent})
            for attempt in range(4):
                try:
                    with urllib.request.urlopen(request, timeout=60) as r:
                        data = r.read()
                    break
                except urllib.error.HTTPError as e:
                    if e.code in (429, 500, 502, 503, 504) and attempt < 3:
                        time.sleep(10 * (attempt + 1))
                        continue
                    raise
                finally:
                    self._last = time.time()
            with open(path, "wb") as f:
                f.write(data)
        return data if binary else data.decode("utf-8", errors="replace")

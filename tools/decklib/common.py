"""Shared pieces of the deck library: where it lives, resolving card names to the pool's, writing a deck, polite fetching.

The library is the Magic database's deck tables (Deck, DeckCard, DeckTag; see Store), the card definitions' database:
decks gathered from the net (preconstructed products, tournament lists, community lists) and generated playtest decks.
An importer builds each deck in the shape of the duel's saved decks plus where it came from and its tags,

    {"id", "name", "main": [{"name", "count", "printing"}], "sideboard": [...], "notes", "format",
     "tags": [...], "source": {"site", "url", "date", "event", "placing", "product"}, "commanders": [...],
     "unknown": [names the pool doesn't have]}

and saves it under its source ("mtgtop8"), its id there kept; each entry is stored by its card's CardId (the name as
written when no card has it). Tags say what kind of deck it is, so thousands of them stay sortable: the kind (precon,
netdeck, tournament, community, playtest, custom), the construction (singleton, commander, half-deck), the format
(format:pauper), the source (source:mtgjson), the product (product:theme-deck), the era (year:1997) and the set
(set:tmp). The player names in tournament lists are not kept.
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


DB = "Driver={ODBC Driver 17 for SQL Server};Server=localhost;Database=Magic;Trusted_Connection=yes;TrustServerCertificate=yes"

SCHEMA = [
    """if object_id('Deck') is null create table Deck (
        DeckId int identity constraint PK_Deck primary key,
        Source varchar(32) not null,
        ExternalId nvarchar(200) not null,
        Name nvarchar(400) not null,
        Format nvarchar(64) null,
        Notes nvarchar(max) null,
        Site nvarchar(64) null,
        Url nvarchar(1000) null,
        SourceDate varchar(10) null,
        Event nvarchar(400) null,
        Placing nvarchar(64) null,
        Product nvarchar(200) null,
        Added datetime2(0) not null constraint DF_Deck_Added default sysutcdatetime(),
        Updated datetime2(0) not null constraint DF_Deck_Updated default sysutcdatetime(),
        constraint UX_Deck_Source unique (Source, ExternalId))""",
    """if object_id('DeckCard') is null create table DeckCard (
        DeckId int not null constraint FK_DeckCard_Deck references Deck(DeckId) on delete cascade,
        Section tinyint not null,
        Position smallint not null,
        CardId int null constraint FK_DeckCard_Card references Card(CardId),
        Name nvarchar(300) null,
        Count smallint not null,
        Printing nvarchar(40) null,
        IsCommander bit not null constraint DF_DeckCard_IsCommander default 0,
        constraint PK_DeckCard primary key (DeckId, Section, Position),
        constraint CK_DeckCard_Card check (CardId is not null or Name is not null))""",
    "if exists (select 1 from sys.columns where object_id = object_id('DeckCard') and name = 'Printing' and system_type_id = 167) "
    "alter table DeckCard alter column Printing nvarchar(40) null",
    "if not exists (select 1 from sys.indexes where name = 'IX_DeckCard_CardId') create index IX_DeckCard_CardId on DeckCard(CardId)",
    """if object_id('DeckTag') is null create table DeckTag (
        DeckId int not null constraint FK_DeckTag_Deck references Deck(DeckId) on delete cascade,
        Tag nvarchar(100) not null,
        constraint PK_DeckTag primary key (DeckId, Tag))""",
    "if not exists (select 1 from sys.indexes where name = 'IX_DeckTag_Tag') create index IX_DeckTag_Tag on DeckTag(Tag)",
]
MAIN, SIDEBOARD = 0, 1
SOURCE_FIELDS = ["site", "url", "date", "event", "placing", "product"]


def connect():
    """A connection to the Magic database, the deck tables made if they aren't there yet."""
    import pyodbc
    conn = pyodbc.connect(DB, autocommit=False)
    cur = conn.cursor()
    for statement in SCHEMA:
        cur.execute(statement)
    conn.commit()
    return conn


class Cards:
    """Every card in the database's Card table (one row per card), to key a deck's entries by CardId."""

    def __init__(self, conn):
        rows = conn.cursor().execute("select CardId, Name from Card").fetchall()
        self._exact, self._loose = {}, {}
        # A card's own name before any face of another's, as in Pool.
        for faces in (False, True):
            for card_id, name in rows:
                for k in (name.split(" // ") if faces else [name]):
                    self._exact.setdefault(k.lower(), card_id)
                    self._loose.setdefault(loose(k), card_id)

    def resolve(self, name):
        name = (name or "").strip()
        if not name:
            return None
        for candidate in (name, name.replace("/", " // ") if "//" not in name else name, name.split(" // ")[0]):
            hit = self._exact.get(re.sub(r"\s+", " ", candidate).lower())
            if hit:
                return hit
        return self._loose.get(loose(name)) or self._loose.get(loose(name.split(" // ")[0]))


class Store:
    """The deck library in the Magic database: Deck (one row a deck, keyed by its source ("mtgtop8") and id there), DeckCard
    (its entries, by CardId, or by the name the list wrote when no card has it) and DeckTag."""

    def __init__(self, conn=None):
        self.conn = conn or connect()
        self.cards = Cards(self.conn)

    def save(self, deck, folder, commit=True):
        cur = self.conn.cursor()
        source = deck.get("source") or {}
        fields = [deck["name"], deck.get("format"), deck.get("notes") or None] + [source.get(k) or None for k in SOURCE_FIELDS]
        row = cur.execute("select DeckId from Deck where Source = ? and ExternalId = ?", folder, deck["id"]).fetchone()
        if row:
            deck_id = row[0]
            cur.execute("update Deck set Name = ?, Format = ?, Notes = ?, Site = ?, Url = ?, SourceDate = ?, Event = ?, Placing = ?, Product = ?, "
                        "Updated = sysutcdatetime() where DeckId = ?", *fields, deck_id)
            cur.execute("delete DeckCard where DeckId = ?", deck_id)
            cur.execute("delete DeckTag where DeckId = ?", deck_id)
        else:
            deck_id = cur.execute("insert into Deck (Source, ExternalId, Name, Format, Notes, Site, Url, SourceDate, Event, Placing, Product) "
                                  "output inserted.DeckId values (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)", folder, deck["id"], *fields).fetchone()[0]
        commanders = set(deck.get("commanders") or [])
        entries = []
        for section, key in ((MAIN, "main"), (SIDEBOARD, "sideboard")):
            for position, e in enumerate(deck.get(key) or []):
                card_id = self.cards.resolve(e["name"])
                commander = section == MAIN and e["name"] in commanders
                commanders.discard(e["name"]) if commander else None
                entries.append((deck_id, section, position, card_id, None if card_id else e["name"], int(e["count"]), e.get("printing"), commander))
        if entries:
            cur.fast_executemany = True
            cur.executemany("insert into DeckCard (DeckId, Section, Position, CardId, Name, Count, Printing, IsCommander) values (?, ?, ?, ?, ?, ?, ?, ?)", entries)
        # (Tag is nvarchar(100): a longer one, an event name a site ran together, is cut to fit.)
        tags = sorted({t[:100].rstrip() for t in deck.get("tags") or [] if t})
        if tags:
            cur.executemany("insert into DeckTag (DeckId, Tag) values (?, ?)", [(deck_id, t) for t in tags])
        if commit:
            self.conn.commit()
        return deck_id

    def load(self, pool=None, source=None):
        """Every deck (of one source, when given) in the JSON shape the importers build, plus "library", its
        source. "unknown": the names the pool doesn't have, given a pool; else those no card has."""
        cur = self.conn.cursor()
        where, args = (" where d.Source = ?", [source]) if source else ("", [])
        decks = {}
        for r in cur.execute("select d.DeckId, d.Source, d.ExternalId, d.Name, d.Format, d.Notes, d.Site, d.Url, d.SourceDate, d.Event, d.Placing, d.Product "
                             "from Deck d" + where, *args):
            decks[r.DeckId] = {"id": r.ExternalId, "library": r.Source, "name": r.Name, "main": [], "sideboard": [], "notes": r.Notes or "",
                               "format": r.Format, "tags": [], "commanders": [], "unknown": [],
                               "source": {k: v for k, v in zip(SOURCE_FIELDS, (r.Site, r.Url, r.SourceDate, r.Event, r.Placing, r.Product)) if v}}
        for r in cur.execute("select dc.DeckId, dc.Section, coalesce(c.Name, dc.Name) Name, dc.CardId, dc.Count, dc.Printing, dc.IsCommander "
                             "from DeckCard dc join Deck d on d.DeckId = dc.DeckId left join Card c on c.CardId = dc.CardId" + where
                             + " order by dc.DeckId, dc.Section, dc.Position", *args):
            d = decks.get(r.DeckId)
            if d is None:  # saved since the decks were read
                continue
            d["main" if r.Section == MAIN else "sideboard"].append({"name": r.Name, "count": r.Count, "printing": r.Printing})
            if r.IsCommander:
                d["commanders"].append(r.Name)
            if (r.Name not in pool.cards) if pool else r.CardId is None:
                d["unknown"].append(r.Name)
        for r in cur.execute("select t.DeckId, t.Tag from DeckTag t join Deck d on d.DeckId = t.DeckId" + where + " order by t.DeckId, t.Tag", *args):
            if r.DeckId in decks:
                decks[r.DeckId]["tags"].append(r.Tag)
        for d in decks.values():
            d["unknown"] = sorted(set(d["unknown"]))
            d["tags"].sort()
        return list(decks.values())


_store = None


def store():
    global _store
    if _store is None:
        _store = Store()
    return _store


def save(deck, folder):
    """Writes a deck into the library (the Magic database), under its source ("mtgtop8"); returns its DeckId."""
    return store().save(deck, folder)


def load_decks(pool=None, source=None):
    """The library's decks, as Store.load gives them."""
    return store().load(pool, source)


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
            for attempt in range(6):
                try:
                    with urllib.request.urlopen(request, timeout=60) as r:
                        data = r.read()
                    break
                except urllib.error.HTTPError as e:
                    if e.code in (429, 500, 502, 503, 504) and attempt < 5:
                        time.sleep(10 * (attempt + 1))
                        continue
                    raise
                # A dropped or reset connection (the site closes them now and then on long crawls): wait and try again.
                except (urllib.error.URLError, ConnectionError, TimeoutError):
                    if attempt < 5:
                        time.sleep(30 * (attempt + 1))
                        continue
                    raise
                finally:
                    self._last = time.time()
            with open(path, "wb") as f:
                f.write(data)
        return data if binary else data.decode("utf-8", errors="replace")

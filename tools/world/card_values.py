"""What every card is worth in the overworld game, in its own coins: fills WorldCardValue in the Magic database.

No real prices are used. A card's strength is read from what people chose to win with: the deck library (Deck, DeckCard)
holds some 130,000 lists from 1994 on, nearly all from tournaments.

1. Played. For every format and year, the share of the decks that ran the card. The best few years count, not the average
   over all of them, so that an old card is judged by its own day. A format counts for more the stronger its cards are.
2. Judged. Most cards were never in any of those decks. A regression learns from the rest what a played card looks like
   (cost, size for its cost, what its text does, rarity, how popular it is with casual players), and says how close each
   card comes. An unplayed card always ends below what its look alone would give it: people had the chance and passed.
3. Priced. Coins follow strength, gently for the many cards nobody fights over and steeply for the few that everyone
   plays, and a rarer card of the same strength costs more. The scale: a plain common is ten coins or so.

    python -X utf8 tools/world/card_values.py            # shows what it would write
    python -X utf8 tools/world/card_values.py --write    # and writes it
"""
import argparse
import collections
import gzip
import json
import math
import os
import re
import sys

import numpy as np
import pyodbc

DB = "Driver={ODBC Driver 17 for SQL Server};Server=localhost;Database=Magic;Trusted_Connection=yes;TrustServerCertificate=yes"
BULK = os.path.expandvars(r"%LocalAppData%\MTGDuel\assets\bulk\default-cards.jsonl.gz")

# How much being played in a format says, next to one another.
FORMATS = {
    "vintage": 1.25, "legacy": 1.1, "modern": 1.0, "extended": 0.95, "premodern": 0.8, "pioneer": 0.85, "standard": 0.8, "historic": 0.75,
    "explorer": 0.75, "block": 0.45, "pauper": 0.5, "peasant": 0.5, "alchemy": 0.5, "highlander": 0.6, "canadian-highlander": 0.7,
    "cedh": 0.6, "duel-commander": 0.6, "commander": 0.3, "brawl": 0.3, "limited": 0.15, "-": 0.6,
}
BASICS = {"Plains", "Island", "Swamp", "Mountain", "Forest", "Wastes"} | {f"Snow-Covered {x}" for x in ("Plains", "Island", "Swamp", "Mountain", "Forest", "Wastes")}
RARITIES = {"common": 0, "uncommon": 1, "rare": 2, "mythic": 3, "special": 2, "bonus": 3}
# A rarer card of the same strength costs this many times as much.
SCARCITY = [1.0, 1.5, 2.5, 3.5]
# Decks a format's year needs before its shares are taken at their word.
ENOUGH = 40


def played(db):
    """name -> strength from play: the best years' shares, weighted by format."""
    decks = {(f, y): n for f, y, n in db.execute("select isnull(Format, '-'), isnull(left(SourceDate, 4), '?'), count(*) from Deck where Source <> 'playtest' group by isnull(Format, '-'), isnull(left(SourceDate, 4), '?')")}
    # A card in the sideboard alone counts for half.
    rows = db.execute("""
        select c.Name, x.f, x.y, sum(x.w) from (
            select dc.CardId, d.DeckId, isnull(d.Format, '-') f, isnull(left(d.SourceDate, 4), '?') y, max(case when dc.Section = 0 then 1.0 else 0.5 end) w
            from DeckCard dc join Deck d on d.DeckId = dc.DeckId where dc.CardId is not null and d.Source <> 'playtest'
            group by dc.CardId, d.DeckId, isnull(d.Format, '-'), isnull(left(d.SourceDate, 4), '?')) x
        join Card c on c.CardId = x.CardId group by c.Name, x.f, x.y""").fetchall()
    shares = collections.defaultdict(list)
    for name, f, y, n in rows:
        shares[name].append(FORMATS.get(f, 0.5) * float(n) / (decks[f, y] + ENOUGH))
    out = {}
    for name, s in shares.items():
        s.sort(reverse=True)
        out[name] = sum(v * w for v, w in zip(s, (0.5, 0.3, 0.2)))
    return out


def printed():
    """name -> the card as the bulk file has it, with its lowest rarity among ordinary printings and its first year."""
    cards = {}
    with gzip.open(BULK, "rt", encoding="utf-8") as f:
        for line in f:
            j = json.loads(line)
            if j.get("lang") != "en" or j["layout"] in ("token", "double_faced_token", "emblem", "art_series", "vanguard", "scheme", "planar"):
                continue
            c = cards.get(j["name"])
            r = RARITIES.get(j["rarity"], 1)
            if c is None:
                face = (j.get("card_faces") or [j])[0]
                text = "\n".join(x.get("oracle_text") or "" for x in (j.get("card_faces") or [j]))
                c = cards[j["name"]] = dict(name=j["name"], cmc=j.get("cmc") or 0, type=j.get("type_line") or "", text=text, power=face.get("power"), toughness=face.get("toughness"),
                                            loyalty=face.get("loyalty"), keywords=set(j.get("keywords") or []), colors=len(j.get("color_identity") or []),
                                            cost=face.get("mana_cost") or "", rank=j.get("edhrec_rank"), rarity=r, year=j["released_at"][:4], prints=0, joke=True)
            c["prints"] += 1
            c["year"] = min(c["year"], j["released_at"][:4])
            c["rank"] = c["rank"] or j.get("edhrec_rank")
            if j["set_type"] in ("expansion", "core", "draft_innovation"):
                c["rarity"] = min(c["rarity"], r) if c.get("ordinary") else r
                c["ordinary"] = True
            if any(v in ("legal", "restricted", "banned") for v in j["legalities"].values()):
                c["joke"] = False
    return cards


TEXTS = [
    r"destroy target", r"destroy all|all creatures get -|damage to each creature|exile all", r"exile target", r"counter target", r"draws? a card", r"draws? (two|three|four|seven|x) cards",
    r"add \{|add (one|two|three|x) mana|adds? an additional", r"search your library", r"without paying", r"extra turn", r"damage to (any target|target creature)", r"damage to target player|each opponent loses",
    r"return target .* to its owner's hand", r"return .* from your graveyard", r"discards? ", r"creates? ", r"\+1/\+1 counter", r"can't be blocked|unblockable", r"enters", r"at the beginning of your upkeep, sacrifice|cumulative upkeep",
    r"you lose|deals \d+ damage to you", r"sacrifice ", r"can't (attack|block)", r"gain control", r"costs? \{?\d?\}? ?less", r"whenever", r"\{t\}:", r"target player mills|mills", r"gain \d+ life", r"prevent", r"until end of turn", r"ante",
]
KEYWORDS = ["Flying", "Haste", "Trample", "Flash", "Hexproof", "Indestructible", "First strike", "Double strike", "Deathtouch", "Lifelink", "Vigilance", "Menace", "Reach", "Defender", "Ward", "Prowess", "Cycling", "Equip", "Enchant", "Flashback", "Kicker", "Protection", "Shroud", "Landwalk"]
TYPES = ["Creature", "Instant", "Sorcery", "Artifact", "Enchantment", "Planeswalker", "Land", "Legendary", "Battle", "Aura", "Equipment", "Wall"]


def number(x):
    try:
        return float(x)
    except (TypeError, ValueError):
        return 1.0 if x else 0.0


def features(c):
    cmc, creature, power, toughness = c["cmc"], "Creature" in c["type"], number(c["power"]), number(c["toughness"])
    text = re.sub(r"\([^)]*\)", "", c["text"]).lower()
    rank = math.log10(c["rank"] or 32000)
    size = (power + toughness) / (cmc + 1) if creature else 0
    row = [1, cmc, cmc * cmc, max(0, cmc - 4), cmc <= 1, cmc == 2, rank, rank * rank, max(0, 3.3 - rank), c["rank"] is None, c["rarity"], c["rarity"] == 3, power if creature else 0, toughness if creature else 0,
           size, size * size, creature and not text, len(text) / 200, (len(text) / 200) ** 2, c["colors"] == 0, c["colors"] == 1, c["colors"] >= 3, len(re.findall(r"\{[WUBRG]\}", c["cost"])), "{X}" in c["cost"],
           number(c["loyalty"]), math.log1p(c["prints"]), (int(c["year"]) - 1993) / 30, ((int(c["year"]) - 1993) / 30) ** 2]
    row += [t in c["type"] for t in TYPES] + [k in c["keywords"] for k in KEYWORDS]
    hits = [bool(re.search(t, text)) for t in TEXTS]
    # What a text does is worth more the less it costs.
    return row + hits + [h / (cmc + 1) for h in hits]


def judge(cards, play):
    """How strong each card looks, on the scale of log play: ridge regression, each card judged by a fit that never saw it."""
    names = list(cards)
    x = np.array([features(cards[n]) for n in names], float)
    x[:, 1:] = (x[:, 1:] - x[:, 1:].mean(0)) / (x[:, 1:].std(0) + 1e-9)
    y = np.array([math.log10(play.get(n, 0) + 1e-5) for n in names])
    fold = np.arange(len(names)) % 5
    np.random.default_rng(1).shuffle(fold)
    seen = np.empty(len(names))
    for k in range(5):
        a, b = x[fold != k], y[fold != k]
        seen[fold == k] = x[fold == k] @ np.linalg.solve(a.T @ a + 30 * np.eye(a.shape[1]), a.T @ b)
    print(f"judged against play: correlation {np.corrcoef(seen, y)[0, 1]:.2f} over {len(names):,} cards")
    return dict(zip(names, seen)), dict(zip(names, y))


def strengths(cards, play):
    """0..100: log play, with the look of the card filling in where play says little."""
    looks, plays = judge(cards, play)
    raw = {}
    for n in cards:
        share = play.get(n, 0)
        # Being in one deck of a thousand is hardly evidence; one of fifty is plenty.
        trust = share / (share + 0.004)
        raw[n] = trust * plays[n] + (1 - trust) * (0.7 * looks[n] + 0.3 * plays[n])
    low, high = np.percentile(list(raw.values()), 1), math.log10(1.1)
    return {n: float(np.clip((v - low) / (high - low), 0, 1) * 100) for n, v in raw.items()}


def price(strength, share, rarity):
    """Coins: a few for the weakest, some two thousand for the best there is."""
    v = (2 + 1.5 * (math.exp(3.9 * (strength / 100) ** 1.25) - 1) + 700 * min(1, share) ** 1.4) * SCARCITY[rarity]
    step = 1 if v < 30 else 5 if v < 200 else 10 if v < 1000 else 50
    return max(2, int(round(v / step) * step))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--write", action="store_true")
    ap.add_argument("names", nargs="*")
    a = ap.parse_args()
    db = pyodbc.connect(DB)
    corpus = [n for n, in db.execute("select Name from Card")]
    play, cards = played(db.cursor()), printed()
    # The corpus names a card of two faces by both or by the first.
    for n in list(cards):
        if " // " in n:
            cards.setdefault(n.split(" // ")[0], cards[n])
            cards.setdefault(n.replace(" // ", " / "), cards[n])
    known = {n: cards[n] for n in corpus if n in cards}
    print(f"{len(corpus):,} cards, {len(known):,} known to the bulk file, {sum(1 for n in known if n in play):,} played; unknown for instance {[n for n in corpus if n not in cards][:5]}")
    strength = strengths(known, play)
    rows = []
    for n, c in known.items():
        if n in BASICS:
            rows.append((n, 0, 0.0, 0, 0.0, c["joke"]))
        else:
            rows.append((n, c["rarity"], round(strength[n], 1), price(strength[n], play.get(n, 0), c["rarity"]), round(play.get(n, 0), 6), c["joke"]))
    show(rows, known, a.names)
    if a.write:
        write(db, rows)


def show(rows, cards, names):
    by = {r[0]: r for r in rows}
    for r in range(4):
        v = sorted(p for _, rarity, _, p, _, _ in rows if rarity == r and p)
        print(["common", "uncommon", "rare", "mythic"][r], len(v), "coins at 5/25/50/75/95/99 per cent and the most:", [v[int(len(v) * q)] for q in (0.05, 0.25, 0.5, 0.75, 0.95, 0.99)], v[-1])
    for title, some in (("most", sorted(rows, key=lambda r: -r[3])[:24]), ("least", sorted((r for r in rows if r[3]), key=lambda r: r[2])[:12]), ("asked", [by[n] for n in names if n in by])):
        print(title, "; ".join(f"{n} {s} = {p}" for n, _, s, p, _, _ in some))


def write(db, rows):
    cur = db.cursor()
    cur.fast_executemany = True
    cur.execute("""if object_id('WorldCardValue') is null create table WorldCardValue (
        Name nvarchar(256) not null constraint PK_WorldCardValue primary key, Rarity tinyint not null, Strength decimal(5,1) not null, Price int not null, Played float not null, Joke bit not null)""")
    cur.execute("delete WorldCardValue")
    cur.executemany("insert WorldCardValue (Name, Rarity, Strength, Price, Played, Joke) values (?, ?, ?, ?, ?, ?)", rows)
    db.commit()
    print(f"wrote {len(rows):,} rows to WorldCardValue")


if __name__ == "__main__":
    sys.exit(main())

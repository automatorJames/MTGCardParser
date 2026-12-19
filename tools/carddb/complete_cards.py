"""Makes the Magic database's Card table hold every card, one row per name, and links each printing in CardAll to it.

Usage:
  python -I tools/carddb/complete_cards.py [--dry-run] [--corpus]

Card began as the grammar's corpus: one row per card for the regular expansions and core sets, its front face with its
current wording. CardAll holds every printing of every card. This adds each name CardAll has and Card doesn't as a row
with InCorpus = 0, so the grammar (CardDataGetter, which reads only InCorpus = 1) sees the same cards as before, and
fills CardAll.CardId. It is idempotent: run it again after new printings are loaded into CardAll.

A new card's row is its first printing (the earliest real set by release date, as the existing rows are; promotional
and umbrella sets such as Secret Lair and The List only when there's no other), with the text of its newest printing.
Rows outside the corpus are refreshed on each run; their CardIds don't change.

--corpus then puts into the corpus (InCorpus = 1) every card outside it with a printing in a set a constructed game
plays: not only joke sets, digital-only Alchemy cards (and Arena's Jumpstart: Historic Horizons), minigame inserts,
memorabilia, tokens, Vanguard or Mystery Booster 2's playtest cards; not Alchemy's "A-" rebalances; and not the
"Name // Name" reversible printings, which are a corpus card again, nor planes, phenomena, schemes or conspiracies. The grammar and the lowering take them up on their
next run. For a two-faced card (CardAll names both faces "Front // Back" and keeps no side), the front face
is the one whose mana cost and type match Scryfall's first face in the art sync's bulk file; without a match, the face
with a mana cost, then the first.
"""
import argparse
import collections
import gzip
import json
import os
import sys

import pyodbc

CONNECTION = "Driver={ODBC Driver 17 for SQL Server};Server=localhost;Database=Magic;Trusted_Connection=yes;TrustServerCertificate=yes"
BULK = os.path.join(os.environ["LOCALAPPDATA"], "MTGDuel", "assets", "bulk", "default-cards.jsonl.gz")

SCHEMA = [
    # Card: which rows the grammar reads, and one row per name.
    "if col_length('Card', 'InCorpus') is null alter table Card add InCorpus bit not null constraint DF_Card_InCorpus default 1",
    "if not exists (select 1 from sys.indexes where name = 'UX_Card_Name') create unique index UX_Card_Name on Card(Name)",
    # CardAll: each printing's card.
    "if col_length('CardAll', 'CardId') is null alter table CardAll add CardId int null",
    "if not exists (select 1 from sys.foreign_keys where name = 'FK_CardAll_Card') "
    "alter table CardAll add constraint FK_CardAll_Card foreign key (CardId) references Card(CardId)",
    "if not exists (select 1 from sys.indexes where name = 'IX_CardAll_Name') create index IX_CardAll_Name on CardAll(Name)",
    "if not exists (select 1 from sys.indexes where name = 'IX_CardAll_CardId') create index IX_CardAll_CardId on CardAll(CardId)",
]

# Sets dated by their first release that print cards long after it, and promotional printings: never a card's first printing while it has another.
LATE_KINDS = {"promo", "box", "memorabilia", "token", "masterpiece", "vanguard", "treasure_chest"}
LATE_SETS = {"PLST"}
# Sets whose cards a constructed game doesn't play: --corpus leaves out a card printed only in these.
OUTSIDE_KINDS = {"funny", "alchemy", "minigame", "memorabilia", "token", "vanguard"}
# Sets of a kind a constructed game plays whose own cards it doesn't: Arena's Jumpstart: Historic Horizons (digital
# mechanics such as seek and intensity) and Mystery Booster 2's playtest cards. Their reprints have other printings.
OUTSIDE_SETS = ["J21", "MB2"]
# A promotional joke ("this card is banned").
OUTSIDE_NAMES = ["Gleemox"]
# Arena's Alchemy rebalances of paper cards ("A-Druid Class"), printed under the paper set's code.
REBALANCED = "A-%"
# Cards that aren't put in a deck (Planechase's planes and phenomena, Archenemy's schemes) or only matter while drafting.
OUTSIDE_TYPES = ["Plane", "Phenomenon", "Scheme", "Conspiracy"]

COLUMNS = ["Name", "Text", "ManaCost", "Types", "Supertypes", "Subtypes", "Keywords", "Power", "Toughness", "Loyalty"]


def front_faces():
    """Scryfall's first face of each multi-face card, by full name: (mana cost, type line)."""
    faces = {}
    if not os.path.exists(BULK):
        return faces
    with gzip.open(BULK, "rt", encoding="utf-8") as f:
        for line in f:
            line = line.strip().rstrip(",")
            if not line.startswith("{"):
                continue
            card = json.loads(line)
            if card.get("card_faces") and card["name"] not in faces:
                first = card["card_faces"][0]
                faces[card["name"]] = (first.get("mana_cost") or None, first.get("type_line") or "")
    return faces


def pick_front(rows, scryfall):
    if scryfall:
        cost, type_line = scryfall
        for r in rows:
            if (r.ManaCost or None) == cost and r.Types and all(t in type_line for t in r.Types.split(",")):
                return r
    return next((r for r in rows if r.ManaCost), rows[0])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--corpus", action="store_true", help="put the cards played in constructed sets into the corpus")
    args = ap.parse_args()
    conn = pyodbc.connect(CONNECTION, autocommit=False)
    cur = conn.cursor()
    for statement in SCHEMA:
        cur.execute(statement)
    conn.commit()

    sets = {code: (date, seq, kind) for code, date, seq, kind in cur.execute("select code, releaseDate, sequenceId, type from [Set]")}
    far = max(d for d, _, _ in sets.values() if d)
    # The database compares names without case ("Town-razer Tyrant" is "Town-Razer Tyrant"), so this does too. Rows
    # outside the corpus are this script's own and are brought up to date; the corpus's are left as they are.
    corpus, added = set(), {}
    for card_id, name, in_corpus in cur.execute("select CardId, Name, InCorpus from Card"):
        (corpus.add(name.lower()) if in_corpus else added.__setitem__(name.lower(), card_id))
    printings = collections.defaultdict(list)
    for r in cur.execute("select " + ", ".join(COLUMNS) + ", SetCode, MultiverseId from CardAll"):
        if r.Name.lower() not in corpus:
            printings[r.Name.lower()].append(r)
    print(f"{len(corpus):,} corpus cards in Card; {len(printings):,} other names in CardAll, {len(added):,} of them already added", flush=True)

    def dated(r):
        date, seq, _ = sets.get(r.SetCode, (None, None, None))
        return (date or far, seq or 1 << 30, r.MultiverseId or -1)

    def first(r):
        # A card's first printing is its first in a real set: umbrella sets dated by their first release (Secret Lair,
        # MTGO promos, The List) come after.
        kind = sets.get(r.SetCode, (None, None, None))[2]
        return (kind in LATE_KINDS or r.SetCode in LATE_SETS,) + dated(r)

    scryfall = front_faces() if any(" // " in n for n in printings) else {}
    inserts, updates = [], []
    for key, prints in printings.items():
        newest = max(prints, key=dated)
        name = newest.Name
        first_set = min(prints, key=first).SetCode
        # The newest printing's wording; for two faces, that printing's front face.
        in_newest = [r for r in prints if r.SetCode == newest.SetCode]
        face = pick_front(in_newest, scryfall.get(name)) if " // " in name else newest
        values = [name] + [getattr(face, c) for c in COLUMNS[1:]] + [first_set, sets.get(first_set, (None, 0, None))[1] or 0]
        (updates.append(values + [added[key]]) if key in added else inserts.append(values))

    if args.dry_run:
        for r in (inserts + updates)[:10]:
            print(r[0], r[2], r[3], r[10], r[11])
        conn.rollback()
        return
    cur.fast_executemany = True
    if inserts:
        cur.executemany("insert into Card (" + ", ".join(COLUMNS) + ", SetCode, SetSequence, InCorpus) values (" + ", ".join("?" * (len(COLUMNS) + 2)) + ", 0)", inserts)
    if updates:
        cur.executemany("update Card set " + ", ".join(c + " = ?" for c in COLUMNS + ["SetCode", "SetSequence"]) + " where CardId = ? and InCorpus = 0", updates)
    # A card's set is its volume in the grammar's corpus: a set with none yet is numbered after the last, by release date.
    cur.execute("with n as (select code, (select max(sequenceId) from [Set]) + row_number() over (order by releaseDate, code) seq from [Set] s "
                "where sequenceId is null and exists (select 1 from Card c where c.SetCode = s.code)) "
                "update s set sequenceId = n.seq from [Set] s join n on n.code = s.code")
    cur.execute("update c set SetSequence = s.sequenceId from Card c join [Set] s on s.code = c.SetCode where c.SetSequence <> s.sequenceId")
    cur.execute("update a set CardId = c.CardId from CardAll a join Card c on c.Name = a.Name where a.CardId is null or a.CardId <> c.CardId")
    linked = cur.rowcount
    conn.commit()
    if args.corpus:
        kinds = ", ".join("'" + k + "'" for k in sorted(OUTSIDE_KINDS))
        played = (f"exists (select 1 from CardAll a join [Set] s on s.code = a.SetCode where a.CardId = c.CardId and s.type not in ({kinds}) "
                  "and a.SetCode not in (" + ", ".join("'" + x + "'" for x in OUTSIDE_SETS) + "))")
        cur.execute("update c set InCorpus = 1 from Card c where InCorpus = 0 "
                    "and case when charindex(' // ', Name) = 0 then 0 "
                    "when left(Name, charindex(' // ', Name) - 1) = substring(Name, charindex(' // ', Name) + 4, 400) then 1 else 0 end = 0 "
                    "and " + played)
        print(f"{cur.rowcount:,} cards put into the corpus")
        cur.execute("update c set InCorpus = 0 from Card c where InCorpus = 1 and (not " + played + " or Name in (" + ", ".join("'" + x + "'" for x in OUTSIDE_NAMES) + f") or Name like '{REBALANCED}' or "
                    + " or ".join("',' + Types + ',' like '%," + t + ",%'" for t in OUTSIDE_TYPES) + ")")
        print(f"{cur.rowcount:,} taken out: printed only outside constructed sets, {', '.join(OUTSIDE_NAMES)}, Alchemy rebalances, or {', '.join(OUTSIDE_TYPES)} cards")
        conn.commit()
    total, corpus = cur.execute("select count(*), sum(cast(InCorpus as int)) from Card").fetchone()
    unlinked = cur.execute("select count(*) from CardAll where CardId is null").fetchone()[0]
    print(f"added {len(inserts):,}, refreshed {len(updates):,}; Card now {total:,} ({corpus:,} in the corpus); {linked:,} printings linked, {unlinked:,} unlinked")


if __name__ == "__main__":
    sys.exit(main())

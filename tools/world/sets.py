"""The thirty sets the overworld's calendar brings out, Alpha to Scourge: writes MTGWorld.Server/Calendar/sets.json.

For each set its name, date, and its cards by the rarity they had in it, from the bulk file the art sync keeps. A card
drawn several ways (Fallen Empires, Homelands, Alliances) is counted once. Alpha stands for Beta and Unlimited too. Basic
lands are left out, being free, and so are cards without a price in the game (card_values.py). Which of the rest the
engine can run changes from week to week, so the server looks at that itself as it reads the file.

    python -X utf8 tools/world/sets.py
"""
import collections
import gzip
import json
import os
import pathlib

import pyodbc

from card_values import BASICS, BULK, DB

OUT = pathlib.Path(__file__).parents[2] / "MTGWorld.Server" / "Calendar" / "sets.json"
# The set's key among the client's files, its name in the game, its code, and the sets counted with it.
SETS = [
    ("alpha", "Alpha", "lea", ("leb", "2ed")), ("arabian", "Arabian Nights", "arn", ()), ("antiquities", "Antiquities", "atq", ()), ("legends", "Legends", "leg", ()),
    ("dark", "The Dark", "drk", ()), ("fallen", "Fallen Empires", "fem", ()), ("iceage", "Ice Age", "ice", ()), ("homelands", "Homelands", "hml", ()),
    ("alliances", "Alliances", "all", ()), ("mirage", "Mirage", "mir", ()), ("visions", "Visions", "vis", ()), ("weatherlight", "Weatherlight", "wth", ()),
    ("tempest", "Tempest", "tmp", ()), ("stronghold", "Stronghold", "sth", ()), ("exodus", "Exodus", "exo", ()), ("saga", "Urza's Saga", "usg", ()),
    ("legacy", "Urza's Legacy", "ulg", ()), ("destiny", "Urza's Destiny", "uds", ()), ("masques", "Mercadian Masques", "mmq", ()), ("nemesis", "Nemesis", "nem", ()),
    ("prophecy", "Prophecy", "pcy", ()), ("invasion", "Invasion", "inv", ()), ("planeshift", "Planeshift", "pls", ()), ("apocalypse", "Apocalypse", "apc", ()),
    ("odyssey", "Odyssey", "ody", ()), ("torment", "Torment", "tor", ()), ("judgment", "Judgment", "jud", ()), ("onslaught", "Onslaught", "ons", ()),
    ("legions", "Legions", "lgn", ()), ("scourge", "Scourge", "scg", ()),
]
RARITIES = ("common", "uncommon", "rare")


def main():
    priced = {n for n, in pyodbc.connect(DB).execute("select Name from WorldCardValue where Price > 0")}
    printed = collections.defaultdict(list)
    with gzip.open(BULK, "rt", encoding="utf-8") as f:
        wanted = {c for _, _, code, more in SETS for c in (code, *more)}
        for line in f:
            j = json.loads(line)
            if j["set"] in wanted and j["lang"] == "en" and j["name"] not in BASICS:
                printed[j["set"]].append(j)
    out = []
    for key, name, code, more in SETS:
        cards, missing = {}, set()
        # One drawn several ways may have been rarer in one picture than another (Mishra's Factory): what most of them were.
        drawn = collections.defaultdict(collections.Counter)
        for j in printed[code]:
            drawn[j["name"]][j["rarity"]] += 1
        for j in (j for c in (code, *more) for j in printed[c]):
            # The corpus names a card of two faces by both or by the first.
            known = next((n for n in (j["name"], j["name"].replace(" // ", " / "), j["name"].split(" // ")[0]) if n in priced), None)
            if known is None:
                missing.add(j["name"])
            else:
                of = drawn.get(j["name"]) or {j["rarity"]: 1}
                cards.setdefault(known, max(RARITIES, key=lambda x: of.get(x, 0)))
        by = {r: sorted(n for n, x in cards.items() if x == r) for r in RARITIES}
        assert sum(map(len, by.values())) == len(cards), (code, set(cards.values()))
        out.append(dict(key=key, name=name, code=code, also=list(more), released=printed[code][0]["released_at"], **by))
        print(f"{name:18} {out[-1]['released']}  {len(by['common']):4} {len(by['uncommon']):4} {len(by['rare']):4} = {len(cards):4}", "without a price: " + ", ".join(sorted(missing)) if missing else "")
    lines = ",\n".join(json.dumps(x, ensure_ascii=False, separators=(",", ":")) for x in out)
    OUT.write_text(f"[\n{lines}\n]\n", encoding="utf-8", newline="\r\n")


if __name__ == "__main__":
    main()

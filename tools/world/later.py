"""The sets after Scourge, Mirrodin to the newest: adds them to MTGWorld.Server/Calendar/sets.json and sheets.json.

Run it after sets.py and sheets.py, which write the first thirty. Packs are taken from MTGJSON as they were put together: a pack
has one of several layouts, each so likely, and a layout says how many cards come from which sheet. That is what it takes for
double-faced cards, for bonus sheets (Time Spiral's timeshifted cards, Strixhaven's archive) and for the play boosters of 2024 and
after. Layouts with a foil in them are left out where there are others, as the game has no foils; a play booster always has one,
and there it is a card like any other. A set's cards are those its packs can hold, the bonus sheets' among them. Mythic rares count
as rares, and are as seldom as they were because their sheets say so. The Aftermath, which came in fives, is left out,
and so is Star Trek until its cards are in the game's corpus. The core sets from Magic 2010 on are
sets like the others, as they brought new cards; those before only printed old ones again.

    python -X utf8 tools/world/later.py <folder for MTGJSON's files> [--write]
"""
import collections
import concurrent.futures
import gzip
import json
import math
import pathlib
import sys
import urllib.request

import pyodbc

from card_values import BASICS, DB

HERE = pathlib.Path(__file__).parents[2] / "MTGWorld.Server" / "Calendar"
CODES = """mrd dst 5dn chk bok sok rav gpt dis csp tsp plc fut lrw mor shm eve ala con arb m10 zen wwk roe m11 som mbs nph m12 isd dka avr m13 rtr gtc dgm m14
ths bng jou m15 ktk frf dtk ori bfz ogw soi emn kld aer akh hou xln rix dom m19 grn rna war mh1 m20 eld thb iko m21 znr khm stx mh2 afr mid vow neo
snc dmu bro one mom ltr woe lci mkm otj mh3 blb dsk fdn dft tdm fin eoe spm tla ecl tmt sos msh hob fra""".split()
RARITIES = ("common", "uncommon", "rare")


def load(folder, code):
    file = folder / f"{code}.json.gz"
    if not file.exists():
        ask = urllib.request.Request(f"https://mtgjson.com/api/v5/{code.upper()}.json.gz", headers={"User-Agent": "Mozilla/5.0"})
        with urllib.request.urlopen(ask, timeout=60) as answer:
            body = answer.read()
        gzip.decompress(body)
        file.write_bytes(body)
    return json.loads(gzip.decompress(file.read_bytes()))["data"]


def booster(data):
    return next(data["booster"][k] for k in ("draft", "play") if k in data["booster"])


def main():
    folder = pathlib.Path(sys.argv[1])
    folder.mkdir(parents=True, exist_ok=True)
    with concurrent.futures.ThreadPoolExecutor(8) as pool:
        data = dict(zip(CODES, pool.map(lambda c: load(folder, c), CODES)))
        more = sorted({s.lower() for d in data.values() for s in booster(d).get("sourceSetCodes", [])} - set(data))
        data |= dict(zip(more, pool.map(lambda c: load(folder, c), more)))
    cards = {c["uuid"]: c for d in data.values() for c in d["cards"]}
    priced = {n for n, in pyodbc.connect(DB).execute("select Name from WorldCardValue where Price > 0")}

    def known(name):
        return next((n for n in (name, name.replace(" // ", " / "), name.split(" // ")[0]) if n in priced), None)

    sets, sheets = [], []
    for code in CODES:
        made = booster(data[code])
        foil = lambda layout: any(made["sheets"][s].get("foil") for s in layout["contents"])
        layouts = [x for x in made["boosters"] if not foil(x)] or made["boosters"]
        rarity, missing, ours = {}, set(), {}
        for sheet in sorted({s for x in layouts for s in x["contents"]}):
            copies = collections.Counter()
            for uuid, times in made["sheets"][sheet]["cards"].items():
                card = cards[uuid]
                name = card["name"] if card["name"] in BASICS else known(card["name"])
                if name is None:
                    missing.add(card["name"])
                    continue
                copies[name] += times
                if name not in BASICS:
                    # As rare as the set itself had it, and only failing that as the bonus sheet has it.
                    rarity.setdefault(name, []).append((card["setCode"].lower() != code, RARITIES.index(card["rarity"]) if card["rarity"] in RARITIES else 2))
            assert copies, (code, sheet)
            by = collections.defaultdict(list)
            least = math.gcd(*copies.values())
            for name, n in sorted(copies.items()):
                by[n // least].append(name)
            ours[sheet] = {str(n): by[n] for n in sorted(by, reverse=True)}
        row = {r: sorted(n for n, x in rarity.items() if min(x)[1] == i) for i, r in enumerate(RARITIES)}
        sets.append(dict(key=code, name=data[code]["name"], code=code, also=[], released=data[code]["releaseDate"], **row))
        sheets.append(dict(code=code, layouts=[dict(weight=x["weight"], slots=x["contents"]) for x in layouts], sheets=ours))
        sizes = {sum(x["contents"].values()) for x in layouts}
        assert len(sizes) == 1, (code, sizes)
        print(f"{code} {sets[-1]['name']:42} {sizes.pop()} cards, {len(layouts):3} layouts, " + " ".join(str(len(row[r])) for r in RARITIES) + (f"; not in the game, {len(missing)}: {', '.join(sorted(missing)[:4])}" if missing else ""))
    if "--write" in sys.argv:
        for file, rows in (("sets.json", sets), ("sheets.json", sheets)):
            old = [x for x in json.loads((HERE / file).read_text(encoding="utf-8")) if x["code"] not in CODES]
            lines = ",\n".join(json.dumps(x, ensure_ascii=False, separators=(",", ":")) for x in old + rows)
            (HERE / file).write_text(f"[\n{lines}\n]\n", encoding="utf-8", newline="\r\n")


if __name__ == "__main__":
    main()

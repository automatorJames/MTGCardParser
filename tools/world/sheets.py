"""What the booster packs of the overworld's thirty sets were made of: writes MTGWorld.Server/Calendar/sheets.json.

For each set how many cards of a pack came from each of its print sheets, and how often each card stood on them, by MTGJSON
(mtgjson.com, whose booster data goes back to the sheets themselves). Arabian Nights had Desert eleven times on its sheet of
commons, and most of what we call its rares twice on the other. A set whose sheets hold every card of a rarity once is written
down without them. Alpha's are Beta's, which has the two cards that Alpha forgot. Basic lands are on the sheets where they
were. Needs the internet; the files it reads are kept in a folder of their own, so that it asks for each only once.

    python -X utf8 tools/world/sheets.py [folder]
"""
import collections
import json
import pathlib
import sys
import tempfile
import urllib.request

from card_values import BASICS

HERE = pathlib.Path(__file__).parents[2] / "MTGWorld.Server" / "Calendar"
SHEETS = ("common", "uncommon", "rare")


def booster(code, folder):
    file = folder / f"{code}.json"
    if not file.exists():
        with urllib.request.urlopen(urllib.request.Request(f"https://mtgjson.com/api/v5/{code}.json", headers={"User-Agent": "Mozilla/5.0"}), timeout=60) as answer:
            file.write_bytes(answer.read())
    data = json.loads(file.read_text(encoding="utf-8"))["data"]
    return {c["uuid"]: c["name"] for c in data["cards"]}, data["booster"].get("draft") or data["booster"]["default"]


def main():
    folder = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else pathlib.Path(tempfile.gettempdir()) / "mtgjson")
    folder.mkdir(parents=True, exist_ok=True)
    out = []
    for row in json.loads((HERE / "sets.json").read_text(encoding="utf-8")):
        code = row["code"]
        names, made = booster("LEB" if code == "lea" else code.upper(), folder)
        # The usual pack: one with a foil in it, which came with Urza's Legacy, has it in the place of another card.
        pack = max(made["boosters"], key=lambda x: x["weight"])["contents"]
        assert set(pack) <= set(SHEETS), (code, pack)
        ours = {n.split(" // ")[0].split(" / ")[0]: n for r in SHEETS for n in row[r]}
        sheets, plain = {}, True
        for sheet in pack:
            copies = collections.Counter()
            for uuid, times in made["sheets"][sheet]["cards"].items():
                # One drawn several ways is one card.
                copies[names[uuid].split(" // ")[0]] += times
            assert sum(copies.values()) == made["sheets"][sheet]["totalWeight"], (code, sheet)
            left = sorted(n for n in copies if n not in ours and n not in BASICS)
            if left:
                print(f"  {code} {sheet}: not in the game: {', '.join(left)}")
            known = {ours.get(n, n): c for n, c in copies.items() if n not in left}
            plain &= set(known.values()) == {1} and set(known) == set(row[sheet])
            by = collections.defaultdict(list)
            for n, c in sorted(known.items()):
                by[c].append(n)
            sheets[sheet] = {str(c): by[c] for c in sorted(by, reverse=True)}
        missing = sorted(set(ours.values()) - {n for s in sheets.values() for c in s.values() for n in c})
        assert not missing, (code, missing)
        out.append(dict(code=code, pack=[pack.get(s, 0) for s in SHEETS], balanced=bool(made["sheets"]["common"].get("balanceColors")), **({} if plain else dict(sheets=sheets))))
        print(f"{row['name']:18} {out[-1]['pack']} {'every card once' if plain else 'sheets of ' + ', '.join(str(sum(int(c) * len(n) for c, n in s.items())) for s in sheets.values())}{', colors balanced' if out[-1]['balanced'] else ''}")
    lines = ",\n".join(json.dumps(x, ensure_ascii=False, separators=(",", ":")) for x in out)
    (HERE / "sheets.json").write_text(f"[\n{lines}\n]\n", encoding="utf-8", newline="\r\n")


if __name__ == "__main__":
    main()

"""Writes the card records the plays in MTGEngine.CardTests use: fixture.py <rules.jsonl> [<file of names> ...]

The names already in MTGEngine.CardTests/Cards/cards.jsonl are kept and every record is taken anew from the corpus, so after a change to the
grammar or the lowering it's enough to run it without names. A run of the tests with CARD_CORPUS (the corpus) and CARD_NAMES (a
file) set writes the names they ask for. Vanilla cards come from decks/vanilla.jsonl.
"""
import re, sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
fixture = root / "MTGEngine.CardTests" / "Cards" / "cards.jsonl"
NAME = re.compile(r'\{"Name":"((?:[^"\\]|\\.)*)"')


def name_in(line):
    return re.sub(r"\\u([0-9a-fA-F]{4})", lambda m: chr(int(m[1], 16)), NAME.match(line)[1]).replace('\\"', '"')


def main(rules, *lists):
    wanted = {name_in(x).lower() for x in fixture.open(encoding="utf-8")} if fixture.exists() else set()
    for path in lists:
        wanted |= {x.strip().lower() for x in open(path, encoding="utf-8-sig") if x.strip()}
    found = {}
    for source in (root / "decks" / "vanilla.jsonl", Path(rules)):
        for line in source.open(encoding="utf-8"):
            name = name_in(line)
            if name.lower() in wanted:
                found[name.lower()] = (name, line)
    with fixture.open("w", encoding="utf-8", newline="\n") as out:
        out.writelines(line if line.endswith("\n") else line + "\n" for _, line in sorted(found.values()))
    missing = sorted(wanted - set(found))
    print(len(found), "cards written;", len(missing), "not in the corpus:", missing[:10])


main(*sys.argv[1:])

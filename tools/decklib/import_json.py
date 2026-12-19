"""Moves a deck library kept as JSON files (FOLDER/<source>/<id>.json, as tools/decklib wrote it before the library moved
into the Magic database) into the database, then checks that every deck reads back the same.

Usage:
  python -I tools/decklib/import_json.py FOLDER

Rerunnable: a deck already there (by source and id) is replaced. A name that no card in the Card table had by exact
name, but one has by a face or a looser spelling ("Lorien Revealed"), reads back as that card's name; the check lists
how many did.
"""
import collections
import glob
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import Store  # noqa: E402


def main():
    folder = sys.argv[1]
    store = Store()
    paths = sorted(glob.glob(os.path.join(folder, "*", "*.json")))
    originals = {}
    for n, path in enumerate(paths, 1):
        try:
            deck = json.load(open(path, encoding="utf-8"))
        except (json.JSONDecodeError, UnicodeDecodeError) as e:
            print(f"skipped {path}: {e}")
            continue
        source = os.path.basename(os.path.dirname(path))
        deck["id"] = os.path.splitext(os.path.basename(path))[0]
        store.save(deck, source, commit=False)
        originals[(source, deck["id"])] = deck
        if n % 1000 == 0:
            store.conn.commit()
            print(f"  {n:,}/{len(paths):,}", flush=True)
    store.conn.commit()

    renamed, different = collections.Counter(), []
    for d in store.load():
        o = originals.get((d["library"], d["id"]))
        if o is None:
            continue
        for key in ("name", "format", "tags"):
            if (o.get(key) or None) != (d.get(key) or None) and not (key == "tags" and sorted(set(o[key])) == d[key]):
                different.append((d["library"], d["id"], key))
        for key in ("main", "sideboard"):
            a, b = o.get(key) or [], d[key]
            if [(e["count"], e.get("printing")) for e in a] != [(e["count"], e["printing"]) for e in b]:
                different.append((d["library"], d["id"], key))
                continue
            renamed.update((x["name"], y["name"]) for x, y in zip(a, b) if x["name"] != y["name"])
        if {k: v for k, v in (o.get("source") or {}).items() if v} != d["source"]:
            different.append((d["library"], d["id"], "source"))
    print(f"{len(originals):,} decks imported; {len(different)} differ on reading back: {different[:10]}")
    print(f"{sum(renamed.values()):,} entries ({len(renamed):,} names) read back under a card's name, e.g. {renamed.most_common(12)}")


if __name__ == "__main__":
    main()

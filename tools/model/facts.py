"""facts.py OUT.json RULES.jsonl RECORDED_FOLDER [least=3]: what the cards of a recording (a folder of decisions.py) are and do, as numbers, for policy.py facts=:
mana value, colours, types, power, toughness, and whatever the lowered rules name (keywords, effects, triggers, conditions, …) on at least that many of them.
A vector a card learns from its own games only; these it shares with every card alike. (The engine never reads this: the export adds the two up.)"""
import collections
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decisions


def told(x, kinds):
    """Every name of a thing in the rules, however deep."""
    if isinstance(x, dict):
        for k, v in x.items():
            if k in ("$kind", "Keyword", "Quantifier") and isinstance(v, str):
                kinds[v] += 1
            elif k in ("Events", "Keywords") and isinstance(v, list) and v and isinstance(v[0], str):
                kinds.update(v)
            elif k == "Kind" and isinstance(v, str):
                kinds["is " + v] += 1
            elif k != "Text":
                told(v, kinds)
    elif isinstance(x, list):
        for v in x:
            told(v, kinds)


def main():
    out, rules, folder = sys.argv[1:4]
    least = next((int(a.split("=")[1]) for a in sys.argv[4:] if a.startswith("least=")), 3)
    names = [n for n in decisions.load(folder)[1] if n]
    wanted = set(names) | {f for n in names for f in n.split(" // ")}
    rows = {}
    with open(rules, encoding="utf-8") as f:
        for line in f:
            name = json.loads(re.match(r'\{"Name":("(?:[^"\\]|\\.)*")', line)[1])
            if name in wanted:
                rows[name] = json.loads(line)
    number = lambda v: int(v) if str(v).lstrip("-").isdigit() else 0
    cards, common = {}, collections.Counter()
    for n in names:
        sides = [rows[f] for f in ([n] if n in rows else n.split(" // ")) if f in rows]
        if not sides:
            continue
        v = collections.Counter()
        for s in sides:
            info = s.get("Info") or {}
            symbols = re.findall(r"\{([^}]+)\}", info.get("ManaCost") or "")
            v["mana value"] += sum(number(q) if q.isdigit() else q != "X" for q in symbols)
            v.update(f"colour {c}" for c in "WUBRG" if any(c in q for q in symbols))
            v["power"], v["toughness"] = v["power"] + number(info.get("Power")), v["toughness"] + number(info.get("Toughness"))
            v.update("type " + t for t in re.split(r"[ —-]+", s.get("Types") or "") if t)
            told(s["Lines"], v), told(info, v)
        cards[n] = v
        common.update(k for k in v if v[k])
    dims = sorted(k for k, c in common.items() if c >= least and c < len(cards))
    # (A big number says no more than a few: scaled to about one.)
    json.dump({"facts": dims, "cards": {n: [round(min(3.0, v[k] / (3 if k in ("mana value", "power", "toughness") else 1)), 3) for k in dims] for n, v in cards.items()}}, open(out, "w", encoding="utf-8"), ensure_ascii=False)
    print(f"{len(cards)} of {len(names)} cards, {len(dims)} facts; none of: {', '.join(n for n in names if n not in cards)}")
    print(", ".join(dims))


if __name__ == "__main__":
    main()

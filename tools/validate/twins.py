"""Lines with the same wording whose records differ in shape: numbers, colors, creature types and keywords are blanked in both, and
notation that means nothing (binding names, "its" for "it", a condition written twice, defaults) is ignored.

    python -I -X utf8 tools/validate/twins.py <rules.jsonl> <out.txt>

Each group is a wording; its records are listed most common first, with example cards. The rarer ones are leads.
"""
import collections
import json
import re
import sys

COLORS = "white|blue|black|red|green"
NUMBERS = "two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fifteen|twenty"
KEYWORDS = ("flying|first strike|double strike|deathtouch|haste|hexproof|indestructible|lifelink|menace|reach|trample|vigilance|defender|fear|"
            "intimidate|shadow|horsemanship|skulk|wither|infect|flash|prowess|shroud")


def loose(n):
    if isinstance(n, list):
        return [loose(v) for v in n]
    if not isinstance(n, dict):
        return n
    n = {k: v for k, v in n.items() if v not in (None, False, {}, []) and k not in ("Antecedent", "Vocabulary")}
    k = n.get("$kind")
    if k == "TriggeredAbility" and n.get("If") and isinstance(n.get("Effect"), dict) and n["Effect"].get("$kind") == "Conditional" \
            and json.dumps(n["Effect"].get("If"), sort_keys=True) == json.dumps(n["If"], sort_keys=True):
        n["Effect"] = n["Effect"]["Then"]
    if k == "Reference":
        # Which thing a bound "it" means is what matters; an unbound one keeps its word.
        n = {"$kind": k, **({"Binding": n["Binding"]} if n.get("Binding") else {"Text": {"its": "it", "itself": "it", "it's": "it"}.get(n.get("Text"), n.get("Text"))})}
    if k == "PayCost" and (n.get("Player") or {}).get("Kind") == "You":
        n.pop("Player")
    if k == "Sequence" and len(n.get("Steps", [])) == 1:
        return loose(n["Steps"][0])
    return {a: loose(v) for a, v in n.items()}


def shape(abilities, types):
    n = loose(abilities)
    used = set(re.findall(r'"\$kind": "Reference", "Binding": "([^"]+)"', json.dumps(n)))
    names = {}

    def walk(x, key=None):
        if isinstance(x, dict):
            return {k: (names.setdefault(v, len(names)) if k == "Binding" else walk(v, k)) for k, v in sorted(x.items()) if not (k == "Binding" and v not in used)}
        if isinstance(x, list):
            out = [walk(v, key) for v in x]
            # However many mana symbols, keywords or colors, they are what's blanked in the wording.
            return [v for i, v in enumerate(out) if not (i and v == out[i - 1] and (v in ("M", "C") or key == "Keywords"))]
        if isinstance(x, bool):
            return x
        if isinstance(x, int):
            return "N"
        if isinstance(x, str):
            low = x.lower()
            if re.fullmatch(r"([+-]\d+/[+-]\d+|-0)", x):
                return x if x in ("+1/+1", "-1/-1") else "N"
            if re.fullmatch(COLORS, low):
                return "C"
            if low in types:
                return "T"
            if re.fullmatch(KEYWORDS, re.sub(r"(?<!^)(?=[A-Z])", " ", x).lower()):
                return "K"
            if re.fullmatch(r"\{[^}]+\}", x):
                return "M"
        return x
    return json.dumps(walk(n), sort_keys=True)


def wording(text, types):
    t = text
    t = re.sub(r"(\{[^}]+\})+", "M", t)
    t = re.sub(r"\b(" + COLORS + r")\b", "C", t)
    t = re.sub(r"\b(" + KEYWORDS + r")\b", "K", t)
    t = re.sub(r"\bK(, K)*,? and K\b", "K", t)
    t = re.sub(r"\bC and C\b", "C", t)
    t = re.sub(r"\b(\d+|" + NUMBERS + r")\b", "N", t)
    t = re.sub(r"\b[a-z-]+\b", lambda m: "T" if m[0] in types or m[0].rstrip("s") in types else m[0], t)
    t = re.sub(r"\ban? (?=[CT]\b)", "a ", t)
    return re.sub(r"\s+", " ", t).strip()


def creature_types(cards):
    out = set()
    for c in cards:
        if "Creature" in (c.get("Types") or []):
            out |= {s.lower() for s in c.get("Subtypes") or []}

    def walk(x):
        if isinstance(x, dict):
            if x.get("Vocabulary") in ("CreatureType", "Subtype", "CreatureSubtype"):
                out.add(str(x.get("Value") or x.get("Quality") or "").lower())
            for v in x.values():
                walk(v)
        elif isinstance(x, list):
            for v in x:
                walk(v)
    for c in cards:
        walk(c.get("Lines"))
    return out - {"", "sliver?", "token", "card", "creature", "spell", "land"}


def main():
    cards = [json.loads(x) for x in open(sys.argv[1], encoding="utf-8")]
    types = creature_types(cards)
    groups = collections.defaultdict(lambda: collections.defaultdict(list))
    for c in cards:
        for face in (c, c.get("Back") or {}):
            for line in face.get("Lines") or []:
                if line.get("EngineClosed") and line["Abilities"]:
                    groups[wording(line["Text"], types)][shape(line["Abilities"], types)].append((c["Name"], line["Text"], line["Abilities"]))
    shared = {k: v for k, v in groups.items() if sum(map(len, v.values())) > 1}
    split = {k: v for k, v in shared.items() if len(v) > 1}
    print(f"{len(groups)} wordings, {len(shared)} on more than one line, {len(split)} of those with records of different shape ({sum(sum(sorted(map(len, v.values()))[:-1]) for v in split.values())} odd lines)")
    with open(sys.argv[2], "w", encoding="utf-8", newline="\n") as out:
        for k, v in sorted(split.items(), key=lambda kv: -sum(map(len, kv[1].values()))):
            out.write(json.dumps({"Wording": k, "Records": [{"Count": len(x), "Cards": sorted({n for n, _, _ in x})[:6], "Text": x[0][1], "Abilities": x[0][2]}
                                                              for x in sorted(v.values(), key=len, reverse=True)]}, ensure_ascii=False) + "\n")


if __name__ == "__main__":
    main()

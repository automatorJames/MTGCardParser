"""The coverage to-do list: every line that still blocks a card in a rules.jsonl, minus the excluded ones.

Usage: todo.py <rules.jsonl> <out-prefix>
Writes <out-prefix>-A.tsv (timing: "when", "at the beginning", "as ... enters", activated and loyalty abilities),
<out-prefix>-B.tsv ("whenever" triggers) and <out-prefix>-C.tsv (statics, spells, everything else), each row
"card<TAB>blocked line", and prints the counts. A card is left off when every blocked line it has is excluded:
Commander or more-than-two-player rules (the game is always two-player), Planechase, draft-matters. The 17 pinned
exception cards (ante, dexterity, subgame, contraptions, data gaps; HANDOFF.md "Intentional exceptions") are
matched by the same pattern or listed in PINNED.
"""
import collections, json, re, sys

SKIP = re.compile(r"commander|command zone|lieutenant|other than (you|defending player)|join forces|will of the|council's dilemma|"
                  r"tempting offer|player to your (right|left)|\bplaneswalk\b|planar|chaos ensues|\bdraft|assist \(|each other player|"
                  r"attacks? a player other|player of your choice other|each opponent attacking|attacking that player|friend or foe|"
                  r"\bfriends?\b|\bfoes?\b|undercover|\bante\b", re.I)
PINNED = {"Chaos Orb", "Falling Star", "Shahrazad", "Steamflogger Boss", "Apocalypse Chime", "City in a Bottle",
          "Golgothian Sylex", "Mysterious Tome"}


def theme(text):
    s = text.lower().lstrip("• ")
    if s.startswith("whenever") or re.match(r"^[a-z ,'-]+ — whenever", s):
        return "B"
    if re.match(r"^(when|at the beginning|as |at end|at the end)", s) or re.match(r"^[a-z ,'-]+ — (when|at)", s):
        return "A"
    if s.startswith("[") or re.match(r"^(\{[^}]*\}[, ]*)+.*?:", s) or re.match(r'^[^"]{0,80}?(sacrifice|discard|exile|tap|pay)[^"]{0,60}?: ', s):
        return "A"
    return "C"


def main(rules, prefix):
    out = collections.defaultdict(list)
    excluded = 0
    for raw in open(rules, encoding="utf-8"):
        card = json.loads(raw)
        if card.get("EngineClosed"):
            continue
        if card["Name"] in PINNED:
            excluded += 1
            continue
        faces = [card["Lines"]] + ([card["Back"]["Lines"]] if card.get("Back") else [])
        blocked = [line["Text"] for lines in faces for line in lines if not line.get("EngineClosed")]
        todo = [t for t in blocked if not SKIP.search(t)]
        if not todo:
            excluded += 1
            continue
        for text in todo:
            out[theme(text)].append(f"{card['Name']}\t{text}")
    for key, rows in sorted(out.items()):
        with open(f"{prefix}-{key}.tsv", "w", encoding="utf-8") as f:
            f.write("\n".join(rows) + "\n")
        print(f"{key}: {len(rows)} lines on {len({r.split(chr(9))[0] for r in rows})} cards")
    print(f"{excluded} blocked cards left off as excluded (Commander/multiplayer/pinned)")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])

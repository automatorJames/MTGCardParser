"""The coverage to-do list: every line that still blocks a card in a rules.jsonl, minus the excluded ones.

Usage: todo.py <rules.jsonl> <out-prefix>
Writes <out-prefix>-A.tsv (timing: "when", "at the beginning", "as ... enters", activated and loyalty abilities),
<out-prefix>-B.tsv ("whenever" triggers) and <out-prefix>-C.tsv (statics, spells, everything else), each row
"card<TAB>blocked line", and prints the counts. A card is left off when every blocked line it has is excluded:
Commander or more-than-two-player rules (the game is always two-player), Planechase, draft-matters. The 17 pinned
exception cards (ante, dexterity, subgame, contraptions, data gaps; HANDOFF.md "Intentional exceptions") are
listed in PINNED, cards legal in no format in NOT_LEGAL, and Alchemy cards in ARENA_ONLY. Run interpret after lower to include closed lines the interpreter rejects.
"""
import collections, json, re, sys
from pathlib import Path

SKIP = re.compile(r"commander|command zone|lieutenant|other than (you|defending player)|join forces|will of the|council's dilemma|"
                  r"tempting offer|player to your (right|left)|\bplaneswalk\b|planar|chaos ensues|\bdraft|assist \(|each other player|"
                  r"attacks? a player other|player of your choice other|each opponent attacking|attacking that player|friend or foe|"
                  r"\bfriends?\b|\bfoes?\b|undercover|\bante\b", re.I)
PINNED = {"Amulet of Quoz", "Bronze Tablet", "Contract from Below", "Darkpact", "Demonic Attorney", "Jeweled Bird",
          "Rebirth", "Tempest Efreet", "Timmerian Fiends", "Chaos Orb", "Falling Star", "Shahrazad", "Steamflogger Boss",
          "Apocalypse Chime", "City in a Bottle", "Golgothian Sylex", "Mysterious Tome"}

# Legal in no format, by Scryfall's legalities: un-cards, playtest cards, holiday and Astral cards. The user doesn't want these
# worked (2026-12-22). A joke card that is legal somewhere stays on the list; one of these already playable stays playable.
NOT_LEGAL = {"All-You-Can-Eat Buffet", "Applejack", "Ashnod's Coupon", "Ass Whuppin'", "Auspicious Aquarium", "Bicycle Elemental",
             "Blacker Lotus", "Booster Tutor", "Circle of Protection: Art", "Convention Maro", "Discord, Lord of Disharmony",
             "Faerie Dragon", "Fluttershy", "Goblin Mime", "Granny's Payback", "In Residence", "Pandora's Box", "Pinkie Pie",
             "Rainbow Dash", "Richard Garfield, Ph.D.", "Rules Lawyer", "Whimsy"}
# Alchemy cards, legal only in Arena's own formats (conjure, perpetually).
ARENA_ONLY = {"Case of the Lost Witness", "Emerald Collector", "Euru, Acorn Scrounger", "Jet Collector", "Oracle of the Alpha",
              "Overcooked", "Pearl Collector", "Perforator Crocodile", "Ruby Collector", "Sapphire Collector"}


def included(text):
    # Myriad is supported. Its reminder names other opponents, even in otherwise two-player text.
    return not SKIP.search(text.partition(" (whenever it attacks, for each opponent other than defending player,")[0])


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
    extra = collections.defaultdict(list)
    report = Path(rules).with_name("closed-blockers.tsv")
    if report.exists() and report.stat().st_mtime_ns >= Path(rules).stat().st_mtime_ns:
        for row in report.read_text(encoding="utf-8-sig").splitlines():
            name, text = row.split("\t", 1)
            extra[name].append(text)
    else:
        print("Run interpret to refresh closed-blockers.tsv. Listing lowering blockers only.", file=sys.stderr)
    for raw in open(rules, encoding="utf-8"):
        card = json.loads(raw)
        if card.get("EngineClosed") and card["Name"] not in extra:
            continue
        if card["Name"].split(" // ", 1)[0] in PINNED | NOT_LEGAL | ARENA_ONLY:
            excluded += 1
            continue
        faces = [card["Lines"]] + ([card["Back"]["Lines"]] if card.get("Back") else [])
        blocked = [line["Text"] for lines in faces for line in lines if not line.get("EngineClosed")]
        todo = [t for t in blocked if included(t)]
        # An unsupported "partner" does not put a Commander-only card back on the list.
        if todo or not blocked:
            todo.extend(t for t in extra.get(card["Name"], []) if included(t))
        if not todo:
            excluded += 1
            continue
        for text in todo:
            out[theme(text)].append(f"{card['Name']}\t{text}")
    for key, rows in sorted(out.items()):
        with open(f"{prefix}-{key}.tsv", "w", encoding="utf-8") as f:
            f.write("\n".join(rows) + "\n")
        print(f"{key}: {len(rows)} lines on {len({r.split(chr(9))[0] for r in rows})} cards")
    print(f"{excluded} blocked cards left off as excluded (Commander/multiplayer/pinned/not tournament-legal)")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])

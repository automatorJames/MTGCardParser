"""Writes decks/gear.jsonl: what the overworld's equipment does in a duel for whoever wears it, as rules the engine runs.

What there is, and what each thing does, is in MTGWorld.Server/Gear/gear.json. Of that, a ward, a charm and a rule are said
here in the form of a card's lowered rules (MTGRulesIR), under the name of the thing. They aren't cards: the deck catalog
keeps them apart (DeckCatalog.Worn), and a test sees to it that every one of them runs.

    python tools/world/gear_rules.py
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
YOU = {"$kind": "PlayerSelector", "Kind": "You"}
COLORS = ("White", "Blue", "Black", "Red", "Green")
ONE = {"$kind": "Fixed", "Value": 1}


def number(n):
    return {"$kind": "Fixed", "Value": n}


def objects(quantifier, kind, vocabulary, **more):
    return {"$kind": "ObjectSelector", "Quantifier": quantifier, "Filter": {"Kinds": [{"Value": kind, "Vocabulary": vocabulary}], **more}, "UpTo": False, "Other": False}


def ward(of, by):
    """A source of that sort deals so much less damage to the wearer."""
    more, word = {}, f"a{'n' if of[0] in 'AEIOU' else ''} {of.lower() if of in COLORS or of == 'Artifact' else of} source"
    if of == "Any":
        word = "a source"
    elif of == "Flying":
        more, word = {"With": [{"$kind": "HasKeywords", "Keywords": ["Flying"], "Negated": False}]}, "a source with flying"
    else:
        more = {"Qualifiers": [{"Quality": of, "Negated": False, "Vocabulary": "ManaColor" if of in COLORS else "CardType" if of == "Artifact" else "CreatureType"}]}
    source = objects("Any", "Source", "SourceNoun", **more)
    return f"if {word} would deal damage to you, prevent {by} of that damage.", {"$kind": "ReplacementAbility", "Effect": {"$kind": "Replacement", "Would": {"$kind": "WouldHappen", "Subject": source, "What": {"$kind": "DealDamage", "Source": source, "Portions": [{"To": YOU}]}},
        "Instead": {"$kind": "PreventDamage", "Amount": number(by), "ToAndBy": False, "Divided": False}, "NextTime": False}}


def charm(color):
    spell = objects("Any", "Spell", "ObjectKind", Qualifiers=[{"Quality": color, "Negated": False, "Vocabulary": "ManaColor"}])
    return f"whenever you cast a {color.lower()} spell, you gain 1 life.", {"$kind": "TriggeredAbility", "Trigger": {"$kind": "SpellCastEvent", "Caster": YOU, "Spell": spell, "OrCopy": False, "NextThisTurn": False}, "Effect": {"$kind": "GainLife", "Player": YOU, "Amount": ONE}}


def pump(more, **what):
    yours = objects("All", "Creature", "CardType", **more, Controller={"Player": YOU, "Relation": "Control", "Negated": False})
    return {"$kind": "StaticAbility", "Effect": {"$kind": "Pump", "Objects": {**yours, "Binding": "#1"}, **what, "Remove": False}}


UPKEEP = {"$kind": "PhaseEvent", "At": {"Phase": "Upkeep", "Part": "Beginning", "Whose": YOU, "Next": False}}
HAND = objects("All", "Card", "ObjectKind", Zone={"Zone": "Hand", "Owner": YOU})
RULES = {
    "tower": ("at the beginning of your upkeep, you gain x life, where x is the number of cards in your hand minus 4.", {"$kind": "TriggeredAbility", "Trigger": UPKEEP, "Effect": {"$kind": "LetVariable",
        "Effect": {"$kind": "GainLife", "Player": YOU, "Amount": {"$kind": "Variable", "Name": "X"}}, "Name": "X", "Definition": {"$kind": "Arithmetic", "Left": {"$kind": "CountOf", "Of": HAND}, "Operator": "Minus", "Right": number(4)}}}),
    "scry": ("at the beginning of your upkeep, scry 1.", {"$kind": "TriggeredAbility", "Trigger": UPKEEP, "Effect": {"$kind": "KeywordAction", "Actions": [{"Keyword": "Scry", "Amount": ONE}]}}),
    "haste": ("creatures you control have haste.", pump({}, Keywords=[{"Keyword": "Haste"}])),
    "tough": ("creatures you control get +0/+1.", pump({}, Power=number(0), Toughness=ONE)),
    "attack": ("attacking creatures you control get +1/+0.", pump({"Qualifiers": [{"Quality": "Attacking", "Negated": False, "Vocabulary": "CombatState"}]}, Power=ONE, Toughness=number(0))),
}


def lines(does):
    if "ward" in does:
        yield from (ward(x, does["ward"]["by"]) for x in does["ward"]["from"])
    if "charm" in does:
        yield charm(does["charm"])
    if "rule" in does:
        yield RULES[does["rule"]]


def main():
    out = []
    for item in json.loads((ROOT / "MTGWorld.Server/Gear/gear.json").read_text(encoding="utf8")):
        said = [{"Line": i, "Text": text, "Abilities": [ability], "Opaque": [], "Open": [], "FullyLowered": True, "EngineClosed": True} for i, (text, ability) in enumerate(lines(item["does"]))]
        if said:
            out.append(json.dumps({"Name": item["name"], "Types": "Enchantment", "Lines": said, "Info": {}, "FullyLowered": True, "EngineClosed": True}, separators=(",", ":")))
    (ROOT / "decks/gear.jsonl").write_text("\n".join(out) + "\n", encoding="utf8", newline="\n")
    print(len(out), "things with rules of their own")


if __name__ == "__main__":
    main()

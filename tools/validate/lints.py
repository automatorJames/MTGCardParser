"""Machine checks of a line's record (IR) against its text: what the text says and the record doesn't, or the reverse.

    python -I -X utf8 tools/validate/lints.py <rules.jsonl> <out.tsv>
    python -I -X utf8 tools/validate/lints.py --pairs <pairs.jsonl>     (wrong/corrected records: catches and false alarms)

Each check is a function (text, record) -> what's wrong, or None. A finding is a lead, not a verdict.
"""
import collections
import json
import re
import sys

WORDS = {w: i for i, w in enumerate("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty".split())}
WORDS.update(twice=2)


def nodes(x):
    if isinstance(x, dict):
        yield x
        for v in x.values():
            yield from nodes(v)
    elif isinstance(x, list):
        for v in x:
            yield from nodes(v)


class Record:
    def __init__(self, abilities, name=""):
        self.name = re.split(r"[ ,]", name.lower())[0]
        self.abilities = abilities
        self.nodes = list(nodes(abilities))
        self.json = json.dumps(abilities)
        self.kinds = collections.Counter(n.get("$kind") for n in self.nodes)
        self.bound = {n["Binding"]: n for n in self.nodes if n.get("Binding") and n.get("$kind") != "Reference"}

    def of(self, kind):
        return [n for n in self.nodes if n.get("$kind") == kind]


def plain(text):
    """The text without reminder text, quoted abilities' marks and flavor names."""
    return re.sub(r"\([^()]*\)", "", text)


CHECKS = {}


def check(f):
    CHECKS[f.__name__] = f
    return f


@check
def undefined_binding(text, r):
    lost = {n["Binding"] for n in r.of("Reference") if n.get("Binding") and n["Binding"].startswith("#") and n["Binding"][1:].isdigit()} - set(r.bound)
    return f"nothing is bound as {', '.join(sorted(lost))}" if lost else None


@check
def card_test_on_permanent(text, r):
    """ "If it's a goblin creature card" asked of this permanent, or of the creature the trigger is about."""
    if not re.search(r"if (it|that card|the card)('s| is)n?('t)? an? [^.,]*\bcard\b", text):
        return None
    for n in r.nodes:
        if n.get("$kind") in ("IsKind", "ObjectIs", "HasCharacteristic") and isinstance(n.get("Object"), dict) and n.get("Tense") != "Was":
            o = n["Object"]
            if o.get("$kind") == "Self":
                return f"{n['$kind']} asks it of this object"
            target = r.bound.get(o.get("Binding"))
            if o.get("$kind") == "Reference" and target and target.get("$kind") == "ObjectSelector":
                f = target.get("Filter") or {}
                if not f.get("Zone") and not any(k.get("Value") == "Card" for k in f.get("Kinds") or []):
                    return f"{n['$kind']} asks it of {o['Binding']}, which isn't a card"
    return None


@check
def token_followup(text, r):
    """
    "Create a token that's a copy of target creature. If it's a saga, put a counter on it": the token, not the creature copied. (The engine
    takes "it gains haste" and "sacrifice it" as the token's by itself; played out on Cogwork Assembler, Orthion and Molten Duplication.)
    """
    if not re.search(r"\btokens?\b[^.]*\. (it|they|that token|those tokens|the token)\b", text):
        return None
    copied = {n["Of"].get("Binding") for n in r.of("TokenCopy") if isinstance(n.get("Of"), dict)} - {None}
    for n in r.nodes:
        if n.get("$kind") in ("IsKind", "ObjectIs", "BecomesAspect", "PutCounters", "Attach", "Tap", "Untap"):
            what = n.get("Objects") or n.get("Object") or n.get("Attachment") or n.get("To")
            if isinstance(what, dict) and what.get("$kind") == "Reference" and what.get("Binding") in copied:
                return f"{n['$kind']} is of what was copied"
    return None


@check
def self_for_pronoun(text, r):
    """A record that acts on this object where the text only says "it" after a target."""
    p = plain(text)
    # A legend's own first name is this object as well: "untap yenna".
    if re.search(r"\{this\}|\bthis\b", p) or r.name and r.name in p or not re.search(r"\btarget (?!player|opponent)[^.]*\. [^.]*\b(it|its)\b", p):
        return None
    for n in r.nodes:
        if n.get("$kind") in ("Pump", "GrantAbility", "Animate", "Untap", "Tap", "PutCounters", "BecomesAspect", "CantBlock", "CombatRestriction", "IsKind", "ObjectIs"):
            what = n.get("Objects") or n.get("Object")
            if isinstance(what, dict) and what.get("$kind") == "Self":
                return f"{n['$kind']} is of this object, which the line never names"
    return None


@check
def whenever_not_a_trigger(text, r):
    p = re.sub(r'^[^—"]{0,40}— ', "", plain(text))
    if re.match(r"(when|whenever|at the beginning of)\b", p) and "this turn" not in p.split(",")[0] and r.nodes and not any(
            # (A siege's mode is a Mode holding a Delayed; the engine keeps its trigger.)
            k in r.kinds for k in ("TriggeredAbility", "ReplacementAbility", "KeywordLine", "ConditionEvent", "Mode")):
        return "opens with a trigger and the record has none"
    return None


@check
def row_type(text, r):
    if re.match(r"\d+(\+|—\d+)? \| ", text) and "DieResultRow" not in r.kinds and "StationThresholdRow" in r.kinds and not re.search(r"flying|/|\{t\}|whenever|on each of your turns", text):
        return "a die row read as a station row"
    return None


@check
def number_lost(text, r):
    p = re.sub(r"\{[^}]*\}|[−+\-]?\d+/[−+\-]?\d+|\[[^\]]*\]:?|^\d+[^|]*\|", " ", plain(text))
    # Energy is written out as that many symbols; "x can't be 0", "for each 1 life" and "two or more are tied" say nothing more.
    p = re.sub(r"\bpay \w+ (?= )|x can't be 0|for each 1\b|if two or more [^.]* tied|one, two, or three|0 or less life|\b(1|one) or more\b", " ", p)
    have = {str(v) for n in r.nodes for v in n.values() if isinstance(v, int) and not isinstance(v, bool)} | set(re.findall(r"\d+", r.json))
    said = [(w, WORDS.get(w, w)) for w in re.findall(r"\b(?:\d+|" + "|".join(w for w in WORDS if w not in ("one", "zero", "twice")) + r")\b", p)]
    low = r.json.lower()
    miss = [w for w, n in said if str(n) not in have and str(w) not in low]
    return f"nothing in the record is {', '.join(miss)}" if miss and r.nodes else None


def says(pattern, *answers, unless=None):
    """A check that a word of the text is answered by one of the record's words."""
    said, answered, but = re.compile(pattern), re.compile("|".join(answers), re.I), re.compile(unless) if unless else None

    def run(text, r):
        p = plain(text)
        m = said.search(p)
        return f"“{m[0]}” isn't in the record" if m and r.nodes and not answered.search(r.json) and not (but and but.search(p)) else None
    return run


CHECKS.update(
    end_of_turn=says(r"until end of turn", "EndOfTurn", "ThisTurn", "Firebreathing"),
    next_turn=says(r"until (the end of )?your next (turn|end step)", '"Next": true', "NextTurn"),
    as_long_as_exiled=says(r"for as long as (it|they) remains? exiled", '"While"', "Remains", "Exiled"),
    once_each_turn=says(r"(only once each turn|only once\b|once each turn)", "Once", "FirstTime", "Ordinal", "First", unless=r"rather than only once"),
    sorcery_speed=says(r"activate only as a sorcery", "Sorcery"),
    random=says(r"\bat random\b", "Random", unless=r"opponents? (chosen )?at random|opponents chosen at random"),
    face_down=says(r"\bface[- ]down\b", "FaceDown", "Face", "Manifest", "Morph", "Cloak"),
    tapped=says(r"\b(enters?|onto the battlefield|create)\b[^.]{0,60}\btapped\b", "Tapped"),
    attacking=says(r"tapped and attacking", "Attacking"),
    another=says(r"\b(another|other)\b", "Another", "Other", "Rest", "OtherThan", "NotSelf", "Those", unless=r"each other\b|in addition to its other|other than|no other|any other|the other"),
    instead=says(r"\binstead\b", "Instead", "Replacement", "Else", "Additional", "Alternative", "EntersBattlefield", "ExileInstead", "Kicked", "To"),
    repeat=says(r"\brepeat this process\b", "Repeat"),
    noncombat=says(r"\bnoncombat\b", "Noncombat", "NonCombat", '"Combat": false'),
    combat_damage=says(r"\bcombat damage\b", "Combat", unless=r"assigns? (its |their )?combat damage"),
    unless=says(r"\bunless\b", "Unless", "Else", "Negated", "Pay", "Optional", "Condition"),
    copies=says(r"\bcop(y|ies)\b", "Copy", "Copies"),
    nontoken=says(r"\bnontoken\b", "Nontoken", '"Token"'),
    greatest=says(r"\b(greatest|highest|least|lowest|most)\b", "Extreme", "Greatest", "Highest", "Lowest", "Least", "Most", "Compared", "AtMost", "Bound", unless=r"at (least|most)|most recent|most \w+ly|least one"),
    choose=says(r"\bof (their|an opponent's) choice\b", "Chooser", "Choice", "Choose", "Chosen", "Player", "By"),
    may=says(r"\bmay\b", "Optional", "May", "AsThough", "Optionally", '"UpTo"', "Additional", "Alternative", "Permission", "Can", unless=r"^(as|you may (cast|play|choose))|any player may activate|you may begin the game|may be spent|as though"),
)


def run(text, abilities, name=""):
    r = Record(abilities, name)
    for name, f in CHECKS.items():
        found = f(text, r)
        if found:
            yield name, found


def lines(rules):
    for raw in open(rules, encoding="utf-8"):
        card = json.loads(raw)
        for face in (card, card.get("Back") or {}):
            for line in face.get("Lines") or []:
                if line.get("EngineClosed"):
                    yield card["Name"], line["Text"], line["Abilities"]


def main():
    if sys.argv[1] == "--pairs":
        caught, alarms, both, any_caught = collections.Counter(), collections.Counter(), collections.Counter(), 0
        pairs = [json.loads(x) for x in open(sys.argv[2], encoding="utf-8")]
        for p in pairs:
            old, new = dict(run(p["Text"], p["Old"], p["Card"])), dict(run(p["Text"], p["New"], p["Card"]))
            caught.update(old.keys() - new.keys())
            both.update(old.keys() & new.keys())
            alarms.update(new.keys())
            any_caught += bool(old.keys() - new.keys())
        print(f"{len(pairs)} pairs, {any_caught} wrong records caught; findings on corrected records {sum(alarms.values())}")
        for name in CHECKS:
            if caught[name] or alarms[name]:
                print(f"  {name:26} caught {caught[name]:3}   also on the corrected {alarms[name]:3}")
        return
    count = collections.Counter()
    seen = set()
    with open(sys.argv[2], "w", encoding="utf-8", newline="\n") as out:
        for card, text, abilities in lines(sys.argv[1]):
            if text in seen:
                continue
            seen.add(text)
            for name, found in run(text, abilities, card):
                count[name] += 1
                out.write(f"{name}\t{card}\t{found}\t{text}\n")
    print(f"{len(seen)} different lines, {sum(count.values())} findings")
    for name, n in count.most_common():
        print(f"  {name:26} {n}")


if __name__ == "__main__":
    main()

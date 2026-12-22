"""Batches for a blind read-back: a line's record (IR) alone, to be put into a sentence before its text is looked at.

    python -I -X utf8 tools/validate/readback.py shapes <rules.jsonl> <out-dir> [--size 50] [--from N] [--long N] [--seed N] [--min-len N] [--max-len N] [--skip key.txt ...]
    python -I -X utf8 tools/validate/readback.py measure <rules.jsonl> <pairs.jsonl> <out-dir> [--size 40] [--seed N] [--skip seen.txt ...]
    python -I -X utf8 tools/validate/readback.py find <rules.jsonl> <regex on the compact record> [<regex on the text>]

"shapes" folds the lines without an override whose records differ only in numbers, colors, names and subtypes, orders the shapes by how many
cards share them, and writes a batch: records only in batch.txt, the texts under the same numbers in key.txt. --from skips the shapes read
before, and --skip those in the key files of earlier batches, whatever their size and order were; --long draws that many of the batch from
the long records instead of the most shared ones.

"measure" mixes records history shows were wrong (pairs.jsonl: Card, Text, Types, Old, New) with as many live lines of like length, unmarked:
batch.txt, key.txt (texts) and truth.txt (which was which, and the corrected record), to be opened in that order.
"""
import argparse
import collections
import glob
import json
import os
import random
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FOLDED = {"CreatureType", "LandType", "ManaColor", "PlaneswalkerType", "CounterKind", "EnchantmentType", "ArtifactType", "PermanentSubtype"}


def many(xs, by=", "):
    return by.join(show(x) for x in xs)


def rest(n, *done):
    """Whatever a special form didn't print, so that nothing in the record is hidden from the reader."""
    more = [f"{k}={show(v)}" for k, v in n.items() if k not in done and k != "$kind" and v not in (False, None, [], {})]
    return " " + " ".join(more) if more else ""


NAMED = {}


def name_bindings(x):
    """What each "#1" of the record stands for, so that a reference shows its object beside its word ("→#1=opponent“it”")."""
    NAMED.clear()
    for n in nodes(x):
        if n.get("Binding") and n.get("$kind") != "Reference":
            f = n.get("Filter") or {}
            what = "+".join(str(k.get("Value")) for k in f.get("Kinds") or []) or "/".join(str(q.get("Value") or q.get("Quality") or "") for q in f.get("Qualifiers") or [])
            NAMED[n["Binding"]] = f"{n.get('Kind') or n.get('Quantifier') or n.get('$kind')} {what}".strip()


def record(abilities):
    """A whole record as the reader sees it, with the marks that point at what a reader slides over."""
    name_bindings(abilities)
    return show(abilities)[1:-1]


def bound(n):
    return f"@{n['Binding']}" if n.get("Binding") else ""


def show(n):
    """A record on one line: the same facts, fewer marks. Fields at their default (false, empty) are left out."""
    if isinstance(n, list):
        return "[" + many(n) + "]"
    if not isinstance(n, dict):
        return str(n)
    kind = n.get("$kind")
    if kind == "Fixed":
        return str(n.get("Value"))
    if kind == "Variable":
        return str(n.get("Name")) + rest(n, "Name")
    if kind == "Self":
        return "THIS" + rest(n)
    if kind == "PlayerSelector":
        return n["Kind"] + bound(n) + rest(n, "Kind", "Binding")
    if kind == "Reference":
        b = n.get("Binding")
        return f"→{b or '?'}{('=' + NAMED[b] if b in NAMED else '=NOTHING') if b else ''}“{n.get('Text')}”" + (f"({show(n['Antecedent'])})" if n.get("Antecedent") else "") + rest(n, "Binding", "Text", "Antecedent")
    if kind == "ObjectSelector":
        count = f"×{show(n['Count'])}" if n.get("Count") else ""
        return "‹" + ("upto " if n.get("UpTo") else "") + str(n.get("Quantifier")) + count + (" other" if n.get("Other") else "") + " " + show(n.get("Filter") or {}) + bound(n) + rest(
            n, "UpTo", "Quantifier", "Count", "Other", "Filter", "Binding") + "›"
    if kind == "QualifierChoice":
        return "(" + f" {str(n.get('Conjunction')).lower()} ".join(show(o) for o in n.get("Options") or []) + ")" + rest(n, "Options", "Conjunction")
    if kind == "TriggeredAbility" and (n.get("Effect") or {}).get("$kind") == "Conditional" and not n.get("If"):
        return f"WHEN {show(n['Trigger'])} DO (asked only on resolving) {show(n['Effect'])}{rest(n, 'Trigger', 'Effect')}"
    if kind == "TriggeredAbility":
        asked = show(n["If"]) if n.get("If") else ""
        # The effect repeats the trigger's condition; said once is enough, unless it differs.
        effect = show(n.get("Effect")).replace("Conditional(If=" + asked, "Conditional(If=THE SAME") if asked else show(n.get("Effect"))
        return f"WHEN {show(n['Trigger'])}{' IF (asked at both times) ' + asked if asked else ''} DO {effect}{rest(n, 'Trigger', 'Effect', 'If')}"
    if kind == "Sequence":
        return "{" + many(n.get("Steps") or [], "; ") + "}" + rest(n, "Steps")
    if kind is None and "Vocabulary" in n:
        return ("non" if n.get("Negated") else "") + str(n.get("Value") or n.get("Quality") or "") + rest(n, "Negated", "Value", "Quality", "Vocabulary")
    if kind is None and "Keyword" in n:
        return str(n["Keyword"]) + rest(n, "Keyword")
    if kind is None and n.get("Phase") and set(n) <= {"Phase", "Next", "Whose", "Part"}:
        return ("next" if n.get("Next") else "") + show(n.get("Phase")) + rest(n, "Phase", "Next")
    if kind is None and "Relation" in n and "Player" in n:
        return ("not-" if n.get("Negated") else "") + f"{n['Relation']}By {show(n['Player'])}" + rest(n, "Relation", "Player", "Negated")
    if kind is None and "Kinds" in n:
        return "|".join(show(k) for k in n["Kinds"]) + qualified(n) + rest(n, "Kinds", "Qualifiers")
    if kind is None and "Qualifiers" in n:
        return "anything" + qualified(n) + rest(n, "Qualifiers")
    if kind is None and not any(v not in (False, None, [], {}) for v in n.values()):
        return "of-no-stated-kind"
    if kind is None:
        return rest(n).strip()
    first = next((k for k in ("Effect", "Object", "Objects", "Player") if n.get(k) not in (None, False, [], {})), None)
    return f"{kind}({show(n[first]) if first else ''}{rest(n, first)})".replace("( ", "(")


def qualified(n):
    return " that is " + " AND ".join(show(q) for q in n["Qualifiers"]) if n.get("Qualifiers") else ""


def nodes(x):
    if isinstance(x, dict):
        yield x
        for v in x.values():
            yield from nodes(v)
    elif isinstance(x, list):
        for v in x:
            yield from nodes(v)


def shape(x):
    """The record with its numbers, colors, names and subtypes rubbed out."""
    if isinstance(x, dict):
        if x.get("Vocabulary") in FOLDED:
            return (x["Vocabulary"], bool(x.get("Negated")))
        if x.get("$kind") == "Fixed":
            return "n"
        return tuple((k, shape(v)) for k, v in sorted(x.items()) if v not in (False, None, [], {}) and k not in ("Binding", "Symbols", "Name", "Subtypes", "Colors"))
    if isinstance(x, list):
        return tuple(shape(v) for v in x)
    return "n" if isinstance(x, int) and not isinstance(x, bool) else re.sub(r"\d+|\{[^}]*\}", "n", x) if isinstance(x, str) else x


def overridden():
    lines = set()
    for path in glob.glob(os.path.join(ROOT, "MTGRulesIR", "Overrides", "*.jsonl")):
        with open(path, encoding="utf-8-sig") as f:
            for row in f:
                if row.strip().startswith("{"):
                    d = json.loads(row)
                    lines.add((d["Card"].lower(), d["Text"].lower()))
    return lines


def live(path, keep_overridden=False):
    """Every line of every face that has a record: (card, types, text, abilities), without the abilities that only restate reminder text."""
    skip = set() if keep_overridden else overridden()
    with open(path, encoding="utf-8") as f:
        for row in f:
            d = json.loads(row)
            for face in (d, d.get("Back") or {}):
                name = face.get("Name") or d["Name"]
                for line in face.get("Lines") or []:
                    own = [ability for i, ability in enumerate(line["Abilities"]) if i not in (line.get("Reminders") or [])]
                    if own and (name.lower(), line["Text"].lower()) not in skip:
                        yield name, face.get("Types") or d["Types"], line["Text"], own


def write(out, name, rows):
    with open(os.path.join(out, name), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(rows) + "\n")


def texts_in(paths):
    """The card texts of key files written before."""
    read = set()
    for path in paths:
        with open(path, encoding="utf-8") as f:
            read |= {row.rstrip("\n").split(" | ", 1)[1] for row in f if " | " in row}
    return read


def shapes(a):
    groups = collections.OrderedDict()
    before, read = texts_in(a.skip), set()
    for card, types, text, abilities in live(a.rules):
        if text in before:
            read.add(hash(shape(abilities)))
        g = groups.setdefault(hash(shape(abilities)), [set(), card, types, text, abilities])
        g[0].add(card)
    ranked = sorted((g for k, g in groups.items() if k not in read), key=lambda g: -len(g[0]))
    sized = [(len(show(g[4])), g) for g in ranked]
    longest = [g for n, g in sized if a.min_len <= n <= a.max_len]
    random.Random(a.seed).shuffle(longest)
    # Keyword lines and mana abilities by the thousand say nothing a reader could miss.
    common = [g for n, g in sized if n >= 60][a.start:a.start + a.size - a.long]
    batch = common + [g for g in longest if g not in common][:a.long]
    total = sum(len(g[0]) for g in ranked)
    write(a.out, "batch.txt", [f"{i}. [{g[2]}] {record(g[4])}\n" for i, g in enumerate(batch, 1)])
    write(a.out, "key.txt", [f"{i}. {g[1]} (×{len(g[0])}) | {g[3]}" for i, g in enumerate(batch, 1)])
    print(f"{len(ranked)} shapes not read yet on {total} card lines; {len(batch)} written, shared by {sum(len(g[0]) for g in batch)} cards")


def measure(a):
    seen = set()
    for path in a.skip:
        with open(path, encoding="utf-8") as f:
            seen |= {row.split(" | ")[0].split(". ", 1)[-1] for row in f if " | " in row}
    with open(a.pairs, encoding="utf-8") as f:
        pairs = [json.loads(row) for row in f]
    known = {p["Card"] for p in pairs}
    pick = random.Random(a.seed)
    wrong = pick.sample([p for p in pairs if p["Card"] not in seen and p["Old"]], a.size)
    # Controls of like length, or the length alone would tell them apart.
    by_length = collections.defaultdict(list)
    for card, types, text, abilities in live(a.rules):
        if card not in known and card not in seen:
            by_length[len(text) // 20].append((card, types, text, abilities))
    rows = []
    for p in wrong:
        near = next(by_length[len(p["Text"]) // 20 + d] for d in (0, 1, -1, 2, -2, 3, -3, -5, -8) if by_length.get(len(p["Text"]) // 20 + d))
        rows += [("WRONG", p["Card"], p["Types"], p["Text"], p["Old"], record(p["New"])), ("live", *near.pop(pick.randrange(len(near))), "")]
    pick.shuffle(rows)
    write(a.out, "batch.txt", [f"{i}. [{r[2]}] {record(r[4])}\n" for i, r in enumerate(rows, 1)])
    write(a.out, "key.txt", [f"{i}. {r[1]} | {r[3]}" for i, r in enumerate(rows, 1)])
    write(a.out, "truth.txt", [f"{i}. {r[0]} {r[1]}" + (f"\n     now: {r[5]}" if r[5] else "") for i, r in enumerate(rows, 1)])
    print(f"{len(rows)} written")


def find(a):
    shaped, words = re.compile(a.record), re.compile(a.text or "")
    n = 0
    for card, types, text, abilities in live(a.rules):
        if words.search(text) and shaped.search(s := record(abilities)):
            n += 1
            print(f"{card} [{types}] | {text}\n     {s}")
    print(n, "lines")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    top = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    subs = top.add_subparsers(required=True)
    p = subs.add_parser("shapes")
    p.add_argument("rules"), p.add_argument("out")
    p.add_argument("--size", type=int, default=50), p.add_argument("--from", dest="start", type=int, default=0), p.add_argument("--long", type=int, default=0)
    p.add_argument("--seed", type=int, default=1), p.add_argument("--min-len", type=int, default=500), p.add_argument("--max-len", type=int, default=2500)
    p.add_argument("--skip", nargs="*", default=[])
    p.set_defaults(run=shapes)
    p = subs.add_parser("measure")
    p.add_argument("rules"), p.add_argument("pairs"), p.add_argument("out")
    p.add_argument("--size", type=int, default=40), p.add_argument("--seed", type=int, default=1), p.add_argument("--skip", nargs="*", default=[])
    p.set_defaults(run=measure)
    p = subs.add_parser("find")
    p.add_argument("rules"), p.add_argument("record"), p.add_argument("text", nargs="?")
    p.set_defaults(run=find)
    args = top.parse_args()
    if hasattr(args, "out"):
        os.makedirs(args.out, exist_ok=True)
    args.run(args)

"""Which abilities do the older tests (MTGEngine.Tests) prove? mute_old.py <rules.jsonl> <work folder> [--again] [card ...]

Asks it of every ability whose shape no ledger proves (parcels.py --strict) on a card that a test uses. First it runs the suite once to hear which test
asks for which card (kept in the work folder; --again hears it anew: do so after the tests have changed). Then each ability in turn does nothing, though
what is cast, used or triggered still is, for its costs: many cards to a run, but never one that a test watched for another card uses too. An ability
of several steps that a test notices loses each step in turn as well, and is proved only if every one is noticed (but for shuffling and the like).
A failure counts unless
  - the test is of the computer's play, which may choose otherwise for any loss, or reads the card's record rather than playing it;
  - it lies inside the engine or is for a card that isn't there: the ability wasn't missed, something broke.
Writes <work folder>/noticed.json (each ability asked about, the tests that notice and what they said, the steps nobody noticed) and
tools/validate/old-tests.tsv, which parcels.py counts as proof: card, line (through both faces), ability of the line, its shape's hash, a test; one
row a shape. With cards named, all their abilities are asked about and the table stays as it is. Build MTGEngine.Tests first.
"""
import argparse, collections, copy, json, os, re, subprocess, sys, time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from xml.sax.saxutils import escape
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root / "tools" / "validate"))
import parcels

AT_ONCE = 5
# What the computer plays by (the names of MTGEngine.Agents), and games with any of the cards.
JUDGEMENT = {n for path in (root / "MTGEngine.Agents").rglob("*.cs") if "obj" not in path.parts
             for n in re.findall(r"^(?:public |internal |static |sealed |abstract |partial |readonly )*(?:class|record struct|record|struct|enum|interface) (\w+)", path.read_text(encoding="utf-8-sig"), re.M)}
BOT = re.compile(r"\b(?:" + "|".join(sorted(JUDGEMENT - {"RandomAgent", "PassiveAgent", "ScriptedAgent", "GameText"})) + r")(?=[.(])|new SearchOptions|Cards\.All\b")
RECORD = re.compile(r"\.SpellEffects\b|Named\([^()]*\)(?:\.Back)?\.Abilities|\.Abilities\.(?:OfType|Select|First|Single|Where)|NodeWalker|TargetSlots|Cards\.Rules|InterpretReport")
# What keeps its cost, its trigger or its place among the modes, and loses its effect; anything else goes altogether.
EMPTIED = {"SpellAbility", "TriggeredAbility", "ActivatedAbility", "LoyaltyAbility", "ChapterAbility", "Mode", "DieResultRow"}
NOTHING = {"$kind": "Sequence", "Steps": []}
# Steps a play seldom shows, and needn't.
UNSEEN = {"Shuffle", "Reveal", "StillOfKind"}


def steps(node):
    """Each step of each sequence in the record, the innermost: the list it stands in, and its place."""
    if isinstance(node, list):
        return [x for y in node for x in steps(y)]
    if not isinstance(node, dict):
        return []
    if node.get("$kind") != "Sequence":
        return steps(list(node.values()))
    return [x for i, step in enumerate(node["Steps"]) for x in steps(step) or [(node["Steps"], i)]]


def without(card, line, ability, step=None):
    """The card's record when an ability, or one step of it, does nothing."""
    card = copy.deepcopy(card)
    abilities = [x for face in (card, card.get("Back") or {}) for x in face.get("Lines") or []][line]["Abilities"]
    if step is not None:
        among, place = steps(abilities[ability])[step]
        among[place] = NOTHING
        return card
    inner = abilities[ability]
    while "Ability" in inner:
        inner = inner["Ability"]
    if inner["$kind"] in EMPTIED:
        inner["Effect"] = NOTHING
    else:
        del abilities[ability]
    return card


def run(folder, name, methods=None, **variables):
    """Each test case that ran, (class, method, arguments), with None, or with what it said as it failed."""
    settings, trx = folder / f"{name}.runsettings", folder / f"{name}.trx"
    chosen = "" if methods is None else "<TestCaseFilter>" + escape("|".join(f"FullyQualifiedName=MTGEngine.Tests.{c}.{m}" for c, m in sorted(methods))) + "</TestCaseFilter>"
    settings.write_text(f"<RunSettings><RunConfiguration>{chosen}</RunConfiguration></RunSettings>", encoding="utf-8")
    trx.unlink(missing_ok=True)
    subprocess.run(["dotnet", "test", str(root / "MTGEngine.Tests"), "--no-build", "--nologo", "--settings", str(settings), "--logger", f"trx;LogFileName={trx}"],
                   env=dict(os.environ, DOTNET_DefaultStackSize="1000000", **variables), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=3600)
    found = {}
    for x in ET.parse(trx).iter():
        if x.tag.endswith("UnitTestResult") and x.get("outcome") != "NotExecuted":
            head, _, row = x.get("testName").partition("(")
            said = {y.tag.rsplit("}")[-1]: y.text or "" for y in x.iter()}
            found[(*head.split(".")[-2:], row.replace('\\"', '"'))] = (said.get("Message", ""), said.get("StackTrace", "")) if x.get("outcome") == "Failed" else None
    return found


def sources():
    """The text of each test class, and the tests of the computer's play and of records, by themselves or through a helper."""
    texts, bot, record = {}, set(), set()
    for path in (root / "MTGEngine.Tests").glob("*.cs"):
        text = path.read_text(encoding="utf-8-sig").replace("\r\n", "\n")
        classes = re.findall(r"^(?:public |internal |static |sealed |partial )*class (\w+)", text, re.M)
        for c in classes:
            texts[c] = texts.get(c, "") + re.sub(r"InlineData\(.*\)\]", "", text)
        # A member begins at four spaces with its signature, whose name stands before the first bracket, sign or end of line (a tuple it returns left out).
        members = {}
        for x in re.split(r"\n(?=    [a-z])", text)[1:]:
            if m := re.search(r"(\w+)\s*(?:<[\w, ]+>)?\s*(?:\(|=|\{|$)", re.sub(r"(?<= )\([^()]*\)\??(?= \w)", "", x.split("\n")[0])):
                members[m[1]] = members.get(m[1], "") + re.sub(r'"(?:[^"\\\n]|\\.)*"', '""', x)
        for what, tests in (BOT, bot), (RECORD, record):
            found = {n for n, x in members.items() if what.search(x)}
            while more := {n for n, x in members.items() if n not in found and any(re.search(rf"\b{w}\b", x) for w in found)}:
                found |= more
            tests |= {(c, n) for c in classes for n in found}
    return texts, bot, record


def uses(asked, ran, texts):
    """The test cases that use each card: of a theory only the rows that name it, where nothing else in the class does."""
    rows, of, cases = collections.defaultdict(list), collections.defaultdict(list), collections.defaultdict(set)
    for case in ran:
        rows[case[:2]].append(case)
    for method in rows:
        of[method[0]].append(method)
    for line in asked.read_text(encoding="utf-8").splitlines():
        card, c, m = line.split("\t")
        for method in of[c] if m == "*" else [(c, m)]:
            every = rows[method]
            own = [x for x in every if card in x[2]]
            # (The runner cuts long arguments short.)
            fixed = not own or f'"{card}"' in texts[c] or any("\u00b7\u00b7\u00b7" in x[2] for x in every)
            cases[card.lower()].update(every if fixed else own)
    return cases


def broke(said):
    """Whether the failure lies elsewhere than in what the test asked of the game."""
    message, trace = said
    first = next((x for x in trace.splitlines() if "MTGEngine." in x), "")
    if "No fixture card named" in message or "MTGEngine.Tests." not in first and "Xunit" not in message and "Assert." not in message:
        return True
    # The test's own line, where it asks whether an ability is there, or waits, rather than what it does.
    at = re.findall(r" in (\S.*\.cs):line (\d+)", trace)
    return bool(at) and re.search(r"\.(?:Abilities|DelayedTriggers)", Path(at[-1][0]).read_text(encoding="utf-8-sig").splitlines()[int(at[-1][1]) - 1]) is not None


def ask(folder, name, questions, cases):
    """What each question's tests said without what it takes away. A question is a card, the record that lacks it, and the test cases to watch."""
    runs = []
    for i, (card, _, watched) in sorted(enumerate(questions), key=lambda x: -len(cases[x[1][0].lower()])):
        own = cases[card.lower()]
        for r in runs:
            if r["used"].isdisjoint(watched) and r["watched"].isdisjoint(own) and card not in r["cards"]:
                break
        else:
            runs.append(r := dict(used=set(), watched=set(), cards=set(), questions=[]))
        r["used"] |= own; r["watched"] |= watched; r["cards"].add(card); r["questions"].append(i)
    print(f"{len(questions):,} questions in {len(runs)} runs", flush=True)

    def mute(n):
        began, r, path = time.time(), runs[n], folder / f"{name}{n:03}.jsonl"
        path.write_text("".join(json.dumps(questions[i][1], ensure_ascii=False) + "\n" for i in r["questions"]), encoding="utf-8")
        found = run(folder, f"{name}{n:03}", {x[:2] for x in r["watched"]}, CARD_MUTED=str(path))
        print(f"{name}{n:03}: {len(r['questions'])} questions, {len(found)} tests, {time.time() - began:.0f} s", flush=True)
        return found

    answers = [None] * len(questions)
    with ThreadPoolExecutor(AT_ONCE) as pool:
        for r, found in zip(runs, pool.map(mute, range(len(runs)))):
            for i in r["questions"]:
                answers[i] = {x: found[x] for x in sorted(questions[i][2]) if found.get(x)}
    return answers


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("rules"); ap.add_argument("folder"); ap.add_argument("cards", nargs="*"); ap.add_argument("--again", action="store_true")
    args = ap.parse_args()
    folder = Path(args.folder).resolve(); folder.mkdir(parents=True, exist_ok=True)
    asked, base = folder / "asked.tsv", folder / "base.json"
    if args.again or not base.exists():
        asked.unlink(missing_ok=True)
        base.write_text(json.dumps(list(run(folder, "base", CARD_ASKED=str(asked)).items())), encoding="utf-8")
    ran = {tuple(k): v for k, v in json.loads(base.read_text(encoding="utf-8"))}
    print("failing with nothing muted:", [".".join(k[:2]) for k, v in ran.items() if v])
    texts, bot, record = sources()
    print(f"{len(ran):,} test cases; aside: {sum(k[:2] in bot for k in ran):,} of the computer's play, {sum(k[:2] in record - bot for k in ran):,} that read records")
    fair = {k for k, v in ran.items() if not v and k[:2] not in bot | record}
    cases = collections.defaultdict(set, {c: x & fair for c, x in uses(asked, ran, texts).items()})
    left = parcels.left(args.rules)
    units = []
    for raw in open(root / "MTGEngine.Tests/Cards/cards.jsonl", encoding="utf-8-sig"):
        name, _, faces = parcels.read(raw)
        if cases[name.lower()] and (not args.cards or name in args.cards):
            card = json.loads(raw)
            units += [dict(card=name, line=n, ability=k, shape=parcels.hashed(s), record=card) for n, (_, found) in enumerate(x for _, lines in faces for x in lines)
                      for k, s in enumerate(found) if args.cards or s in left]
    print(f"{len(units):,} abilities on {len({x['card'] for x in units}):,} cards")

    for x, answer in zip(units, ask(folder, "whole", [(x["card"], without(x["record"], x["line"], x["ability"]), cases[x["card"].lower()]) for x in units], cases)):
        x["broke"] = {k: v for k, v in answer.items() if broke(v)}
        x["tests"] = {k: v for k, v in answer.items() if k not in x["broke"]}
        x["steps"], x["unnoticed"], x["by"] = 0, [], collections.Counter()
    parts = []
    for x in units:
        lines = [y for face in (x["record"], x["record"].get("Back") or {}) for y in face.get("Lines") or []]
        kinds = [among[place]["$kind"] for among, place in steps(lines[x["line"]]["Abilities"][x["ability"]])] if x["tests"] else []
        if sum(k not in UNSEEN for k in kinds) > 1:
            parts += [(x, i, k) for i, k in enumerate(kinds) if k not in UNSEEN]
    for (x, i, kind), answer in zip(parts, ask(folder, "step", [(x["card"], without(x["record"], x["line"], x["ability"], i), set(x["tests"])) for x, i, _ in parts], cases)):
        found = [k for k, v in answer.items() if not broke(v)]
        x["by"].update(found)
        x["steps"] += 1
        if not found:
            x["unnoticed"].append(f"{i} {kind}")
    for x in units:
        # The test that notices the most steps comes first, and one named after the card before others.
        by, word = x.pop("by"), re.sub(r"\W", "", re.split(r"[ ,]", x["card"])[0]).lower(); del x["record"]
        x["tests"] = [[*k, *v] for k, v in sorted(x["tests"].items(), key=lambda y: (-by[y[0]], word not in y[0][1].lower(), y[0]))]
        x["broke"] = [[*k, *v] for k, v in x["broke"].items()]
    (folder / "noticed.json").write_text(json.dumps(units, ensure_ascii=False, indent=1), encoding="utf-8")
    shapes = lambda found: len({x["shape"] for x in found})
    seen = [x for x in units if x["tests"]]
    whole = [x for x in seen if not x["unnoticed"]]
    print(f"{len(seen):,} noticed, {len(whole):,} of them in every step; {shapes(whole):,} shapes (and {shapes(seen) - shapes(whole):,} in part) of {shapes(units):,} asked about")
    if args.cards:
        for x in units:
            print(x["card"], x["line"], x["ability"], sorted({".".join(t[:2]) for t in x["tests"]}), "unnoticed:", x["unnoticed"], "broke:", sorted({".".join(t[:2]) for t in x["broke"]}))
        return
    table = {}
    for x in sorted(whole, key=lambda x: (x["card"], x["line"])):
        table.setdefault(x["shape"], "\t".join(map(str, (x["card"], x["line"], x["ability"], x["shape"], ".".join(x["tests"][0][:2])))))
    (root / "tools/validate/old-tests.tsv").write_text("\n".join(sorted(table.values())) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()

"""Short builders for hand-written line overrides, for scripts that write a line-overrides-N.jsonl.

A script puts this folder on sys.path, does "from irb import *", calls line(card, fragment, abilities, note) for each line and write(path).
The fragment must pick one blocked line of the card's face, whose exact text is taken from the corpus; the vocabulary of a kind or qualifier
word is the one the corpus gives it most often (term("Moon", "LandType") to say it). "!Token" negates a qualifier.
"""
import collections, json, os, sys

RULES = os.environ.get("RULES", "C:/Users/James/source/forge-study/lower-r15/rules.jsonl")
_cards, _vocab, _out, _errors = {}, None, [], []


def _load():
    global _vocab
    counts = collections.defaultdict(collections.Counter)

    def walk(n):
        if isinstance(n, dict):
            if n.get("Vocabulary"):
                word = n.get("Value", n.get("Quality"))
                counts["K" if "Value" in n else "Q", word][n["Vocabulary"]] += 1
            for v in n.values():
                walk(v)
        elif isinstance(n, list):
            for v in n:
                walk(v)
    for raw in open(RULES, encoding="utf-8"):
        c = json.loads(raw)
        for f in [c] + ([c["Back"]] if c.get("Back") else []):
            _cards.setdefault(f["Name"], []).extend(f["Lines"])
            walk(f["Lines"])
    _vocab = {k: v.most_common(1)[0][0] for k, v in counts.items()}


def N(kind, **f):
    return {"$kind": kind, **{k: v for k, v in f.items() if v is not None}}


def _word(kind, w):
    if _vocab is None:
        _load()
    other = "Q" if kind == "K" else "K"
    v = _vocab.get((kind, w)) or _vocab.get((other, w))
    assert v, f"no vocabulary for {w}"
    return v


def term(w, vocab=None):
    return w if isinstance(w, dict) else {"Value": w, "Vocabulary": vocab or _word("K", w)}


def qual(w, vocab=None):
    if isinstance(w, dict):
        return w
    neg = w.startswith("!")
    w = w.lstrip("!")
    return {"Quality": w, "Negated": neg, "Vocabulary": vocab or _word("Q", w)}


def P(kind, **f):
    return N("PlayerSelector", Kind=kind, **f)


you, opp, anyopp, each, topp, tplayer = (P(k) for k in ("You", "EachOpponent", "AnyOpponent", "EachPlayer", "TargetOpponent", "TargetPlayer"))
me = N("Self")
X = N("Variable", Name="X")


def F(n):
    return N("Fixed", Value=n) if isinstance(n, int) else n


def words(x):
    return x.split() if isinstance(x, str) else list(x or [])


def filt(kinds="", quals="", ctrl=None, own=None, With=None, zone=None, notctrl=None):
    f = {}
    if kinds:
        f["Kinds"] = [term(k) for k in words(kinds)]
    if quals:
        f["Qualifiers"] = [qual(q) for q in words(quals)]
    who = ctrl or own or notctrl
    if who:
        f["Controller"] = {"Player": who, "Relation": "Own" if own else "Control", "Negated": bool(notctrl)}
    if With:
        f["With"] = With if isinstance(With, list) else [With]
    if zone:
        f["Zone"] = zone
    return f


def obj(q, kinds="", quals="", count=None, upto=False, other=False, bind=None, **f):
    return N("ObjectSelector", Quantifier=q, Filter=filt(kinds, quals, **f), Count=F(count), UpTo=upto, Other=other, Binding=bind)


def target(kinds="", quals="", **f):
    return obj("Target", kinds, quals, **f)


def ref(b, text="it", ante=None):
    return N("Reference", Binding=b, Text=text, Antecedent=ante)


def zone(z, owner=None, **f):
    return {"Zone": z, **({"Owner": owner} if owner else {}), **f}


def rel(relation, to):
    return N("Related", Relation=relation, To=to)


def seq(*s):
    return N("Sequence", Steps=list(s))


def may(e, who=you):
    return N("Optional", Effect=e, Chooser=who)


def iff(c, t, e=None):
    return N("Conditional", If=c, Then=t, Else=e)


def let(e, d, name="X"):
    return N("LetVariable", Effect=e, Name=name, Definition=d)


def draw(n=1, who=you):
    return N("Draw", Player=who, Count=F(n))


def gain(n, who=you):
    return N("GainLife", Player=who, Amount=F(n))


def lose(n, who=you):
    return N("LoseLife", Player=who, Amount=F(n))


def dmg(n, to, src=me):
    return N("DealDamage", Source=src, Portions=[{"Amount": F(n), "To": to}])


def count(sel):
    return N("CountOf", Of=sel)


def char(of, c):
    return N("CharacteristicOf", Of=of, Characteristic=c)


def bound(chars, value, cmp="LessOrEqual"):
    return N("CharacteristicBound", Characteristics=words(chars), Value=F(value), Comparison=cmp, Total=False)


def spec(kind, n=1):
    return {"Kind": kind, "Count": F(n)}


def counters(on, kind="+1/+1", n=1):
    return N("PutCounters", Objects=on, Counters=spec(kind, n))


def kw(*names):
    return [k if isinstance(k, dict) else {"Keyword": k} for k in names]


eot = N("UntilPhase", Phase={"Phase": "EndOfTurn", "Next": False})
this_turn = N("ThisTurn", Period="Turn")


def pump(o, p=None, t=None, keywords=None, dur=eot, **f):
    return N("Pump", Objects=o, Power=F(p), Toughness=F(t), Keywords=kw(*words(keywords)) if keywords else None, Duration=dur, Remove=False, **f)


def move(o, to, tapped=False, under=None, **f):
    return N("ChangeZone", Objects=o, To=to, Tapped=tapped, UnderControlOf=under, **f)


def exile(o, **f):
    return N("Exile", Objects=o, **f)


def token(types, subtypes, colors, p, t, keywords=None, n=1, tapped=False, attacking=False, name=None, legendary=False, abilities=None, who=None, **f):
    assert not any("/" in w for w in [*words(types), *words(subtypes), *words(colors)]), "separate types with spaces"
    return N("CreateTokens", Token=N("TokenSpec", Types=words(types), Subtypes=words(subtypes) or None, Colors=words(colors) or None, Power=F(p), Toughness=F(t), Name=name,
                                     Keywords=kw(*words(keywords)) if keywords else None, Abilities=abilities, Tapped=tapped, Attacking=attacking, Legendary=legendary, **f), Count=F(n), Player=who)


def predefined(name, n=1, who=None, tapped=False):
    return N("CreateTokens", Token=N("TokenSpec", Tapped=tapped, Attacking=False, Predefined=name), Count=F(n), Player=who)


def on(events, subject=me, **f):
    return N("ObjectEvent", Subject=subject, Events=words(events), **f)


def phase(p, whose=None, part="Beginning"):
    return N("PhaseEvent", At={"Phase": p, "Part": part, **({"Whose": whose} if whose else {}), "Next": False})


def trig(event, effect, If=None):
    return N("TriggeredAbility", Trigger=event, Effect=effect, If=If)


def act(costs, effect):
    return N("ActivatedAbility", Costs=costs, Effect=effect)


def mana(*symbols):
    return N("PayMana", Symbols=list(symbols))


tap = N("TapSelf")


def cost(e):
    return N("ActionCost", Action=e)


def loyal(n, e):
    return N("LoyaltyAbility", Change=F(n), Effect=e)


def spell(e):
    return N("SpellAbility", Effect=e)


def static(e, While=None):
    return N("StaticAbility", Effect=e, While=While)


def when_done(e, If=None):
    return N("WhenDone", Player=you, Effect=e, If=If)


def happened(event, span="ThisTurn"):
    return N("Happened", Event=event, Span=span)


def cmp(a, op, b):
    return N("CompareCount", Count=F(a), Comparison=op, Threshold=F(b))


def line(card, fragment, abilities, note):
    if _vocab is None:
        _load()
    found = [l for l in _cards.get(card, []) if fragment in l["Text"]]
    # The blocked line of several; a line that already lowers (one the interpreter rejects) when only it has the fragment.
    hits = {l["Text"] for l in found if not l.get("EngineClosed")} or {l["Text"] for l in found}
    if len(hits) != 1:
        _errors.append(f"{card}: {len(hits)} lines have {fragment!r}")
        return
    _out.append({"Card": card, "Text": hits.pop(), "Abilities": abilities if isinstance(abilities, list) else [abilities], "Note": note})


def taken(path, card, edit=lambda a: a, note=None):
    """A line another draft wrote (a paraphrase's output), its abilities edited."""
    rows = [r for r in map(json.loads, (l for l in open(path, encoding="utf-8") if l.startswith("{"))) if r["Card"] == card]
    assert len(rows) == 1, f"{card}: {len(rows)} rows"
    r = rows[0]
    r["Abilities"] = edit(r["Abilities"])
    r["Note"] = note or r["Note"]
    _out.append(r)


def write(path, comment):
    for error in _errors:
        print("SKIPPED", error)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(f"// {comment}\n" + "".join(json.dumps(r, ensure_ascii=False, separators=(",", ":")) + "\n" for r in _out))
    print(f"{len(_out)} lines written to {path}")

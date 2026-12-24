"""recorded.py FILE [more ...] [show=3] [seed=1]: what a recording (`arena ... record=FILE`, .gz or plain) holds, and what is wrong in it.
Games, decisions, options a decision, how often the search's best, the simple bot's choice and an explored one was played, wins by deck,
broken lines, and a few decisions printed to be read."""
import sys, json, gzip, random, collections, os

MUST = ["v", "game", "d", "player", "decks", "turn", "step", "own", "stack", "onstack", "combat", "features", "rich", "cards", "options", "chosen", "prior", "won", "turns", "teacher"]
KINDS = {"pass", "land", "cast", "activate", "unlock", "other"}


def lines(path):
    with (gzip.open if path.endswith(".gz") else open)(path, "rt", encoding="utf-8") as f:
        try:
            yield from f
        except EOFError:
            print(f"{path}: the last game is cut off (going on with the run mends it)")


def wrong(x):
    """What is wrong with a line, or None."""
    if missing := [k for k in MUST if k not in x]:
        return "missing " + ", ".join(missing)
    n, options = len(x["cards"]), x["options"]
    if not options or not 0 <= x["chosen"] < len(options) or x["prior"] is not None and not 0 <= x["prior"] < len(options):
        return "chosen or prior is no option"
    if x["won"] not in (0, 0.5, 1) or len(x["decks"]) != 2:
        return "won or decks"
    if any(not isinstance(v, (int, float)) for v in x["features"] + x["rich"]):
        return "a feature that is no number"
    if any(len(c) != (14 if c[1] == "B" else 3) for c in x["cards"]):
        return "a card's row"
    if any(c[1] == "H" and not c[2] and c[0] == "?" for c in x["cards"]):
        return "an unknown card in the opponent's hand"
    for o in options:
        if o["kind"] not in KINDS:
            return "kind " + str(o["kind"])
        if not -1 <= o["source"] < n or any(not -3 <= t < n for t in o["targets"]):
            return "a place that isn't there"
        if any(not 0 <= a < n or x["cards"][a][1] != "B" or not x["cards"][a][2] for a in o["attack"] or []):
            return "an attacker that isn't the player's permanent"
        if any(not (0 <= b < n and 0 <= a < n and x["cards"][b][2] and not x["cards"][a][2]) for b, a in o["block"] or []):
            return "a block that isn't one"
    return None


def show(x):
    def name(i):
        return {-1: "me", -2: "opponent", -3: "stack"}.get(i) or f"{'my' if x['cards'][i][2] else 'their'} {x['cards'][i][0]}@{i}"

    def row(i, c):
        words = [f"{c[0]}@{i}"]
        if c[1] == "B":
            words += [f"{c[5]}/{c[6]}"] * bool(c[4]) + ["tapped"] * bool(c[3]) + [f"damage {c[7]}"] * bool(c[7]) + [f"counters {c[8]}"] * bool(c[8]) + [f"loyalty {c[9]}"] * bool(c[9]) + ["new"] * bool(c[10]) + ["face down"] * bool(c[11]) + [f"doors {c[12]}"] * bool(c[12]) + [f"on {name(c[13])}"] * (c[13] >= 0)
        return " ".join(words)
    print(f"\n{x['game']} decision {x['d']}: player {x['player']} ({x['decks'][0]} against {x['decks'][1]}), {'own' if x['own'] else 'their'} turn {x['turn']}, {x['step']}; {'won' if x['won'] == 1 else 'lost' if x['won'] == 0 else 'drew'} on turn {x['turns']}")
    for zone, title in ("B", "battlefield"), ("H", "hand"), ("G", "graveyard"), ("X", "exile"):
        for mine in 1, 0:
            if some := [row(i, c) for i, c in enumerate(x["cards"]) if c[1] == zone and c[2] == mine]:
                print(f"  {'my' if mine else 'their'} {title}: " + "; ".join(some))
    if x["onstack"]:
        print("  stack: " + "; ".join(f"{'my' if m else 'their'} {n} ({k}{' at ' + ', '.join(map(name, t)) if t else ''})" for n, m, k, t in x["onstack"]))
    if x["combat"]:
        print("  combat: " + "; ".join(f"{name(a)}{' blocked by ' + ', '.join(map(name, b)) if b else ''}" for a, b in x["combat"]))
    for i, o in enumerate(x["options"]):
        marks = ["played" + (" (explored)" if x.get("explored") else "")] * (i == x["chosen"]) + ["the simple bot's"] * (i == x["prior"])
        mean = "failed" if worth(o) is None else f"{worth(o):.3f}"
        mean += "".join(f" {k} {o[k]:.3f}" for k in ("leaf0", "value0", "leaf", "value", "leaf2", "value2") if o.get(k) is not None)
        places = [f"from {o['source']}"] * (o["source"] >= 0) + [f"at {', '.join(map(name, o['targets']))}"] * bool(o["targets"]) + [f"attack {', '.join(map(name, o['attack'] or [])) or 'none'}"] * (o["attack"] is not None) + ["block " + (", ".join(f"{name(a)} with {name(b)}" for b, a in o["block"] or []) or "none")] * (o["block"] is not None)
        print(f"  {mean} of {o['n']:3} {o['text']} [{' '.join([o['kind'], *places])}]{'  <- ' + ', '.join(marks) if marks else ''}")


def worth(o):
    """What was made of an option: its mean, or where it was played no further than the judges look (short), their words at the last turn they saw."""
    if o["mean"] is not None:
        return o["mean"]
    # ("leaf0": the plan carried out; "leaf": after the next turn; "leaf2": after the one after that.)
    last = max((k[4:] for k in o if k.startswith("leaf") and o[k] is not None), key=lambda x: int(x or 1), default=None)
    words = [] if last is None else [o[k + last] for k in ("leaf", "value") if o.get(k + last) is not None]
    return sum(words) / len(words) if words else None


def main():
    files = [a for a in sys.argv[1:] if "=" not in a]
    settings = dict(a.split("=", 1) for a in sys.argv[1:] if "=" in a)
    most, drawn = int(settings.get("show", 3)), random.Random(int(settings.get("seed", 1)))
    broken, kept, seen = collections.Counter(), [], set()
    size, letters, decisions, options, best, prior, known, explored, combat = [0] * 9
    kinds, steps, spread = collections.Counter(), collections.Counter(), collections.Counter()
    decks, seats, dealt = collections.defaultdict(list), {}, collections.defaultdict(set)
    for path in files:
        size += os.path.getsize(path)
        last, number = None, 0
        for line in lines(path):
            letters += len(line)
            try:
                x = json.loads(line)
            except ValueError:
                broken["not JSON"] += 1
                continue
            if why := wrong(x):
                broken[why] += 1
                continue
            if x["game"] != last:
                if (x["game"], x["teacher"]) in seen:
                    broken["a game twice, or in pieces"] += 1
                seen.add((x["game"], x["teacher"]))
                seed, n = map(int, x["game"].split("-"))
                dealt[seed + n // 2].add((path, seed))
                last, number = x["game"], 0
            if x["d"] != number:
                broken["a decision missing or out of order"] += 1
            number = x["d"] + 1
            won = seats.setdefault((path, x["game"], x["player"]), (x["decks"][0], x["won"]))
            if won != (x["decks"][0], x["won"]):
                broken["a game that says two things"] += 1
            decisions += 1
            options += len(x["options"])
            spread[min(len(x["options"]), 12)] += 1
            top = max((worth(o) for o in x["options"] if worth(o) is not None), default=0)
            # (The words are rounded: a tie can look like less.)
            best += abs((worth(x["options"][x["chosen"]]) or 0) - top) < 1e-3
            known += x["prior"] is not None
            prior += x["prior"] == x["chosen"]
            explored += bool(x.get("explored"))
            played = x["options"][x["chosen"]]
            kinds["attack" if played["attack"] is not None else "block" if played["block"] is not None else played["kind"]] += 1
            steps[("own " if x["own"] else "their ") + x["step"]] += 1
            # (Of all decisions, every one as likely.)
            if len(kept) < most:
                kept.append(x)
            elif most and drawn.randrange(decisions) < most:
                kept[drawn.randrange(most)] = x
    for (_, _, _), (deck, won) in seats.items():
        decks[deck].append(won)
    games = len({(p, g) for p, g, _ in seats})
    print(f"{games:,} games, {decisions:,} decisions ({decisions / max(1, games):.0f} a game), {options / max(1, decisions):.1f} options each; {size / 1024 / max(1, games):.0f} KB a game ({letters / 1024 / max(1, games):.0f} unpacked)")
    print("  options: " + ", ".join(f"{k if k < 12 else '12+'}: {v / decisions:.0%}" for k, v in sorted(spread.items())))
    print(f"  played: the best by its mean {best / max(1, decisions):.1%}; the simple bot's choice, where it is known ({known / max(1, decisions):.0%}), {prior / max(1, known):.1%}; explored {explored / max(1, decisions):.1%}")
    print("  what: " + ", ".join(f"{k} {v / decisions:.1%}" for k, v in kinds.most_common()))
    print("  when: " + ", ".join(f"{k} {v / decisions:.1%}" for k, v in steps.most_common()))
    print("  won by deck: " + "; ".join(f"{k} {sum(v) / len(v):.0%} of {len(v)}" for k, v in sorted(decks.items(), key=lambda x: -sum(x[1]) / len(x[1]))))
    if twice := sum(len(v) > 1 for v in dealt.values()):
        print(f"  WARNING: {twice:,} deals are in more than one run (seeds too near each other): the same decks and cards")
    print(f"  broken: {sum(broken.values())}" + "".join(f"; {k}: {v}" for k, v in broken.most_common()))
    for x in kept:
        show(x)


if __name__ == "__main__":
    main()

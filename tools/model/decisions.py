"""decisions.py OUT_FOLDER GAMES.jsonl[.gz] [more, or folders ...] [workers=4]: recorded decisions (a line of JSON each, as the engine's PolicyInput has them)
as flat arrays that a trainer maps into memory: each decision's cards, stack and options lie one after the other, with where each decision's begin.
decisions.py OUT_FOLDER positions=DATA.npz: the positions prepare.py made (no options, no step) in the same form, for learning who wins.
The rows (all small integers):
  cards    name, zone, mine, tapped, creature, power, toughness, damage, counters, loyalty, new, face down, doors, attached to, attacking, blocks (a place, -1 none)
  stack    name, mine, spell            stacklinks  which of the stack, the target's place
  options  kind, name, source, ability + 1, mode + 1, says how to attack, says how to block
  links    which option, role (0 target, 1 attacker, 2 blocker and attacker), place, second place
A place is a card's among the decision's cards; -1 the player, -2 the opponent, -3 anything else."""
import glob
import gzip
import json
import os
import sys
import zipfile
import zlib
from collections import deque
from concurrent.futures import ProcessPoolExecutor

import numpy as np

MOST, STACK = 96, 8
ZONE = {"B": 0, "H": 1, "G": 2, "X": 3}
KIND = {k: i for i, k in enumerate(("pass", "land", "cast", "activate", "unlock", "other"))}
STEP = {k: i for i, k in enumerate(("Untap", "Upkeep", "Draw", "Main1", "BeginCombat", "DeclareAttackers", "DeclareBlockers", "CombatDamage", "EndCombat", "Main2", "End", "Cleanup"))}
UNKNOWN_STEP = 12
SEARCHED = {"Main1", "BeginCombat", "DeclareAttackers", "DeclareBlockers", "Main2", "End"}
WIDTHS = {"cards": 16, "stack": 3, "stacklinks": 2, "options": 7, "links": 4}
# Per decision: head = deal (two games, the players swapped: they stay together), number, player, turn, step, own turn (2 unknown), chosen (by the search: -1 where it was varied on purpose), prior (-1 unknown); per option: value = the share won where
# it was played to the end (a study; else unknown), playouts or rollouts, what the hand-made evaluation
# made of it after the next turn, what the learned one did, both one turn later, and both right after the
# option is carried out (of strong playouts: the same words after strong turns).
small = lambda v, most=8: min(max(int(v), -1), most - 2) + 1


def source_of(option, cards):
    """The place of the card played: as recorded, or (older recordings) the first of the name where such a card would be."""
    if option.get("source") is not None:
        return option["source"]
    zones = {"activate": "BHGX", "unlock": "B", "other": "B"}.get(option["kind"], "HGXB")
    found = [(zones.index(c[1]), i) for i, c in enumerate(cards) if c[0] == option["card"] and c[2] and c[1] in zones]
    return min(found)[1] if found else -1


def read(x, name):
    """One recorded decision as rows; name(card) gives a card's number."""
    cards = []
    for c in x["cards"][:MOST]:
        v = [name(c[0]), ZONE[c[1]], int(c[2])] + [int(q) for q in c[3:]]
        cards.append(v + [0] * (13 - len(v)) + [-1] * (len(v) < 14) + [0, -1])
    for attacker, blockers in x.get("combat") or []:
        if 0 <= attacker < len(cards):
            cards[attacker][14] = 1
        for b in blockers:
            if 0 <= b < len(cards):
                cards[b][15] = attacker
    stack, stacklinks = [], []
    items = x.get("onstack") or [[s, 1, "spell", []] for s in x.get("stack") or []]
    for n, (card, mine, what, targets) in enumerate(items[-STACK:]):
        stack.append([name(card), int(mine), int(what == "spell")])
        stacklinks += [[n, t] for t in targets]
    options, links, value, study = [], [], [], x.get("source_kind") in ("study", "short", "strong", "strongend")
    for n, o in enumerate(x.get("options") or []):
        if o.get("playouts"):
            # (Strong playouts are kept one by one: here their means, the hand-made judge's and the two learned ones' (c80 and p96) together, after one turn and after two; the end where it came sooner.
            # Weighed 1 and 2, `judge=1,2,0,0`, they are the mean of the three. Nothing is made of a turn that wasn't played.)
            word = lambda *ks: [e["won"] if e[k] is None else e[k] for e in o["playouts"] for k in ks if e[k] is not None or e["won"] is not None] if all(k in e for e in o["playouts"] for k in ks) else []
            ends = [e["won"] for e in o["playouts"] if e.get("won") is not None] if x["source_kind"] == "strongend" else []
            o = o | {key: float(np.mean(v)) if v else None for key, v in (("leaf", word("hand1")), ("value", word("c801", "p961")), ("leaf2", word("hand")), ("value2", word("c80", "p96")), ("mean", ends))}
        attack, block = o.get("attack"), o.get("block")
        options.append([KIND.get(o["kind"], 5), name(o["card"]) if o["card"] else 0, source_of(o, x["cards"]), small(-1 if o.get("ability") is None else o["ability"]), small(-1 if o.get("mode") is None else o["mode"]), int(attack is not None), int(block is not None)])
        links += [[n, 0, t, -9] for t in o.get("targets") or []] + [[n, 1, t, -9] for t in attack or []] + [[n, 2, a, b] for a, b in block or []]
        mean = np.nan if o.get("mean") is None else o["mean"]
        value.append([mean, o.get("n") or 0, np.nan if o.get("leaf") is None else o["leaf"], *(np.nan if o.get(k) is None else o[k] for k in ("value", "leaf2", "value2", "leaf0", "value0"))] if study else [np.nan, o.get("n") or 0, mean] + [np.nan] * 5)
    return cards, stack, stacklinks, options, links, value


def step_of(x):
    """The step and whose turn, as numbers. A step with nothing on the stack where no search is ever made (a turn's beginning, where a rollout
    ends) is unknown, as in the positions of quick games: a model would have no idea of it."""
    if x["step"] not in SEARCHED and not (x.get("onstack") or x.get("stack")):
        return [UNKNOWN_STEP, 2]
    return [STEP.get(x["step"], UNKNOWN_STEP), int(x["own"])]


def deal(game):
    """Games 2n and 2n + 1 are one deal played from both sides."""
    seed, _, n = str(game).rpartition("-")
    return f"{seed}-{int(n) // 2}" if n.isdigit() else str(game)


def held(game):
    """Kept back for the look at what was learned (BOT-MODEL.md): a fifth of the deals, the same ones whatever run they come from (a deal is drawn from seed + number)."""
    seed, _, n = str(game).rpartition("-")
    return (int(seed) + int(n) // 2) % 5 == 3


def chunk(lines):
    names, rows = {}, {k: [] for k in WIDTHS}
    ends, head, feats, won, value, games = {k: [] for k in WIDTHS}, [], [], [], [], []
    name = lambda n: names.setdefault(n, len(names) + 1)
    for line in lines:
        x = json.loads(line)
        if "options" not in x or x.get("won") is None or x.get("source_kind", "").startswith("strong") and held(x["game"]):
            continue
        cards, stack, stacklinks, options, links, val = read(x, name)
        for k, r in zip(("cards", "stack", "stacklinks", "options", "links"), (cards, stack, stacklinks, options, links)):
            rows[k] += r
            ends[k].append(len(r))
        value += val
        games.append(deal(x["game"]))
        head.append([0, x.get("d", 0), x["player"], x["turn"], *step_of(x), -1 if x.get("chosen") is None or x.get("explored") else x["chosen"], -1 if x.get("prior") is None else x["prior"]])
        feats.append(x["features"] + x["rich"])
        won.append(x["won"])
    out = {k: np.array(rows[k], np.int16).reshape(-1, w) for k, w in WIDTHS.items()}
    return names, out, {k: np.array(v, np.int32) for k, v in ends.items()}, np.array(head, np.int32).reshape(-1, 8), np.array(feats, np.float32), np.array(won, np.float32), np.array(value, np.float32).reshape(-1, 8), games


def pieces(paths, size=1500):
    """The whole lines of the files, some at a time; one still being written (or cut off) counts as far as it goes."""
    lines = []
    for path in paths:
        with (gzip.open if path.endswith(".gz") else open)(path, "rb") as f:
            try:
                for line in f:
                    if line.endswith(b"\n") and line.strip():
                        lines.append(line)
                    if len(lines) >= size:
                        yield lines
                        lines = []
            except (EOFError, zlib.error):
                print(f"{path}: cut off at its end")
    if lines:
        yield lines


def in_turn(pool, jobs, ahead):
    """As pool.map, but reading no further ahead than that many jobs."""
    waiting = deque()
    for job in jobs:
        waiting.append(pool.submit(chunk, job))
        if len(waiting) >= ahead:
            yield waiting.popleft().result()
    while waiting:
        yield waiting.popleft().result()


class Writer:
    """Arrays that grow on disk, so that a hundred thousand games never lie in memory."""

    def __init__(self, folder):
        os.makedirs(folder, exist_ok=True)
        self.folder, self.files, self.shapes = folder, {}, {}

    def add(self, key, a):
        if key not in self.files:
            self.files[key], self.shapes[key] = open(os.path.join(self.folder, key + ".bin"), "wb"), [0, list(a.shape[1:]), a.dtype.str]
        a.tofile(self.files[key])
        self.shapes[key][0] += len(a)

    def close(self, **rest):
        for f in self.files.values():
            f.close()
        json.dump({"arrays": {k: [[n] + s, d] for k, (n, s, d) in self.shapes.items()}, **rest}, open(os.path.join(self.folder, "index.json"), "w", encoding="utf-8"), ensure_ascii=False)


def load(folder):
    index = json.load(open(os.path.join(folder, "index.json"), encoding="utf-8"))
    data = {k: np.memmap(os.path.join(folder, k + ".bin"), dtype=d, mode="r", shape=tuple(s)) if s[0] else np.zeros(s, d) for k, (s, d) in index["arrays"].items()}
    return data, index["names"]


def record(out, files, workers):
    paths = [p for f in files for p in (sorted(glob.glob(os.path.join(f, "**", "*.jsonl*"), recursive=True)) if os.path.isdir(f) else [f])]
    names, games, seen = [""], {}, 0
    at = {}
    w = Writer(out)
    begin = {k: 0 for k in WIDTHS}
    with ProcessPoolExecutor(workers) as pool:
        for part in in_turn(pool, pieces(paths), 2 * workers):
            own, rows, counts, head, feats, won, value, played = part
            look = np.zeros(len(own) + 1, np.int16)
            for n, i in own.items():
                if n not in at:
                    at[n] = len(names)
                    names.append(n)
                look[i] = at[n]
            for k in ("cards", "stack"):
                rows[k][:, 0] = look[rows[k][:, 0]]
            rows["options"][:, 1] = look[rows["options"][:, 1]]
            head[:, 0] = [games.setdefault(g, len(games)) for g in played]
            for k, r in rows.items():
                w.add(k, r)
                # Where each decision's rows begin; how many there are is said beside it.
                ends = begin[k] + np.cumsum(counts[k], dtype=np.int64)
                w.add(k + "_at", np.stack([ends - counts[k], counts[k]], 1))
                begin[k] += int(counts[k].sum())
            w.add("head", head), w.add("feats", feats.astype(np.float16)), w.add("won", won), w.add("value", value)
            seen += len(head)
    w.close(names=names, games=list(games))
    print(f"{seen:,} decisions of {len(games):,} deals (two games each), {begin['options']:,} options, {begin['cards'] / max(1, seen):.1f} cards each, {len(names) - 1} card names")


def positions(out, path):
    w, z = Writer(out), np.load(path)
    head, n0 = z["head"], 0
    feats, names = z["feats"], z["names"].tolist()
    with zipfile.ZipFile(path) as archive, archive.open("cards.npy") as f:
        np.lib.format.read_magic(f)
        shape, _, kind = np.lib.format.read_array_header_1_0(f)
        begin = 0
        while n0 < shape[0]:
            n = min(1 << 17, shape[0] - n0)
            dense = np.frombuffer(f.read(n * shape[1] * shape[2] * kind.itemsize), kind).reshape(n, *shape[1:])
            there = dense[:, :, 0] > 0
            rows, count = dense[there], there.sum(1)
            w.add("cards", np.concatenate([rows, np.zeros((len(rows), 1), np.int16), np.full((len(rows), 1), -1, np.int16)], 1).astype(np.int16))
            ends = begin + np.cumsum(count, dtype=np.int64)
            w.add("cards_at", np.stack([ends - count, count], 1).astype(np.int64))
            begin = int(ends[-1])
            for k in WIDTHS:
                if k != "cards":
                    w.add(k, np.zeros((0, WIDTHS[k]), np.int16)), w.add(k + "_at", np.zeros((n, 2), np.int64))
            h = head[n0:n0 + n]
            w.add("head", np.stack([h[:, 0], h[:, 1], h[:, 2], h[:, 1], np.full(n, UNKNOWN_STEP), np.full(n, 2), np.full(n, -1), np.full(n, -1)], 1).astype(np.int32))
            w.add("feats", feats[n0:n0 + n].astype(np.float16)), w.add("won", h[:, 3].astype(np.float32)), w.add("value", np.zeros((0, 3), np.float32))
            n0 += n
    w.close(names=names, games=[])
    print(f"{n0:,} positions, {begin / n0:.1f} cards each")


if __name__ == "__main__":
    opts = dict(a.split("=", 1) for a in sys.argv[2:] if "=" in a)
    if "positions" in opts:
        positions(sys.argv[1], opts["positions"])
    else:
        record(sys.argv[1], [a for a in sys.argv[2:] if "=" not in a], int(opts.get("workers", 4)))

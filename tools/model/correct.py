"""correct.py MODEL.pt OUT.pt DECISIONS.jsonl[.gz] [more …] [judge=hand] [luck=0.27] [few=] [look=] [choose=]: a policy put right by a few decisions of a better teacher (a strong player's playouts), where
teaching it anew would only make it remember them. DECISIONS: recorded lines (COMMON's form) whose options have `mean` and `n`, how often the better player won and of how many
playouts (luck=: how far one is off, beyond what a decision's plans share by being played on the same deals: 0.27 for games played to the end, as measured on 1,177 decisions); a line's `weight` counts it so often.
judge=NAME, or several joined by +: lines that keep each playout (`playouts`: the judges' words where it stopped, or who won) are taught by the mean of these judges' words, or by `won`; the luck
is then measured on them. A decision where the plans were not played on the same deals is left out.
What the network makes of an option stays as it is; learned are only how far its answer is to be believed (one number) and a small correction read off the same 128 numbers,
damped (ridge) as strongly as serves games it hasn't seen best. Both go into the network's last layer: OUT.pt is a policy like any other, and the engine needs nothing new.
Told, on games not learned from (a tenth of the games at a time): follows, gains, off for the policy as it is, only scaled, and corrected; few=100,300: the same from so many decisions.
look=1: the deals kept back (decisions.held) teach nothing here, and at the end the corrected policy is told beside the one it came from on them alone (look=only: OUT.pt is there already, however it was taught): points of the better player's word told, drawn by deal.
workers=4: how many processes read the decisions.
choose=1 (or only): the same on the two tenths of the other deals that policy.py doesn't learn from (the files in the order decisions.py was given them): there a correction is held against a whole
network taught on the same decisions, before either is looked at on the deals kept back."""
import gzip
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import torch

import decisions
import policy
from policyexport import one

HELD = (1e1, 1e2, 1e3, 1e4, 1e5, 1e6)


def judged(x, judges):
    """The options' means from the playouts kept one by one: what the judges said of each where it stopped, or the end where it came to that."""
    kept = [{e["deal"]: e for e in o.get("playouts") or []} for o in x["options"]]
    word = lambda e: e["won"] if e["won"] is not None and (judges == ["won"] or e.get(judges[0]) is None) else None if any(e.get(j) is None for j in judges) else sum(e[j] for j in judges) / len(judges)
    words = [{d: word(e) for d, e in k.items() if word(e) is not None} for k in kept]
    same = sorted(set.intersection(*map(set, words))) if words else []
    if len(same) < 2 or len(words) < 2:
        return False
    for o, w in zip(x["options"], words):
        o["words"] = [w[d] for d in same]
        o["mean"], o["n"] = float(np.mean(o["words"])), len(same)
    return True


READER = {}


def reader(path):
    """A process that reads decisions: the policy, and the numbers behind its answers."""
    torch.set_num_threads(1)
    net = policy.restore(path).eval()
    READER.update(net=net, seen=[])
    net.finish.register_forward_hook(lambda _, __, out: READER["seen"].append(out.detach().numpy().astype(float)))


def behind(line, ok):
    """What the policy makes of a decision's options, in shares of a game, and the numbers it reads that off."""
    READER["seen"].clear()
    says = np.array(one(READER["net"], line)[1])[ok] / 4
    return says, READER["seen"][0][ok]


def needed(x, line):
    """A decision's labels, and its line as it stands for the policy to read: a whole night's lines taken apart would fill the memory."""
    return {"line": line, "game": x["game"], "weight": x.get("weight", 1), "options": [{k: o[k] for k in ("mean", "n", "words") if k in o} for o in x["options"]]}


def told_apart(before, after, lines):
    """On decisions neither learned from: how many points of the labels' differences go with each policy's word, and the second's less the first's, drawn by deal."""
    nets = [policy.restore(p).eval() for p in (before, after)]
    _, game = np.unique([decisions.deal(x["game"]) for x in lines], return_inverse=True)
    count, sums, same = game.max() + 1, np.zeros((2, game.max() + 1, 3)), []
    for x, g in zip(lines, game):
        ok = [i for i, o in enumerate(x["options"]) if o.get("mean") is not None and o.get("n")]
        y, line = np.array([x["options"][i]["mean"] for i in ok], float), x["line"]
        y, words = y - y.mean(), [np.array(one(net, line)[1])[ok] / 4 for net in nets]
        words = [w - w.mean() for w in words]
        same.append([x.get("weight", 1) * v for v in (words[0] @ words[1], words[0] @ words[0], words[1] @ words[1])])
        for s, w in zip(sums, words):
            s[g] += x.get("weight", 1) * np.array([w @ y, w @ w, len(ok) - 1])
    f = lambda s: 100 * s[..., 0] / np.sqrt(np.maximum(1e-12, s[..., 1] * s[..., 2]))
    drawn = np.random.default_rng(1).integers(0, count, (2000, count))
    a, b = (f(s[drawn].sum(1)) for s in sums)
    p, same = [f(s.sum(0)) for s in sums], np.sum(same, 0)
    r = lambda v: "%.2f to %.2f" % tuple(np.percentile(v, [2.5, 97.5]))
    print(f"on {len(lines):,} decisions of {count} deals apart; points told: before {p[0]:.2f} ({r(a)}), after {p[1]:.2f} ({r(b)}); more {p[1] - p[0]:+.2f} ({r(b - a)}); alike {same[0] / np.sqrt(same[1] * same[2]):.2f}")


def main():
    paths = [a for a in sys.argv[3:] if "=" not in a]
    opts = dict(a.split("=", 1) for a in sys.argv[3:] if "=" in a)
    luck, judges = float(opts.get("luck", 0.27)), [j for j in opts.get("judge", "").split("+") if j]
    net = policy.restore(sys.argv[1]).eval()
    parts, games, lines, look, choose, apart, deals = [], [], [], opts.get("look", "0") != "0", opts.get("choose", "0") != "0", [], {}
    for path in paths:
        with (gzip.open if path.endswith(".gz") else open)(path, "rt", encoding="utf-8") as f:
            for line in f:
                x = json.loads(line)
                back = (look or choose) and decisions.held(x["game"])
                # (The tenth a deal is in, as policy.folds has it.)
                tenth = 0 if back or not choose else deals.setdefault(decisions.deal(x["game"]), len(deals)) * 2654435761 % 2**32 % 10
                if back or tenth >= 8:
                    if back == look and (not judges or judged(x, judges)):
                        apart.append(needed(x, line))
                    continue
                if judges and not judged(x, judges):
                    continue
                lines.append(needed(x, line))
    if "only" in (opts.get("look"), opts.get("choose")):
        return told_apart(sys.argv[1], sys.argv[2], apart)
    if judges:
        tables = [np.array([o["words"] for o in x["options"]]) for x in lines]
        over = [t - t.mean(0) - t.mean(1)[:, None] + t.mean() for t in tables]
        luck = float(np.sqrt(sum((a**2).sum() for a in over) / max(1, sum((a.shape[0] - 1) * (a.shape[1] - 1) for a in over))))
        print(f"taught by {'+'.join(judges)}: the luck of one playout {luck:.3f}")
    asked = [(x, [i for i, o in enumerate(x["options"]) if o.get("mean") is not None and o.get("n")]) for x in lines]
    asked = [(x, ok) for x, ok in asked if len(ok) >= 2]
    with ProcessPoolExecutor(int(opts.get("workers", 4)), initializer=reader, initargs=(sys.argv[1],)) as pool:
        for (x, ok), (says, numbers) in zip(asked, pool.map(behind, (x["line"] for x, _ in asked), (ok for _, ok in asked), chunksize=100)):
            n, mean = np.array([x["options"][i]["n"] for i in ok], float), np.array([x["options"][i]["mean"] for i in ok], float)
            w = n / n.sum()
            about = lambda v: v - (w[:, None] * v).sum(0) if v.ndim == 2 else v - w @ v
            # (Each decision counts by how sure its label is, beside how far plans differ at all: 7 points.)
            sure = x.get("weight", 1) / (0.07**2 + luck**2 / n.mean())
            parts.append((about(says), about(numbers) / 4, about(mean), luck**2 * (1 / n).sum() * (1 - 1 / len(n)), sure * 0.07**2))
            games.append(decisions.deal(x["game"]))
    _, game = np.unique(games, return_inverse=True)
    count, wide = game.max() + 1, parts[0][1].shape[1]
    # What each deal's decisions add to the sums a ridge is solved from: the answer first, then the numbers behind it.
    X = [np.concatenate([a[:, None], y], 1) for a, y, *_ in parts]
    A, b, c = np.zeros((count, wide + 1, wide + 1)), np.zeros((count, wide + 1)), np.zeros(count)
    for g, x, (_, _, t, _, s) in zip(game, X, parts):
        A[g] += s * x.T @ x
        b[g] += s * x.T @ t
        c[g] += s * t @ t

    def solve(which, held):
        """The answer's scale is free; the correction is held back."""
        return np.linalg.solve(A[which].sum(0) + np.diag(np.r_[1e-9, np.full(wide, held / 1e4)]), b[which].sum(0))

    def scale(which):
        return np.r_[b[which, 0].sum() / max(1e-12, A[which, 0, 0].sum()), np.zeros(wide)]

    def missed(which, w):
        return w @ A[which].sum(0) @ w - 2 * w @ b[which].sum(0) + c[which].sum()

    def learned(which, seed=0):
        """The holding back that serves games it hasn't seen best, among the deals given."""
        fold = np.random.default_rng(seed).permutation(count) % 5
        held = [sum(missed(which[fold[which] == f], solve(which[fold[which] != f], h)) for f in range(5)) for h in HELD]
        plain = sum(missed(which[fold[which] == f], scale(which[fold[which] != f])) for f in range(5))
        return (None, scale(which)) if plain <= min(held) else (HELD[int(np.argmin(held))], solve(which, HELD[int(np.argmin(held))]))

    everything, rng = np.arange(count), np.random.default_rng(1)
    print(f"{len(parts):,} decisions of {count} games, {np.mean([len(p[0]) for p in parts]):.1f} options each")
    tenth, order = rng.permutation(count) % 10, rng.permutation(count)
    enough = np.cumsum(np.bincount(game, minlength=count)[order])
    drawn = np.array([np.bincount(rng.integers(0, count, count), minlength=count) for _ in range(500)])[:, game].astype(float)

    def told(name, ws):
        rows = np.array([[s @ t, s @ s, t @ t - l, 100 * t[s >= s.max() - 1e-9].mean(), (s - t) @ (s - t) - l, len(t) - 1] for s, (_, _, t, l, _) in ((x @ ws[g], part) for x, g, part in zip(X, game, parts))])
        f = lambda w: np.stack([w @ rows[:, 0] / np.sqrt(np.maximum(1e-12, (w @ rows[:, 1]) * (w @ rows[:, 2]))), w @ rows[:, 3] / w.sum(-1), 100 * np.sqrt(np.maximum(0, w @ rows[:, 4] / (w @ rows[:, 5])))], -1)
        a, (lo, hi) = f(np.ones(len(rows))), np.percentile(f(drawn), [2.5, 97.5], 0)
        print(f"  {name:<34} follows {a[0]:.2f} ({lo[0]:.2f} to {hi[0]:.2f})  gains {a[1]:.2f} ({lo[1]:.2f} to {hi[1]:.2f})  off {a[2]:.1f} ({lo[2]:.1f} to {hi[2]:.1f})", flush=True)

    told("as it is", [np.r_[1.0, np.zeros(wide)]] * count)
    sizes = [int(k) for k in opts.get("few", "").split(",") if k and int(k) < 0.9 * len(parts)] + [len(parts)]
    for size in sizes:
        some = np.sort(order[: np.searchsorted(enough, size) + 1]) if size < len(parts) else everything
        pairs = [(scale(w), learned(w)[1]) for w in (some[tenth[some] != t] for t in range(10))]
        told(f"scaled, from {size:,}", [pairs[t][0] for t in tenth])
        told(f"corrected, from {size:,}", [pairs[t][1] for t in tenth])
    held, w = learned(everything)
    print(f"for {sys.argv[2]}: the answer times {w[0]:.2f}, " + ("no correction" if held is None else f"corrected (damped by {held:g})"))
    state = net.state_dict()
    state["worth.weight"] = w[0] * state["worth.weight"] + torch.from_numpy(w[1:]).float()[None]
    for k in ("worth.bias", "guess.weight", "guess.bias", "straight.weight"):
        if k in state:
            state[k] = w[0] * state[k]
    policy.save(net, sys.argv[2])
    torch.save(torch.load(sys.argv[2], weights_only=False) | {"state": state}, sys.argv[2])
    if look or choose:
        told_apart(sys.argv[1], sys.argv[2], apart)


if __name__ == "__main__":
    main()

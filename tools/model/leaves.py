"""leaves.py cache OUT_FOLDER FILE.jsonl[.gz] [more ...]: the positions after the next turn of studied decisions as a folder of decisions.py, with groups.npy beside it:
for each playout its decision, deal, plan, game, who won it, what the hand-made evaluation said, whether it was over by then, and whether its game is for the test (0),
for stopping (1) or to learn from (2). FILE: a study (studied.py) or a recording's leaves (a line for each playout).
leaves.py test LEAVES_FOLDER MODEL.pt [...]: as studied.py, on the games kept out (a third; all=1: all games, for models that
learned from none of them), alone and half and half with the hand-made evaluation; then each against the first= of them (1, 2, … as printed)."""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np


def cache(folder, files):
    import gzip
    import zlib
    import decisions
    os.makedirs(folder, exist_ok=True)
    groups, path = [], os.path.join(folder, "leaves.jsonl")
    number, last, games = -1, None, {}
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        def put(x, deal, plan, game, won, hand, over, fold):
            groups.append((number, deal, plan, game, won, hand, over, fold))
            if not over:
                x["features"][21] = 0
                f.write(json.dumps({"game": str(game), "d": number, "player": 0, "turn": x["turn"], "step": x.get("step", "Untap"), "own": x.get("own", True), "options": [], "won": won}
                                   | {k: x[k] for k in ("features", "rich", "cards", "combat", "onstack") if k in x}) + "\n")
        for file in files:
            with (gzip.open if file.endswith(".gz") else open)(file, "rt", encoding="utf-8") as lines:
                try:
                    for line in lines:
                        if not line.endswith("\n"):
                            break
                        b = json.loads(line)
                        if "playouts" in b:
                            number += 1
                            game = b["study"] % 500_000  # (the seeds of a game's two players lie that far apart)
                            fold = 0 if game % 3 == 0 else 1 if game // 3 % 6 == 0 else 2
                            for p, plan in enumerate(b["playouts"]):
                                for d, y in enumerate(plan):
                                    won, over = 0.5 if y["won"] is None else y["won"], y["cards"] is None
                                    put({"turn": b["turn"] + 2} | y, d, p, game, won, won if over else y["at"][1], over, fold)
                        elif b["won"] is not None:  # (Rollouts that weren't played on tell nothing about who wins.)
                            if (b["game"], b["d"]) != last:
                                number, last = number + 1, (b["game"], b["d"])
                            game = games.setdefault(decisions.deal(b["game"]), len(games))
                            over = bool(b.get("over"))
                            put(b, b["deal"] * 3 + b.get("after", 1), b["plan"], game, b["won"], b["won"] if over else b.get("hand", np.nan), over, min(game * 2654435761 % 2**32 % 20, 2))
                except (EOFError, zlib.error):
                    print(f"{file}: cut off at its end")
    decisions.record(folder, [path], 4)
    os.remove(path)
    np.save(os.path.join(folder, "groups.npy"), np.array(groups, np.float32 if number < 1 << 24 else np.float64))
    print(f"{number + 1:,} decisions, {len(groups):,} playouts, {len(set(g[3] for g in groups)):,} games")


class Leaves:
    """The playouts of a folder (a recording's positions at different times count as different deals: plans are compared at the same time only); `row`: where each one's position is (-1: the game was over by then)."""

    def __init__(self, folder):
        g = np.load(os.path.join(folder, "groups.npy"))
        self.decision, self.deal, self.plan, self.game = (g[:, k].astype(int) for k in range(4))
        self.won, self.hand, over = g[:, 4].astype(float), g[:, 5].astype(float), g[:, 6] > 0
        self.row = np.where(over, -1, np.cumsum(~over) - 1)
        self.kept, self.fold = g[:, 7] == 0, g[:, 7]
        self.begin = np.r_[0, np.flatnonzero(np.diff(self.decision)) + 1]
        self.count = np.diff(np.r_[self.begin, len(g)])


def judge(net, data):
    import torch
    import policy
    return 1 / (1 + np.exp(-policy.answers(net, data, torch.arange(len(data)))[0]))


def tables(leaves, value):
    """For each decision kept for the test, plans by deals."""
    out = []
    for d in np.unique(leaves.decision[leaves.kept]):
        r = np.arange(leaves.begin[d], leaves.begin[d] + leaves.count[d])
        t = np.zeros((leaves.plan[r].max() + 1, leaves.deal[r].max() + 1))
        t[leaves.plan[r], leaves.deal[r]] = value[r]
        out.append(t)
    return out


def measure(own, won, splits=20):
    """For each decision: what follows and off are made of (judged on half the deals, held against the other), and the gain of its choice."""
    rng, r = np.random.default_rng(1), np.zeros((len(won), 5))
    for n, (j, w) in enumerate(zip(own, won)):
        for _ in range(splits):
            o = rng.permutation(w.shape[1])
            a, b = o[: len(o) // 2], o[len(o) // 2:]
            sa, sb, wa, wb = (v - v.mean() for v in (j[:, a].mean(1), j[:, b].mean(1), w[:, a].mean(1), w[:, b].mean(1)))
            r[n, :4] += np.array([(sa @ wb + sb @ wa) / 2, sa @ sb, wa @ wb, wb[sa >= sa.max() - 1e-9].mean()]) / splits
        r[n, 4] = len(w) - 1
    return r


def follows(r):
    c = r.sum(0)
    return c[0] / np.sqrt(max(c[1], 1e-12) * max(c[2], 1e-12))


def off(r):
    c = r.sum(0)
    return 100 * np.sqrt(max(0, c[1] - 2 * c[0] + c[2]) / c[4])


def test(leaves, judged, against=1):
    """judged: a name and the values of every playout. The differences to the first are drawn on the same games."""
    won = tables(leaves, leaves.won)
    game = np.array([leaves.game[leaves.begin[d]] for d in np.unique(leaves.decision[leaves.kept])])
    _, g = np.unique(game, return_inverse=True)
    members, rng = [np.flatnonzero(g == k) for k in range(g.max() + 1)], np.random.default_rng(2)
    picks = [np.concatenate([members[k] for k in rng.integers(0, len(members), len(members))]) for _ in range(500)]
    low = lambda v: "%.2f - %.2f" % tuple(np.percentile(v, [2.5, 97.5]))
    print(f"the test: {len(won)} decisions of {len(members)} games, 24 deals a plan; no opinion at all is {off(measure([np.zeros_like(w) for w in won], won, 2)):.1f} points off")
    print(f"{'':<40}{'follows':>8}{'95%':>15}{'off':>7}{'95%':>14}{'gains':>7}{'95%':>14}{f'against line {against}: gains':>30}{'off':>7}", flush=True)
    first = measure(tables(leaves, judged[against - 1][1]), won)
    for name, value in judged:
        r = measure(tables(leaves, value), won)
        more = [100 * (r[p, 3] - first[p, 3]).mean() for p in picks]
        print(f"{name:<40}{follows(r):>8.2f}{low([follows(r[p]) for p in picks]):>15}{off(r):>7.2f}{low([off(r[p]) for p in picks]):>14}{100 * r[:, 3].mean():>7.2f}{low([100 * r[p, 3].mean() for p in picks]):>14}{100 * (r[:, 3] - first[:, 3]).mean():>14.2f} ({low(more)}){off(r) - off(first):>7.2f} ({low([off(r[p]) - off(first[p]) for p in picks])})", flush=True)


def judged_by(leaves, net, data):
    value = leaves.won.copy()
    there = leaves.row >= 0
    value[there] = judge(net, data)[leaves.row[there]]
    return value


def main():
    what, rest = sys.argv[1], [a for a in sys.argv[2:] if "=" not in a]
    opts = dict(a.split("=", 1) for a in sys.argv[2:] if "=" in a)
    if what == "cache":
        cache(rest[0], rest[1:])
    else:
        import policy
        from policynet import Data
        leaves = Leaves(rest[0])
        if "all" in opts:
            leaves.kept[:] = True
        judged = [("the hand-made evaluation", leaves.hand)]
        for path in rest[1:]:
            if path.endswith(".npy"):  # another judge's word on each playout
                value = np.load(path)
            else:
                net = policy.restore(path).eval().to(policy.dev)
                value = judged_by(leaves, net, Data(rest[0], policy.dev, net.names))
            name = os.path.basename(path)
            judged += [(name, value), (name + ", half with hand-made", (value + leaves.hand) / 2)]
        test(leaves, judged, int(opts.get("first", 1)))


if __name__ == "__main__":
    main()

"""leaves.py cache OUT_FOLDER FILE.jsonl[.gz] [more ...]: the positions after the next turn of studied decisions as a folder of decisions.py, with groups.npy beside it:
for each playout its decision, deal, plan, game, who won it, what the hand-made evaluation said, whether it was over by then, and whether its game is for the test (0),
for stopping (1) or to learn from (2). FILE: a study (studied.py) or a recording's leaves (a line for each playout).
leaves.py train MODEL.pt OUT.pt LEAVES_FOLDER rehearse=POSITIONS_FOLDER [epochs=4] [rate=2e-4] [near=1] [even=0.3] [keep=1]: the head that says who wins learns to tell
apart the positions a search compares: the plans of one decision on one deal, their difference in the outcome (near), beside who won (even)
and the quick games it knows (keep). mix=0.5: it learns what to add to the hand-made evaluation when half the word is its own.
leaves.py test LEAVES_FOLDER MODEL.pt [...]: as studied.py, on the games kept out (a third; all=1: all games, for models that
learned from none of them), alone and half and half with the hand-made evaluation; then each against the first= of them (1, 2, … as printed)."""
import json
import os
import sys
import time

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
                        else:
                            if (b["game"], b["d"]) != last:
                                number, last = number + 1, (b["game"], b["d"])
                            game = games.setdefault(decisions.deal(b["game"]), len(games))
                            over = bool(b.get("over"))
                            put(b, b["deal"], b["plan"], game, b["won"], b["won"] if over else b.get("hand", np.nan), over, min(game * 2654435761 % 2**32 % 20, 2))
                except (EOFError, zlib.error):
                    print(f"{file}: cut off at its end")
    decisions.record(folder, [path], 4)
    os.remove(path)
    np.save(os.path.join(folder, "groups.npy"), np.array(groups, np.float32 if number < 1 << 24 else np.float64))
    print(f"{number + 1:,} decisions, {len(groups):,} playouts, {len(set(g[3] for g in groups)):,} games")


class Leaves:
    """The playouts of a folder; `row`: where each one's position is (-1: the game was over by then)."""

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


def train(source, out, folder, opts):
    import torch
    import torch.nn.functional as F
    import policy
    from policynet import Data
    num = lambda k, d: type(d)(opts.get(k, d))
    dev = policy.dev
    torch.manual_seed(num("seed", 1))
    net = policy.restore(source).to(dev)
    data, leaves = Data(folder, dev, net.names, "cpu"), Leaves(folder)
    data.rows, data.at, data.on = {k: v.to(dev) for k, v in data.rows.items()}, {k: v.to(dev) for k, v in data.at.items()}, dev
    old = Data(opts["rehearse"], dev, net.names)
    known = (policy.folds(old) < 8).nonzero()[:, 0]
    fold = leaves.fold[leaves.begin]
    learn, stop = np.flatnonzero((fold == 2) & (leaves.count > 1)), np.flatnonzero((fold == 1) & (leaves.count > 1))
    stop = stop[:: max(1, len(stop) // num("stop", 4000))]
    won, hand, row = (torch.from_numpy(x).to(dev) for x in (leaves.won.astype(np.float32), leaves.hand.astype(np.float32), leaves.row))
    mix, near, even, keep = num("mix", 1.0), num("near", 1.0), num("even", 0.3), num("keep", 1.0)

    def loss(ds):
        """Both losses on a deal or more of some decisions: every plan of a deal drawn."""
        r = np.repeat(leaves.begin[ds] - np.r_[0, np.cumsum(leaves.count[ds])[:-1]], leaves.count[ds]) + np.arange(leaves.count[ds].sum())
        which = np.repeat(np.arange(len(ds)), leaves.count[ds])
        # (With many deals, some of them: a decision has little more to say in one step.)
        most = int(leaves.deal[r].max()) + 1
        chosen = np.random.rand(len(ds), most).argsort(1) < num("deals", 12)
        r = r[chosen[which, leaves.deal[r]]]
        _, group = np.unique(leaves.decision[r] * 1000 + leaves.deal[r], return_inverse=True)
        r, group = torch.from_numpy(r).to(dev), torch.from_numpy(group).to(dev)
        there = row[r] >= 0
        with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
            wins = net(data.batch(row[r][there].cpu()), options=False)[0].float()
        value = won[r].clone()
        value[there] = mix * torch.sigmoid(wins) + (1 - mix) * hand[r][there]
        size = torch.zeros(int(group.max()) + 1, device=dev).index_add(0, group, torch.ones_like(value))
        mean = lambda v: (torch.zeros_like(size).index_add(0, group, v) / size)[group]
        gap = (value - mean(value)) - (won[r] - mean(won[r]))
        return (gap**2).sum() / (size - 1).clamp(min=0).sum().clamp(min=1), F.binary_cross_entropy_with_logits(wins, won[r][there])

    opt = torch.optim.AdamW(net.parameters(), lr=num("rate", 2e-4), weight_decay=0.02)
    size, epochs = num("decisions", 24), num("epochs", 4)
    steps = epochs * (len(learn) // size + 1) * num("times", 1)
    plan = torch.optim.lr_scheduler.OneCycleLR(opt, num("rate", 2e-4), total_steps=steps + 1, pct_start=0.1)
    best, kept_state, began = 9e9, None, time.time()
    for step in range(steps + 1):
        if step % (steps // (2 * epochs)) == 0:
            net.eval()
            np.random.seed(0)
            with torch.no_grad():
                held = np.mean([[float(v) for v in loss(stop[i:i + size])] for _ in range(num("again", 1)) for i in range(0, len(stop), size)], 0)
                with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
                    q = [old.batch(b) for b in (policy.folds(old) == 8).nonzero()[:20480, 0].split(4096)]
                    known_loss = np.mean([float(F.binary_cross_entropy_with_logits(net(b)[0].float(), b["won"])) for b in q])
            print(f"  step {step}: differences {held[0]:.5f}, who wins {held[1]:.4f}, quick games {known_loss:.4f}, {time.time() - began:.0f} s", flush=True)
            if held[0] < best:
                best, kept_state = held[0], {k: v.detach().clone() for k, v in net.state_dict().items()}
            net.train()
            np.random.seed(step + 1)
        gap, who = loss(np.random.choice(learn, size, replace=False))
        with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
            q = old.batch(known[torch.randint(len(known), (1024,))])
            again = F.binary_cross_entropy_with_logits(net(q)[0].float(), q["won"])
        opt.zero_grad(set_to_none=True)
        (near * 10 * gap + even * who + keep * again).backward()
        torch.nn.utils.clip_grad_norm_(net.parameters(), 1.0)
        opt.step(), plan.step()
    net.load_state_dict(kept_state)
    policy.save(net, out)


def main():
    what, rest = sys.argv[1], [a for a in sys.argv[2:] if "=" not in a]
    opts = dict(a.split("=", 1) for a in sys.argv[2:] if "=" in a)
    if what == "cache":
        cache(rest[0], rest[1:])
    elif what == "train":
        train(*rest, opts)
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

"""policy.py OUT.pt [from=MODEL.pt] [quick=POSITIONS_FOLDER] [games=FOLDER[,more]] [leaves=FOLDER[,more]] [steps=N or epochs=3] [rate=1e-3]
          [width=128] [layers=3] [across=1] [joint=0] [words=0] [blunt=0] [deaf=0] [facts=FACTS.json] [drop=0.1] [batch=1024] [gbatch=] [seed=1] [share=1] [blur=0] [tests=1]
The learned player (policynet.py), from any of three kinds of games at once, a batch of each in every step:
  quick   positions of many quick games (decisions.py … positions=): who wins
  games   recorded decisions (decisions.py): which option is better, and a little of who wins. A searched game's means are what the hand-made evaluation
          thinks after the next turn (exact, but it is off itself); a study's are games played to the end (true, but one playout is mostly luck).
          The first teach a guess, the second what to add to it.
  leaves  positions a rollout ends in (leaves.py cache): who wins, by the differences between the plans of a decision on the same deal
Several games folders are one: gbatch= decisions a step of them all together (batch= when not given), each its share. The weights of the losses: quick=1 is qw, games pw (options, as judged), pe (options, as played to the end: mostly luck, so little) and vw (who wins), leaves nw (differences) and ew (who wins). keep=last keeps the last weights, not the best (to see how far it can fit). An epoch is one pass over
the largest of games and leaves (or of quick alone). A part of each kind's games stops the training, another is the test (share= learns from so
large a part of the games only, the test staying the same).
judge= weighs what a recording holds of each option: the hand-made and the learned judge after the next turn, and both one turn later (in thirds: all but the first). All numbers with 95% intervals over deals."""
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import torch
import torch.nn.functional as F

import decisions
from policynet import Data, PolicyNet, centered

dev = "cuda" if torch.cuda.is_available() else "cpu"
# How far one rollout is off, and how far the options of a decision truly differ (standard deviations, chance of winning; measured on the studied decisions).
JUDGED, MIXED, ENDED = (0.045, 0.067), (0.073, 0.061), (0.273, 0.082)


def folds(data):
    """0 to 7 to learn from, 8 to stop by, 9 the test: by deal."""
    return (data.head[:, 0].long() * 2654435761 % 2**32) % 10


def part_of(numbers, share):
    """A part of the games, whichever they are."""
    return (numbers.long() * 1640531527 % 2**32) % 10000 < share * 10000


def labels(mean, n, owner, count, noise, spread):
    """The options' means about their decision's, and what each one's word weighs (1: no luck in it). The luck stays in: a model that sees many
    such decisions averages it out itself, and a mean pulled towards nothing for its luck would teach it to say too little."""
    known = ~mean.isnan() & (n > 0)
    trust = known / (1 + noise**2 / spread**2 / n.clamp(min=1))
    return centered(mean.nan_to_num(0.5), owner, count, trust), trust, known


def differ(worth, mean, n, owner, count, noise, spread):
    """How far the model's differences are off, squared, in points (of chance times ten), per decision that says anything."""
    aim, trust, _ = labels(mean, n, owner, count, noise, spread)
    says = torch.zeros(count, device=dev).index_add(0, owner, trust)
    gap = centered(worth, owner, count, trust) / 4 - aim
    return 100 * (gap**2 * trust).sum() / says.sum().clamp(min=1e-6) * 3


def order(worth, mean, n, owner, count, heat=0.05):
    """The means as a choice, softly, and how far the model's is from it."""
    known = ~mean.isnan() & (n > 0)
    low = lambda v: torch.where(known, v, -1e4)
    top = lambda v: v - torch.zeros(count, device=dev).scatter_reduce(0, owner, v, "amax", include_self=False)[owner]
    total = lambda v: torch.zeros(count, device=dev).index_add(0, owner, v)
    want = top(low(mean.nan_to_num(0) / heat)).exp()
    want = want / total(want)[owner].clamp(min=1e-9)
    says = top(low(worth / 4 / heat))
    says = says - total(says.exp())[owner].clamp(min=1e-9).log()
    has = torch.zeros(count, device=dev).index_add(0, owner, known.float()) > 1
    return (want * (want.clamp(min=1e-9).log() - says)).sum() / has.sum().clamp(min=1)


class Quick:
    def __init__(self, data, opts, what="quick"):
        fold = folds(data)
        self.data, self.what, self.weights = data, what, [float(opts.get("qw", 1))]
        self.learn, self.stop, self.test = ((fold < 8).nonzero()[:, 0], (fold == 8).nonzero()[:, 0], (fold == 9).nonzero()[:, 0])
        self.stop = self.stop[torch.randperm(len(self.stop), generator=torch.Generator().manual_seed(0))[:60000]]
        self.learn = self.learn[part_of(data.head[self.learn, 0], float(opts.get("share", 1)) if what != "quick" else 1)]
        self.batch, self.left = int(opts.get("batch", 1024)), []

    def __len__(self):
        return (len(self.learn) + self.batch - 1) // self.batch

    def next(self):
        if not self.left:
            self.left = list(self.learn[torch.randperm(len(self.learn))].split(self.batch))
        return self.left.pop()

    def held(self):
        return self.stop.split(2048)

    def losses(self, net, rows):
        b = self.data.batch(rows)
        return [F.binary_cross_entropy_with_logits(net(b, options=False)[0].float(), b["won"])]


class Games(Quick):
    def __init__(self, data, opts):
        super().__init__(data, opts, "games")
        v = data.rows["value"]
        self.luck = JUDGED
        if v.shape[1] == 6:
            # The judges' words (hand-made and learned, after the next turn and one turn later) as one, where a recording has all that are asked for.
            weight = torch.tensor([float(w) for w in opts.get("judge", "0,1,1,1").split(",")], device=v.device)
            use = weight > 0
            mixed = (v[:, 2:][:, use] * weight[use]).sum(1) / weight[use].sum()
            if not mixed.isnan().all():
                self.luck = MIXED
            data.rows["value"] = torch.stack([v[:, 0], v[:, 1], torch.where(mixed.isnan(), v[:, 2], mixed)], 1)
        blur = float(opts.get("blur", 0))
        if blur > 0:
            # (As if each option had been judged on fewer deals: more luck in the labels it learns from, the same each time; those it is tested by stay as they are.)
            learns = torch.zeros(len(data), dtype=torch.bool)
            learns[self.learn] = True
            count = data.at["options"][:, 1].cpu()
            of = torch.repeat_interleave(torch.arange(len(data)), count)
            assert (data.at["options"][:, 0].cpu() == torch.cumsum(count, 0) - count).all()
            data.rows["value"][:, 2] += (blur * torch.randn(len(of), generator=torch.Generator().manual_seed(int(opts.get("seed", 1)))) * learns[of]).to(data.rows["value"])
        self.weights = [float(opts.get("vw", 0.2)), float(opts.get("pw", 1)), float(opts.get("pw", 1)), float(opts.get("pe", 0.1))]

    def losses(self, net, rows):
        b = self.data.batch(rows)
        wins, worth, guess = net(b)
        ended, n, judged = b["value"].unbind(1)
        count, owner = len(rows), b["owner"]
        worth, guess = worth.float(), guess.float()
        return [F.binary_cross_entropy_with_logits(wins.float(), b["won"]), differ(guess, judged, n, owner, count, *self.luck), order(guess, judged, n, owner, count), differ(worth, ended, n, owner, count, *ENDED)]


class Leaf:
    what = "leaves"

    def __init__(self, folder, names, opts):
        from leaves import Leaves
        self.data, self.leaves = Data(folder, dev, names, opts.get("rows", dev)), Leaves(folder)
        l = self.leaves
        fold = l.fold[l.begin]
        self.learn, self.stop = np.flatnonzero((fold == 2) & (l.count > 1)), np.flatnonzero((fold == 1) & (l.count > 1))
        self.learn = self.learn[part_of(torch.from_numpy(l.game[l.begin[self.learn]]), float(opts.get("share", 1))).numpy()]
        self.won, self.hand, self.row = (torch.from_numpy(x).to(dev) for x in (l.won.astype(np.float32), l.hand.astype(np.float32), l.row))
        self.most, self.left = int(opts.get("deals", 12)), []
        self.size = max(4, int(opts.get("batch", 1024)) // max(1, int(np.minimum(l.count, 3 * self.most).mean())))
        self.stop = self.stop[:: max(1, len(self.stop) // 6000)]
        self.weights = [10 * float(opts.get("nw", 1)), float(opts.get("ew", 0.3))]

    def __len__(self):
        return (len(self.learn) + self.size - 1) // self.size

    def next(self):
        if not self.left:
            self.left = np.array_split(np.random.permutation(self.learn), len(self))
        return self.left.pop()

    def held(self):
        return np.array_split(self.stop, len(self.stop) // self.size + 1)

    def losses(self, net, ds):
        l = self.leaves
        count = l.count[ds]
        r = np.repeat(l.begin[ds] - np.r_[0, np.cumsum(count)[:-1]], count) + np.arange(count.sum())
        if l.deal[r].max() >= self.most:
            # With many deals, some of them: a decision has little more to say in one step.
            chosen = np.random.default_rng(int(ds[0])).random((len(ds), int(l.deal[r].max()) + 1)).argsort(1).argsort(1) < self.most if not net.training else np.random.rand(len(ds), int(l.deal[r].max()) + 1).argsort(1).argsort(1) < self.most
            r = r[chosen[np.repeat(np.arange(len(ds)), count), l.deal[r]]]
        _, group = np.unique(l.decision[r].astype(np.int64) * 1000 + l.deal[r], return_inverse=True)
        r, group = torch.from_numpy(r).to(dev), torch.from_numpy(group).to(dev)
        there = self.row[r] >= 0
        wins = net(self.data.batch(self.row[r][there].cpu()), options=False)[0].float()
        won, value = self.won[r], self.won[r].clone()
        value[there] = torch.sigmoid(wins)
        size = torch.zeros(int(group.max()) + 1, device=dev).index_add(0, group, torch.ones_like(value))
        mean = lambda v: (torch.zeros_like(size).index_add(0, group, v) / size)[group]
        gap = (value - mean(value)) - (won - mean(won))
        return [(gap**2).sum() / (size - 1).clamp(min=0).sum().clamp(min=1), F.binary_cross_entropy_with_logits(wins, won[there])]


def fit(net, sources, steps, rate, opts, out):
    """The learning's state goes to OUT.state every save= minutes (2), and when a file OUT.stop appears, which ends the run; the same command goes on from there, on any machine."""
    opt = torch.optim.AdamW(net.parameters(), lr=rate, weight_decay=float(opts.get("decay", 0.02)))
    plan = torch.optim.lr_scheduler.OneCycleLR(opt, rate, total_steps=steps + 1, pct_start=0.1)
    amp = lambda: torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda")
    best, kept, began, every, first = 9e9, None, time.time(), max(1, steps // int(opts.get("looks", 6))), 0
    file, saved = out + ".state", time.time()
    if os.path.exists(out + ".stop"):  # (one meant for a run that had ended by then)
        os.remove(out + ".stop")
    if os.path.exists(file):
        x = torch.load(file, map_location=dev, weights_only=False)
        if x["steps"] != steps:
            raise SystemExit(f"{file} is of a run of {x['steps']} steps: delete it to begin anew")
        net.load_state_dict(x["net"]), opt.load_state_dict(x["opt"]), plan.load_state_dict(x["plan"])
        best, kept, first, began = x["best"], x["kept"], x["step"], began - x["seconds"]
        # (The order of the games is drawn anew: another order than the one run through so far.)
        torch.manual_seed(first), np.random.seed(first)
        net.train()
        print(f"  goes on from step {first}", flush=True)
    for step in range(first, steps + 1):
        stop = os.path.exists(out + ".stop")
        if step > first and (stop or time.time() - saved > 60 * float(opts.get("save", 2))):
            torch.save({"steps": steps, "step": step, "net": net.state_dict(), "opt": opt.state_dict(), "plan": plan.state_dict(), "best": best, "kept": kept, "seconds": time.time() - began}, file + ".new")
            os.replace(file + ".new", file)
            saved = time.time()
            if stop:
                os.remove(out + ".stop")
                raise SystemExit(f"  stopped at step {step}; the same command goes on")
        if step % every == 0:
            net.eval()
            told, score = [], 0
            with torch.no_grad(), amp():
                for s in sources:
                    held = [(len(r), [float(v) for v in s.losses(net, r)]) for r in s.held()]
                    means = [sum(n * v[k] for n, v in held) / sum(n for n, _ in held) for k in range(len(s.weights))]
                    score += sum(w * m for w, m in zip(s.weights, means))
                    told.append(s.what + " " + " ".join(f"{m:.4f}" for m in means))
                    if s.what == "games":  # (the same few of those it learns from, to see how far it only remembers)
                        some = s.learn[:: max(1, len(s.learn) // 6000)]
                        seen = [(len(q), [float(v) for v in s.losses(net, q)]) for q in some.split(2048)]
                        told[-1] += " (learned " + " ".join(f"{sum(n * v[k] for n, v in seen) / len(some):.4f}" for k in range(1, 3)) + ")"
            print(f"  step {step:>6}: {score:.4f} = {'; '.join(told)}   {time.time() - began:.0f} s", flush=True)
            if score < best or opts.get("keep") == "last":
                best, kept = score, {k: t.detach().clone() for k, t in net.state_dict().items()}
            net.train()
        opt.zero_grad(set_to_none=True)
        for s in sources:
            with amp():
                loss = sum(w * l for w, l in zip(s.weights, s.losses(net, s.next())))
            loss.backward()
        torch.nn.utils.clip_grad_norm_(net.parameters(), 1.0)
        opt.step(), plan.step()
    if float(opts.get("tests", 1)):
        net.eval()
        print("as it stood at the last step:")
        tell(net, sources)
    net.load_state_dict(kept)
    net.eval()


@torch.no_grad()
def answers(net, data, rows, size=2048):
    """Who wins; and for every option its worth, the guess in it, what is known of it and whose it is."""
    net.eval()
    wins, options, k = [], [], 0
    for r in rows.split(size):
        with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
            b = data.batch(r)
            w, o, g = net(b)
        wins.append(w.float())
        if o is not None:
            options.append(torch.cat([o.float()[:, None], g.float()[:, None], b["value"], b["owner"][:, None] + k], 1).double())
        k += len(r)
    return torch.cat(wins).cpu().numpy(), torch.cat(options).cpu().numpy() if options else None


def band(per, games, times=400):
    """The mean and its 95% interval, whole deals drawn again. per: a number for each decision."""
    _, g = np.unique(games, return_inverse=True)
    total, count = np.bincount(g, per), np.bincount(g)
    pick = np.random.default_rng(1).integers(0, len(total), (times, len(total)))
    each = total[pick].sum(1) / count[pick].sum(1)
    return total.sum() / count.sum(), np.percentile(each, 2.5), np.percentile(each, 97.5)


def report_value(name, wins, won, games):
    loss, right = np.logaddexp(0, wins) - wins * won, np.where(wins == 0, 0.5, ((wins > 0) == (won > 0.5)))
    print(f"{name:<40}{'log loss %.4f (%.4f - %.4f)' % band(loss, games):>36}{'%.1f%% right (%.1f - %.1f)' % tuple(100 * x for x in band(right.astype(float), games)):>30}", flush=True)


def report_policy(name, score, mean, owner, games, off=""):
    """What the choice by `score` keeps of the recorded means: points of win chance over an option picked at random; ties share."""
    count, known = len(games), ~np.isnan(mean)
    s = np.where(known, score, -np.inf)
    top = np.full(count, -np.inf)
    np.maximum.at(top, owner, s)
    best, m = (s >= top[owner] - 1e-9) & known, np.nan_to_num(mean)
    total = lambda w: np.bincount(owner, w, count)
    gain = total(best * m) / np.maximum(1, total(best)) - total(m * known) / np.maximum(1, total(known))
    print(f"{name:<40}{'%.2f (%.2f - %.2f)' % tuple(100 * x for x in band(gain, games)):>24}{off}", flush=True)


def report(net, source, test=None):
    data, test = source.data, source.test if test is None else test
    wins, options = answers(net, data, test)
    head = data.head[test].numpy()
    report_value(f"who wins ({source.what})", wins, data.won[test].numpy(), head[:, 0])
    if options is None:
        return
    worth, guess, ended, n, judged, owner = options.T
    owner = owner.astype(np.int64)
    first = np.cumsum(np.bincount(owner, minlength=len(test))) - np.bincount(owner, minlength=len(test))
    place = np.arange(len(owner)) - first[owner]
    t = lambda x: torch.from_numpy(x)
    for what, says, mean, (noise, spread) in (("as judged after a turn or two", guess, judged, getattr(source, "luck", JUDGED)), ("played to the end", worth, ended, ENDED)):
        if np.isnan(mean).all():
            continue
        aim, trust, known = labels(t(mean), t(n), t(owner), len(test), noise, spread)
        free = max(1, int(known.sum()) - len(np.unique(owner[known.numpy()])))
        miss = lambda s: float(((centered(t(s), t(owner), len(test), known.double()) / 4 - centered(t(mean).nan_to_num(0.5), t(owner), len(test), known.double())) ** 2 * known).sum() / free)
        luck = float((noise**2 / t(n).clamp(min=1) * known).sum() / known.sum())
        off = lambda s: 100 * max(0, miss(s) - luck) ** 0.5
        print(f"the choice, {what}: points over a random option, and points off an option (luck taken out; no opinion {off(np.zeros_like(says)):.1f})")
        report_policy("  the model", says, mean, owner, head[:, 0], f"   {off(says):.1f} off")
        report_policy("  the best mean (its own luck in it)", mean, mean, owner, head[:, 0])
        if (head[:, 6] >= 0).any():
            report_policy("  the choice made (its own luck in it)", (place == head[owner, 6]).astype(float), mean, owner, head[:, 0])
        told = head[:, 7] >= 0
        if told.any():
            report_policy(f"  the simple bot's ({told.mean():.0%} known)", (place == head[owner, 7]).astype(float), mean, owner, head[:, 0])


def save(net, path):
    torch.save({"names": net.names, "shape": net.shape, "state": {k: v.cpu() for k, v in net.state_dict().items()}}, path)


def restore(path):
    x = torch.load(path, map_location="cpu", weights_only=False)
    net = PolicyNet(x["names"], x["state"]["mean"], x["state"]["std"], **x["shape"])
    # (Models from before the guess had an option's worth in one.)
    if "guess.weight" not in x["state"]:
        x["state"] |= {"guess.weight": x["state"]["worth.weight"] / net.trust, "guess.bias": x["state"]["worth.bias"] / net.trust}
        x["state"] |= {k: torch.zeros_like(x["state"][k]) for k in ("worth.weight", "worth.bias")}
    net.load_state_dict(x["state"])
    return net


def tell(net, sources):
    for s in sources:
        if s.what != "leaves":  # (leaves.py test)
            report(net, s)
        if s.what == "games":
            # (The same on what it learned from: alike and poor means the network is too small or doesn't see enough, better there means too few games.)
            print("on decisions it learned from:")
            report(net, s, s.learn[torch.randperm(len(s.learn), generator=torch.Generator().manual_seed(0))[:20000]])


def main():
    out, opts = sys.argv[1], dict(a.split("=", 1) for a in sys.argv[2:])
    num = lambda k, d: type(d)(opts.get(k, d))
    torch.manual_seed(num("seed", 1)), np.random.seed(num("seed", 1))
    folders = {k: [f for f in opts.get(k, "").split(",") if f] for k in ("quick", "games", "leaves")}
    facts = json.load(open(opts["facts"], encoding="utf-8")) if "facts" in opts else None
    names = [""]
    for f in sum(folders.values(), []):
        known = set(names)
        names += [n for n in decisions.load(f)[1] if n and n not in known]
    if "from" in opts:
        net = restore(opts["from"])
        # Cards the old model had no vector of get one, the unknown card's to begin with.
        known = set(net.names)
        new = [n for n in names if n and n not in known]
        if new:
            grown = PolicyNet(net.names + new, net.mean, net.std, **net.shape)
            state = net.state_dict()
            state["card.weight"] = torch.cat([state["card.weight"], state["card.weight"][:1].expand(len(new), -1)])
            if "facts" in state:
                state["facts"] = torch.cat([state["facts"], state["facts"][:1].expand(len(new), -1)])
            grown.load_state_dict(state)
            net = grown
        names = net.names
        more = {k: num(k, 0) for k in ("joint", "words") if num(k, 0) and not net.shape.get(k)} | ({"facts": len(facts["facts"])} if facts and not net.shape.get("facts") else {})
        if more:
            grown = PolicyNet(net.names, net.mean, net.std, **net.shape | more)
            grown.load_state_dict(net.state_dict(), strict=False)
            net = grown
    else:
        first = Data(sum(folders.values(), [])[0], dev, names, "cpu")
        some = first.rows["feats"][torch.randperm(len(first))[:200000]].float()
        net = PolicyNet(names, some.mean(0), some.std(0).clamp_min(1e-2), num("width", 128), num("layers", 3), num("across", 1), num("drop", 0.1), joint=num("joint", 0), words=num("words", 0), facts=len(facts["facts"]) if facts else 0)
    if facts:
        net.facts.copy_(torch.tensor([facts["cards"].get(n) or [0.0] * len(facts["facts"]) for n in net.names]))
    if "drop" in opts:
        for m in net.modules():
            if hasattr(m, "drop"):
                m.drop = num("drop", 0.1)
    net.blunt, net.deaf = num("blunt", 0.0), num("deaf", 0.0)
    net.to(dev)
    place = opts.get("rows", dev)
    sources = [Quick(Data(f, dev, names, place), opts) for f in folders["quick"]] + [Games(Data(f, dev, names, place), opts) for f in folders["games"]] + [Leaf(f, names, opts) for f in folders["leaves"]]
    # Several recordings are learned from as one: each has the part of the batch and of the weights that its size is of them all.
    recorded = [s for s in sources if s.what == "games"]
    for s in recorded if len(recorded) > 1 else []:
        part = len(s.learn) / sum(len(r.learn) for r in recorded)
        s.batch, s.weights = max(8, round(num("gbatch", s.batch) * part)), [w * part for w in s.weights]
    asked = [s for s in sources if s.what != "quick"] or sources
    steps = num("steps", 0) or int(num("epochs", 3.0) * max(len(s) for s in asked))
    print(f"{sum(p.numel() for p in net.parameters()):,} weights, {len(names) - 1} cards known; {steps:,} steps; to learn from: {', '.join(f'{len(s.learn):,} {s.what}' for s in sources)}", flush=True)
    fit(net, sources, steps, num("rate", 1e-3), opts, out)
    save(net, out)
    if os.path.exists(out + ".state"):
        os.remove(out + ".state")
    if num("tests", 1):
        print("as it stood at its best:")
        tell(net, sources)


if __name__ == "__main__":
    main()

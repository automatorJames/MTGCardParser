"""policy.py OUT.pt [pretrain=POSITIONS_FOLDER] [data=GAMES_FOLDER[,more]] [from=MODEL.pt] [width=128] [layers=3] [across=1] [epochs=4] [prepochs=3] [batch=1024]
          [rate=5e-4] [prerate=1e-3] [loss=both|soft|diff] [heat=0.05] [noise=0.045] [spread=0.067] [rehearse=POSITIONS_FOLDER] [seed=1] [deals=N] [value=1] [policy=1]
The learned player (policynet.py) from folders made by decisions.py: first who wins from the positions of many quick games, then who wins and
which option is better from recorded searches. A tenth of the games stops the training, another tenth is the test; beside the model stand the
fallback's choice, the two decks alone and the summary numbers. All numbers with 95% intervals over deals.
noise and spread: how far one rollout is off, and how far options truly differ (measured on the studied decisions: a rollout judged after the
next turn 0.045 and 0.067, one played to the end 0.273 and 0.082). rehearse: the quick games' positions go on being learned from beside the
recorded games, of which there are too few for who wins to be learned from them alone.
deals=N learns from so many deals only (the test stays the same), to see what more games are worth; value= and policy= weigh the two losses."""
import math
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


def folds(data):
    """0 to 7 to learn from, 8 to stop by, 9 the test: by game."""
    return (data.head[:, 0].long() * 2654435761 % 2**32) % 10


def targets(value, owner, count, noise, spread):
    """What the means say of the options' differences, shrunk for the luck in few rollouts, and what each option's word weighs (1: no luck in it)."""
    mean, n = value[:, 0].nan_to_num(0.5), value[:, 1]
    known = (~value[:, 0].isnan()) & (n > 0)
    trust = known / (1 + noise**2 / spread**2 / n.clamp(min=1))
    return centered(mean, owner, count, trust) * trust, trust, known


def losses(net, b, opts):
    wins, worth = net(b)
    out = F.binary_cross_entropy_with_logits(wins.float(), b["won"])
    if worth is None:
        return out, 0.0
    count = len(b["won"])
    worth, owner = worth.float(), b["owner"]
    aim, trust, known = targets(b["value"], owner, count, float(opts.get("noise", 0.045)), float(opts.get("spread", 0.067)))
    kind, policy = opts.get("loss", "both"), 0
    if kind in ("both", "diff"):
        # Differences within a decision, in points of win chance: 4 is the slope that turns log-odds near even into chances.
        gap = centered(worth, owner, count, trust) / 4 - aim
        policy = policy + 100 * (gap**2 * trust).sum() / count
    if kind in ("both", "soft"):
        heat = float(opts.get("heat", 0.05))
        logits = torch.where(known, worth / 4 / heat, -1e4)
        want = torch.where(known, aim / heat, -1e4)
        soft = lambda v: v - torch.zeros(count, device=v.device).scatter_reduce(0, owner, v, "amax", include_self=False)[owner]
        total = lambda v: torch.zeros(count, device=v.device).index_add(0, owner, v)
        p = soft(want).exp()
        p = p / total(p)[owner].clamp(min=1e-9)
        l = soft(logits)
        l = l - total(l.exp())[owner].clamp(min=1e-9).log()
        policy = policy + (p * (p.clamp(min=1e-9).log() - l)).sum() / count
    return out, policy


@torch.no_grad()
def answers(net, data, rows, size=2048):
    net.eval()
    wins, worth, value, owner, k = [], [], [], [], 0
    for r in rows.split(size):
        with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
            b = data.batch(r)
            w, o = net(b)
        wins.append(w.float())
        if o is not None:
            worth.append(o.float()), value.append(b["value"]), owner.append(b["owner"] + k)
        k += len(r)
    cat = lambda x: torch.cat(x).cpu().numpy() if x else np.zeros(0)
    return cat(wins), cat(worth), cat(value), cat(owner)


def band(per_game, games, times=400):
    """The mean and its 95% interval, whole games drawn again. per_game: a number for each decision."""
    _, g = np.unique(games, return_inverse=True)
    total, count = np.bincount(g, per_game), np.bincount(g)
    pick = np.random.default_rng(1).integers(0, len(total), (times, len(total)))
    each = total[pick].sum(1) / count[pick].sum(1)
    return total.sum() / count.sum(), np.percentile(each, 2.5), np.percentile(each, 97.5)


def sure(wins, won):
    return np.logaddexp(0, wins) - wins * won, np.where(wins == 0, 0.5, ((wins > 0) == (won > 0.5)))


def report_value(name, wins, won, games):
    loss, right = sure(wins, won)
    print(f"{name:<34}{'%.4f (%.4f - %.4f)' % band(loss, games):>28}{'%.1f%% (%.1f - %.1f)' % tuple(100 * x for x in band(right.astype(float), games)):>26}", flush=True)


def report_policy(name, score, value, owner, games, note=""):
    """What the choice by `score` keeps of the search's own means: points of win chance over an option picked at random; ties share."""
    mean, n = value[:, 0], value[:, 1]
    count = len(games)
    s = np.where(np.isnan(mean), -np.inf, score)
    top = np.full(count, -np.inf)
    np.maximum.at(top, owner, s)
    best = (s >= top[owner] - 1e-9) & ~np.isnan(mean)
    m = np.nan_to_num(mean)
    total = lambda w: np.bincount(owner, w, count)
    gain = total(best * m) / np.maximum(1, total(best)) - total(m * ~np.isnan(mean)) / np.maximum(1, total(~np.isnan(mean)))
    print(f"{name:<34}{'%.2f (%.2f - %.2f)' % tuple(100 * x for x in band(gain, games)):>28}{note}", flush=True)


def fit(net, data, train, stop, epochs, rate, batch, opts, what, again=None):
    began = time.time()
    opt = torch.optim.AdamW(net.parameters(), lr=rate, weight_decay=float(opts.get("decay", 0.02)))
    steps = max(1, epochs * math.ceil(len(train) / batch))
    plan = torch.optim.lr_scheduler.OneCycleLR(opt, rate, total_steps=steps, pct_start=0.1)
    weight, best, kept = float(opts.get("policy", 1)), 9e9, None
    for epoch in range(epochs):
        net.train()
        seen = []
        for r in train[torch.randperm(len(train))].split(batch):
            with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
                b = data.batch(r)
                v, p = losses(net, b, opts)
            opt.zero_grad(set_to_none=True)
            (float(opts.get("value", 1)) * v + weight * p).backward()
            if again is not None:
                old, rows = again
                with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
                    q = old.batch(rows[torch.randint(len(rows), (1024,))])
                    again_loss = F.binary_cross_entropy_with_logits(net(q)[0].float(), q["won"])
                again_loss.backward()
            torch.nn.utils.clip_grad_norm_(net.parameters(), 1.0)
            opt.step(), plan.step()
            seen.append(torch.stack([v.detach(), torch.as_tensor(p, device=dev).detach().float()]))
        net.eval()
        with torch.no_grad(), torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
            held = [(len(r), *losses(net, data.batch(r), opts)) for r in stop.split(2048)]
        total = sum(n for n, *_ in held)
        v, p = (sum(h[0] * float(h[i]) for h in held) / total for i in (1, 2))
        told = torch.stack(seen).mean(0).tolist()
        score = float(opts.get("value", 1)) * v + weight * p
        print(f"  {what} {epoch + 1}: learned from {told[0]:.4f} {told[1]:.4f}, kept back {v:.4f} {p:.4f}, {time.time() - began:.0f} s", flush=True)
        if score < best:
            best, kept = score, {k: t.detach().clone() for k, t in net.state_dict().items()}
    net.load_state_dict(kept)


def save(net, path, **more):
    torch.save({"names": net.names, "shape": net.shape, "state": {k: v.cpu() for k, v in net.state_dict().items()}, **more}, path)


def restore(path):
    x = torch.load(path, map_location="cpu", weights_only=False)
    net = PolicyNet(x["names"], x["state"]["mean"], x["state"]["std"], **x["shape"])
    net.load_state_dict(x["state"])
    return net


def main():
    out, opts = sys.argv[1], dict(a.split("=", 1) for a in sys.argv[2:])
    num = lambda k, d: type(d)(opts.get(k, d))
    torch.manual_seed(num("seed", 1))
    torch.backends.cuda.matmul.allow_tf32 = True
    early = opts.get("pretrain")
    folders = [f for f in opts.get("data", "").split(",") if f]
    names = [""]
    for f in ([early] if early else []) + folders:
        names += [n for n in decisions.load(f)[1] if n and n not in set(names)]
    if "from" in opts:
        net = restore(opts["from"])
        # Cards the old model had no vector of get one, from nothing.
        new = [n for n in names if n not in set(net.names)]
        if new:
            grown = PolicyNet(net.names + new, net.mean, net.std, **net.shape)
            state = net.state_dict()
            state["card.weight"] = torch.cat([state["card.weight"], state["card.weight"][:1].expand(len(new), -1)])
            grown.load_state_dict(state)
            net = grown
        names = net.names
    else:
        first = Data(early or folders[0], dev, names, "cpu")
        some = first.rows["feats"][torch.randperm(len(first))[:200000]].float()
        net = PolicyNet(names, some.mean(0), some.std(0).clamp_min(1e-2), num("width", 128), num("layers", 3), num("across", 1), num("drop", 0.1))
        del first
    net.to(dev)
    print(f"{sum(p.numel() for p in net.parameters()):,} weights, {len(names) - 1} cards known, {dev}", flush=True)
    place = opts.get("rows", dev)
    if early:
        data = Data(early, dev, names, place)
        fold = folds(data)
        part = lambda m: m.nonzero()[:, 0]
        fit(net, data, part(fold < 8), part(fold == 8)[:200000], num("prepochs", 3), num("prerate", 1e-3), num("batch", 1024), opts, "who wins, epoch")
        test = part(fold == 9)
        report_value("the model, on quick games", answers(net, data, test)[0], data.won[test].numpy(), data.head[test, 0].numpy())
        save(net, out)
        del data
        torch.cuda.empty_cache()
    again = None
    if "rehearse" in opts:
        old = Data(opts["rehearse"], dev, names, place)
        again = old, (folds(old) < 8).nonzero()[:, 0]
    for f in folders:
        data = Data(f, dev, names, place)
        fold = folds(data)
        part = lambda m: m.nonzero()[:, 0]
        train, stop, test = part(fold < 8), part(fold == 8), part(fold == 9)
        if "deals" in opts:
            few = data.head[train, 0].unique()
            train = train[torch.isin(data.head[train, 0], few[torch.randperm(len(few))[:int(opts["deals"])]])]
        print(f"{f}: {len(data):,} decisions, {len(train):,} to learn from ({len(data.head[train, 0].unique()):,} deals), {len(test):,} the test ({len(data.head[test, 0].unique()):,})", flush=True)
        fit(net, data, train, stop, num("epochs", 4), num("rate", 5e-4), num("batch", 1024), opts, "both, epoch", again)
        wins, worth, value, owner = answers(net, data, test)
        won, games, head = data.won[test].numpy(), data.head[test, 0].numpy(), data.head[test].numpy()
        print(f"{'who wins':<34}{'log loss':>28}{'right':>26}")
        report_value("the model", wins, won, games)
        baseline_numbers(data, train, test, won, games)
        first = np.cumsum(np.bincount(owner, minlength=len(test))) - np.bincount(owner, minlength=len(test))
        place_ = np.arange(len(owner)) - first[owner]
        print(f"{'the choice':<34}{'points over a random option, by the search':>28}")
        aim, trust, known = targets(*(torch.from_numpy(x) for x in (value, owner)), len(test), num("noise", 0.045), num("spread", 0.067))
        off = centered(torch.from_numpy(worth), torch.from_numpy(owner), len(test), trust) / 4 - aim
        free = max(1, int(known.sum()) - len(test))
        report_policy("the model", worth, value, owner, games, f"   {100 * float((off**2 * trust).sum() / free) ** 0.5:.1f} points off the (shrunk) means an option; no opinion: {100 * float((aim**2 * trust).sum() / free) ** 0.5:.1f}")
        report_policy("the search's best", value[:, 0], value, owner, games)
        report_policy("the search's choice", (place_ == head[owner, 6]).astype(float), value, owner, games)
        told = head[:, 7] >= 0
        if told.any():
            report_policy(f"the fallback's ({told.mean():.0%} known)", (place_ == head[owner, 7]).astype(float), value, owner, games)
        save(net, out)


def baseline_numbers(data, train, test, won, games):
    """The summary numbers alone, a small network."""
    x = data.rows["feats"]
    mean, std = x[train[:200000].to(data.on)].float().mean(0), x[train[:200000].to(data.on)].float().std(0).clamp_min(1e-2)
    get = lambda r: ((x[r.to(data.on)].float() - mean) / std).clamp(-8, 8).to(dev)
    net = torch.nn.Sequential(torch.nn.Linear(x.shape[1], 128), torch.nn.GELU(), torch.nn.Dropout(0.1), torch.nn.Linear(128, 1)).to(dev)
    opt = torch.optim.AdamW(net.parameters(), lr=1e-3, weight_decay=0.05)
    for _ in range(max(3, 2000 // max(1, len(train) // 1024))):
        for r in train[torch.randperm(len(train))].split(1024):
            loss = F.binary_cross_entropy_with_logits(net(get(r))[:, 0], data.won[r].to(dev))
            opt.zero_grad(), loss.backward(), opt.step()
    net.eval()
    with torch.no_grad():
        report_value("the summary numbers alone", torch.cat([net(get(r))[:, 0] for r in test.split(8192)]).cpu().numpy(), won, games)


if __name__ == "__main__":
    main()

"""policystudy.py ROOTS.jsonl STUDY.jsonl [more pairs ...] [MODEL.pt ...] [out=FOLDER]: the learned player on decisions whose plans were each played to the end 48 times
(see studied.py). ROOTS: the same decisions with the position they were made in, line for line. A third of the games is the test and no model may
learn from it; with out=, the other two thirds are written as games to learn from (the mean of 48 playouts for each option).
  follows  the correlation of the model's differences between plans with the true ones, luck taken out of the true ones
  gains    points of win chance over a plan picked at random"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

files = [a for a in sys.argv[1:] if a.endswith(".jsonl")]
models = [a for a in sys.argv[1:] if a.endswith(".pt")]
out = next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("out=")), None)

lines, tables = [], []
for roots, study in zip(files[::2], files[1::2]):
    with open(roots, encoding="utf-8") as f, open(study, encoding="utf-8") as g:
        for a, b in zip(f, g, strict=True):
            a, b = json.loads(a), json.loads(b)
            assert all(a[k] == b[k] for k in ("study", "turn", "step", "own", "plans", "searched")), "the two files hold other decisions"
            won = np.array([[0.5 if p["won"] is None else p["won"] for p in plan] for plan in b["playouts"]], float)
            hand = np.array([[w if p["at"][1] is None else p["at"][1] for p, w in zip(plan, row)] for plan, row in zip(b["playouts"], won)])
            means = {p: (m, n) for p, n, m in b["searched"]}
            x = {"v": 1, "game": str(a["study"]), "d": len(lines), "decks": ["", ""], "chosen": None, "teacher": "study", "won": round(float(won.mean()), 4)}
            x |= {k: a[k] for k in ("player", "turn", "step", "own", "stack", "onstack", "combat", "features", "rich", "cards")} | {"prior": a["prior"] if a["prior"] >= 0 else None}
            x["features"][21] = 0
            x["options"] = [o | {"text": t, "mean": round(float(m), 4), "n": won.shape[1]} for o, t, m in zip(a["options"], b["plans"], won.mean(1))]
            lines.append(x)
            # What the search itself made of each plan: its mean (those it dropped early on few rollouts).
            tables.append((won, hand, np.array([means.get(t, (np.nan, 0))[0] for t in b["plans"]], float)))
# (Seeds of one game's two players lie 500,000 apart.)
game = np.array([int(x["game"]) % 500_000 for x in lines])
test = np.flatnonzero(game % 3 == 0)
if out:
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "study.jsonl"), "w", encoding="utf-8", newline="\n") as f:
        f.writelines(json.dumps(lines[i], ensure_ascii=False) + "\n" for i in np.flatnonzero(game % 3 != 0))
print(f"{len(lines):,} decisions of {len(np.unique(game))} games; the test: {len(test)} decisions, {sum(len(lines[i]['options']) for i in test)} plans, {len(np.unique(game[test]))} games")

scores = {"the hand-made evaluation, 24 deals": [t[1] for t in tables], "the search (24 rollouts in all)": [t[2] for t in tables],
          "the fallback's choice, where known": [np.array([float(i == x["prior"]) for i in range(len(x["options"]))]) for x in lines]}
if models:
    import torch

    import policy
    from policyexport import one
    for path in models:
        net = policy.restore(path).eval()
        scores[os.path.basename(path)] = [np.array(one(net, json.dumps(x))[1]) for x in lines]


rng = np.random.default_rng(1)


def rows(score):
    r = np.zeros((len(test), 4))
    for n, i in enumerate(test):
        if score[i].ndim == 2:
            # Judged on the same deals: half of them for its word, the other half for the truth.
            won, own = tables[i][0], score[i]
            for _ in range(20):
                o = rng.permutation(won.shape[1])
                a, b = o[: len(o) // 2], o[len(o) // 2:]
                sa, sb, wa, wb = (v - v.mean() for v in (own[:, a].mean(1), own[:, b].mean(1), won[:, a].mean(1), won[:, b].mean(1)))
                r[n] += np.array([(sa @ wb + sb @ wa) / 2, sa @ sb, wa @ wb, wb[sa >= sa.max() - 1e-9].mean()]) / 20
            continue
        won, s = tables[i][0], np.where(np.isnan(score[i]), np.nanmin(score[i]) if not np.isnan(score[i]).all() else 0, score[i])
        w = won - won.mean(0)
        k, true = won.shape[1], w.mean(1)
        # Two different deals' differences multiplied: what is common to them is no luck.
        shared = ((w.sum(1) ** 2 - (w**2).sum(1)) / (k * (k - 1))).sum()
        best = s >= s.max() - 1e-9
        r[n] = (s - s.mean()) @ true, ((s - s.mean()) ** 2).sum(), shared, won[best].mean() - won.mean()
    return r


def follows(r):
    c = r.sum(0)
    return c[0] / np.sqrt(max(c[1], 1e-12) * max(c[2], 1e-12))


_, g = np.unique(game[test], return_inverse=True)
members = [np.flatnonzero(g == k) for k in range(g.max() + 1)]
picks = [np.concatenate([members[k] for k in rng.integers(0, len(members), len(members))]) for _ in range(500)]
low = lambda v: tuple(np.percentile(v, [2.5, 97.5]))
print(f"{'on the games kept out':<38}{'follows':>9}{'95%':>16}{'gains':>9}{'95%':>16}")
for name, score in scores.items():
    r = rows(score)
    if "fallback" in name:
        r = r[[lines[i]["prior"] is not None for i in test]]
        print(f"{name:<38}{'':>9}{'':>16}{100 * r[:, 3].mean():>9.2f}   ({len(r)} decisions)")
        continue
    print(f"{name:<38}{follows(r):>9.2f}{'%.2f - %.2f' % low([follows(r[p]) for p in picks]):>16}{100 * r[:, 3].mean():>9.2f}{'%.2f - %.2f' % low([100 * r[p, 3].mean() for p in picks]):>16}")
# The most there is to gain: the best plan by half the deals, on the other half.
top = []
for i in test:
    won = tables[i][0]
    for _ in range(10):
        o = rng.permutation(won.shape[1])
        a, b = won[:, o[: len(o) // 2]].mean(1), won[:, o[len(o) // 2:]].mean(1)
        top.append(b[a >= a.max() - 1e-9].mean() - b.mean())
print(f"{'the best of 24 playouts to the end':<38}{'':>25}{100 * np.mean(top):>9.2f}")

"""policystudy.py ROOTS.jsonl STUDY.jsonl [more pairs ...] [MODEL.pt ...] [out=FOLDER]: the learned player on decisions whose plans were each played to the end 48 times
(see studied.py). ROOTS: the same decisions with the position they were made in, line for line. A third of the games is the test and no model may
learn from it (all=1: all games, for models that saw none); with out=, the other two thirds are written as games to learn from (the mean of 48 playouts for each option).
  follows  the correlation of the model's differences between plans with the true ones, luck taken out of the true ones
  gains    points of win chance over a plan picked at random
  off      how far its differences are from the true ones, points of win chance a plan (standard deviation; luck taken out)
True here is how the simple bot plays on from a plan, on both sides, not how a good player would.
after=FOLDER (made when it isn't there): the models' judgment of who wins as well, on what each plan makes of the position (`after` in ROOTS: once it is
carried out, and as the next turn begins, on 8 deals): a choice with no rollout and no policy.
judge=MODEL.pt: whose word on the plan carried out (beside the hand-made one's) a policy hears that was taught with it (words=1), the mean of deals=8 deals.
dump=FILE: the decisions, their playouts and every score, pickled, for a closer look.
mix=NAME+NAME (as printed): their sum, weighed by the other games."""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np


def main():
    files = [a for a in sys.argv[1:] if a.endswith(".jsonl")]
    models = [a for a in sys.argv[1:] if a.endswith(".pt") and "=" not in a]
    after = next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("after=")), None)
    out = next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("out=")), None)

    lines, tables, positions, where, outcome, times, told = [], [], [], [], [], [], []
    for roots, study in zip(files[::2], files[1::2]):
        with open(roots, encoding="utf-8") as f, open(study, encoding="utf-8") as g:
            for a, b in zip(f, g, strict=True):
                a, b = json.loads(a), json.loads(b)
                assert all(a[k] == b[k] for k in ("study", "turn", "step", "own", "plans", "searched")), "the two files hold other decisions"
                won = np.array([[0.5 if p["won"] is None else p["won"] for p in plan] for plan in b["playouts"]], float)
                hand = np.array([[w if p["at"][1] is None else p["at"][1] for p, w in zip(plan, row)] for plan, row in zip(b["playouts"], won)])
                means = {p: (m, n) for p, n, m in b["searched"]}
                x = {"v": 1, "game": str(a["study"]), "d": len(lines), "decks": ["", ""], "chosen": None, "teacher": "study", "source_kind": "study", "won": round(float(won.mean()), 4)}
                x |= {k: a[k] for k in ("player", "turn", "step", "own", "stack", "onstack", "combat", "features", "rich", "cards")} | {"prior": a["prior"] if a["prior"] >= 0 else None}
                x["features"][21] = 0
                x["options"] = [o | {"text": t, "mean": round(float(m), 4), "n": won.shape[1], "leaf": round(float(h), 4)} for o, t, m, h in zip(a["options"], b["plans"], won.mean(1), hand.mean(1))]
                if after:
                    for p, plan in enumerate(a["after"]):
                        for d, y in enumerate(plan):
                            times += [y["ms"]] if "ms" in y else []
                            for k, when in enumerate(("first", "second")):
                                if y[when] is not None:
                                    where.append((len(lines), k, p, d))
                                    # (Which step it is differs from plan to plan: the head is asked as at a turn's beginning.)
                                    positions.append({"game": x["game"], "player": a["player"], "options": [], "won": 0.5} | y[when] | ({} if y[when]["onstack"] else {"step": "Untap"}))
                    told.append(b["playouts"][0][:8])
                    outcome.append([np.array([[0.5 if y["over"] is None else y["over"] for y in plan] for plan in a["after"]], float) for _ in range(2)])
                lines.append(x)
                # What the search itself made of each plan: its mean (those it dropped early on few rollouts).
                tables.append((won, hand, np.array([means.get(t, (np.nan, 0))[0] for t in b["plans"]], float)))
    # (Seeds of one game's two players lie 500,000 apart.)
    game = np.array([int(x["game"]) % 500_000 for x in lines])
    test = np.flatnonzero(game % 3 == 0) if "all=1" not in sys.argv else np.arange(len(lines))
    if out:
        os.makedirs(out, exist_ok=True)
        with open(os.path.join(out, "study.jsonl"), "w", encoding="utf-8", newline="\n") as f:
            f.writelines(json.dumps(lines[i], ensure_ascii=False) + "\n" for i in np.flatnonzero(game % 3 != 0))
    print(f"{len(lines):,} decisions of {len(np.unique(game))} games; the test: {len(test)} decisions, {sum(len(lines[i]['options']) for i in test)} plans, {len(np.unique(game[test]))} games")

    scores = {"the hand-made evaluation, 24 deals": [t[1] for t in tables], "the search (24 rollouts in all)": [t[2] for t in tables],
              "the fallback's choice, where known": [np.array([float(i == x["prior"]) for i in range(len(x["options"]))]) for x in lines]}
    if models:
        import torch

        import decisions
        import policy
        from policyexport import one
        from policynet import Data
        if after and not os.path.exists(os.path.join(after, "index.json")):
            os.makedirs(after, exist_ok=True)
            with open(os.path.join(after, "after.jsonl"), "w", encoding="utf-8", newline="\n") as f:
                f.writelines(json.dumps(x) + "\n" for x in positions)
            decisions.record(after, [os.path.join(after, "after.jsonl")], 2)
            os.remove(os.path.join(after, "after.jsonl"))
        deals = int(next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("deals=")), 8))
        judge = next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("judge=")), None)
        if after and judge:
            # What a policy that hears the judges is told (leaf0, value0). The hand-made judge is a weighted sum of the first summary numbers, read off its own words.
            x, y = zip(*((q["features"], q["at"][1]) for t in told for q in t if q["cards"] is not None and 0.01 < q["at"][1] < 0.99))
            weight = np.linalg.lstsq(np.array(x, float), np.log(np.array(y) / (1 - np.array(y))), rcond=None)[0]
            net = policy.restore(judge).eval().to(policy.dev)
            says = 1 / (1 + np.exp(-policy.answers(net, Data(after, policy.dev, net.names), torch.arange(len(positions)))[0]))
            words = [[o[0].copy(), o[0].copy()] for o in outcome]
            for (i, k, p, d), v, q in zip(where, says, positions, strict=True):
                if k == 0:
                    words[i][0][p, d], words[i][1][p, d] = 1 / (1 + np.exp(-(np.array(q["features"], float) @ weight))), v
            for x, w in zip(lines, words):
                for o, h, v in zip(x["options"], w[0][:, :deals].mean(1), w[1][:, :deals].mean(1), strict=True):
                    o["leaf0"], o["value0"] = float(h), float(v)
        for path in models:
            net = policy.restore(path).eval()
            name = os.path.basename(path)
            scores[name] = [np.array(one(net, json.dumps(x))[1]) / 4 for x in lines]
            if after:
                net.to(policy.dev)
                data = Data(after, policy.dev, net.names)
                says = 1 / (1 + np.exp(-policy.answers(net, data, torch.arange(len(data)))[0]))
                judged = [[t.copy() for t in o] for o in outcome]
                for (i, k, p, d), v in zip(where, says, strict=True):
                    judged[i][k][p, d] = v
                for k, when in enumerate(("carried out", "next turn")):
                    for deals in (1, 8):
                        scores[f"{name}, {when}, {deals} deal{'s' * (deals > 1)}"] = [j[k][:, :deals].mean(1) for j in judged]
    for mix in (a.split("=", 1)[1].split("+") for a in sys.argv[1:] if a.startswith("mix=")):
        # Each fifth of the games is judged with the weights that serve the other four best.
        parts = [np.array([v - v.mean() for v in [np.nan_to_num(scores[m][i]) for m in mix]]) for i in range(len(lines))]
        true, fold, told = [t[0].mean(1) - t[0].mean() for t in tables], game * 2654435761 % 2**32 % 5, []
        mixed = [None] * len(lines)
        for f in range(5):
            learn = [i for i in test if fold[i] != f]
            x, y = np.concatenate([parts[i] for i in learn], 1), np.concatenate([true[i] for i in learn])
            told.append(np.linalg.solve(x @ x.T, x @ y))
            for i in np.flatnonzero(fold == f):
                mixed[i] = told[-1] @ parts[i]
        scores[" + ".join(f"{w:.2f} {m}" for w, m in zip(np.mean(told, 0), mix))] = mixed
    if dump := next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("dump=")), None):
        import pickle
        with open(dump, "wb") as f:
            pickle.dump({"lines": lines, "tables": tables, "scores": scores, "game": game}, f)
    if times:
        ms = np.array(times)
        print(f"milliseconds a plan and deal: carried out {ms[:, 0].mean():.2f} (half under {np.median(ms[:, 0]):.2f}), to the next turn {ms[:, 1].mean():.2f} ({np.median(ms[:, 1]):.2f})")
    rng = np.random.default_rng(1)

    def rows(score):
        r = np.zeros((len(test), 5))
        r[:, 4] = [len(tables[i][0]) - 1 for i in test]
        for n, i in enumerate(test):
            if score[i].ndim == 2:
                # Judged on the same deals: half of them for its word, the other half for the truth.
                won, own = tables[i][0], score[i]
                for _ in range(20):
                    o = rng.permutation(won.shape[1])
                    a, b = o[: len(o) // 2], o[len(o) // 2:]
                    sa, sb, wa, wb = (v - v.mean() for v in (own[:, a].mean(1), own[:, b].mean(1), won[:, a].mean(1), won[:, b].mean(1)))
                    r[n, :4] += np.array([(sa @ wb + sb @ wa) / 2, sa @ sb, wa @ wb, wb[sa >= sa.max() - 1e-9].mean()]) / 20
                continue
            won, s = tables[i][0], np.where(np.isnan(score[i]), np.nanmin(score[i]) if not np.isnan(score[i]).all() else 0, score[i])
            w = won - won.mean(0)
            k, true = won.shape[1], w.mean(1)
            # Two different deals' differences multiplied: what is common to them is no luck.
            shared = ((w.sum(1) ** 2 - (w**2).sum(1)) / (k * (k - 1))).sum()
            best = s >= s.max() - 1e-9
            r[n, :4] = (s - s.mean()) @ true, ((s - s.mean()) ** 2).sum(), shared, won[best].mean() - won.mean()
        return r

    def off(r):
        c = r.sum(0)
        return 100 * np.sqrt(max(0, c[1] - 2 * c[0] + c[2]) / c[4])

    def follows(r):
        c = r.sum(0)
        return c[0] / np.sqrt(max(c[1], 1e-12) * max(c[2], 1e-12))

    _, g = np.unique(game[test], return_inverse=True)
    members = [np.flatnonzero(g == k) for k in range(g.max() + 1)]
    picks = [np.concatenate([members[k] for k in rng.integers(0, len(members), len(members))]) for _ in range(500)]
    low = lambda v: tuple(np.percentile(v, [2.5, 97.5]))
    print(f"{'on the games kept out':<38}{'follows':>9}{'95%':>16}{'gains':>9}{'95%':>16}{'off':>8}{'95%':>14}")
    for name, score in scores.items():
        r = rows(score)
        if "fallback" in name:
            r = r[[lines[i]["prior"] is not None for i in test]]
            print(f"{name:<38}{'':>9}{'':>16}{100 * r[:, 3].mean():>9.2f}   ({len(r)} decisions)")
            continue
        print(f"{name:<38}{follows(r):>9.2f}{'%.2f - %.2f' % low([follows(r[p]) for p in picks]):>16}{100 * r[:, 3].mean():>9.2f}{'%.2f - %.2f' % low([100 * r[p, 3].mean() for p in picks]):>16}{off(r):>8.1f}{'%.1f - %.1f' % low([off(r[p]) for p in picks]):>14}")
    print(f"{'no opinion at all':<38}{'':>50}{off(rows([np.zeros(len(t[0])) for t in tables])):>8.1f}")
    # The most there is to gain: the best plan by half the deals, on the other half.
    top = []
    for i in test:
        won = tables[i][0]
        for _ in range(10):
            o = rng.permutation(won.shape[1])
            a, b = won[:, o[: len(o) // 2]].mean(1), won[:, o[len(o) // 2:]].mean(1)
            top.append(b[a >= a.max() - 1e-9].mean() - b.mean())
    print(f"{'the best of 24 playouts to the end':<38}{'':>25}{100 * np.mean(top):>9.2f}")


if __name__ == "__main__":
    main()

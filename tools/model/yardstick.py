"""yardstick.py STUDY.pkl NAME …: how well policies choose on studied decisions (policystudy.py … dump=STUDY.pkl, made with after= and judge= so that those that hear
the judges have their words). NAME: a MODEL.pt, or search, the search's own 24 rollouts. For each: follows, gains and off (policystudy.py), with 95% intervals over games,
and how much more than the first named, on the same games; first on all decisions, then without the few (4%) whose plans truly differ most: a win or a loss on the spot
weighs a hundred ordinary decisions, and one of them mustn't settle which of two networks is better. A model's answers are kept in STUDY.pkl, by its path."""
import json
import os
import pickle
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import policy
from policyexport import one

SEARCH = "the search (24 rollouts in all)"


def main():
    path, names = sys.argv[1], sys.argv[2:]
    with open(path, "rb") as f:
        study = pickle.load(f)
    scores = study["scores"]
    asked = [n for n in names if n != "search" and n not in scores]
    for n in asked:
        net = policy.restore(n).eval()
        if net.heard is not None and any("leaf0" not in o for x in study["lines"] for o in x["options"]):
            raise SystemExit(f"{n} hears the judges, and {path} was made without their words (after=, judge=)")
        scores[n] = [np.array(one(net, json.dumps(x))[1]) / 4 for x in study["lines"]]
    if asked:
        with open(path + ".new", "wb") as f:
            pickle.dump(study, f)
        os.replace(path + ".new", path)

    centered = lambda v: np.asarray(v, float) - np.nanmean(v)
    _, game = np.unique(study["game"], return_inverse=True)
    games, rng = game.max() + 1, np.random.default_rng(1)
    drawn = np.array([np.bincount(rng.integers(0, games, games), minlength=games) for _ in range(1000)])[:, game].astype(float)

    def parts(score):
        """Per decision: what the three numbers are sums of, luck taken out of the true differences."""
        rows = []
        for (won, _, _), s in zip(study["tables"], score):
            s, true, deals = np.nan_to_num(centered(s)), centered(won.mean(1)), won.shape[1]
            apart = won - won.mean(0)
            luck = ((apart - apart.mean(1, keepdims=True)) ** 2).sum() / (deals * (deals - 1))
            rows.append([s @ true, s @ s, true @ true - luck, 100 * true[s >= s.max() - 1e-9].mean(), (s - true) @ (s - true) - luck, len(true) - 1])
        return np.array(rows)

    def told(r, w):
        return np.stack([w @ r[:, 0] / np.sqrt(np.maximum(1e-12, (w @ r[:, 1]) * (w @ r[:, 2]))), w @ r[:, 3] / w.sum(-1), 100 * np.sqrt(np.maximum(0, w @ r[:, 4] / (w @ r[:, 5])))], -1)

    each = {n: parts(scores[SEARCH if n == "search" else n]) for n in names}
    spread = each[names[0]][:, 2]
    few = round(len(spread) * 20 / 460)
    wide = np.argsort(-spread)[:few]
    print(f"{len(spread)} decisions of {games} games; the {few} whose plans differ most hold {spread[wide].sum() / spread.sum():.0%} of the true differences")
    for title, keep in (("all", np.ones(len(spread))), (f"without those {few}", (~np.isin(np.arange(len(spread)), wide)).astype(float))):
        print(title)
        first, firsts = told(each[names[0]], keep), told(each[names[0]], drawn * keep)
        for n in names:
            a, b = told(each[n], keep), told(each[n], drawn * keep)
            lo, hi = np.percentile(b, [2.5, 97.5], 0)
            text = f"  {os.path.basename(n):<14} follows {a[0]:.2f} ({lo[0]:.2f} to {hi[0]:.2f})  gains {a[1]:.2f} ({lo[1]:.2f} to {hi[1]:.2f})  off {a[2]:.1f} ({lo[2]:.1f} to {hi[2]:.1f})"
            if n != names[0]:
                lo, hi = np.percentile(b - firsts, [2.5, 97.5], 0)
                text += " | more: " + ", ".join(f"{a[k] - first[k]:+.{d}f} ({lo[k]:+.{d}f} to {hi[k]:+.{d}f})" for k, d in ((0, 2), (1, 2), (2, 1)))
            print(text)


if __name__ == "__main__":
    main()

"""studied.py STUDY.jsonl [MODEL.pt ...] [deals=8]: which judge, and which horizon, tells the plans of a decision apart.
STUDY: `evalcheck ... agent=service study=48 dump=STUDY.jsonl`: decisions of the search bot with each plan played to the end on the
same 48 deals, and on the way what the hand-made evaluation gave after this turn, the next (where a search ends) and the one after.
A judge can name the winner of a position well and still be of no use to a search, which compares positions that are nearly alike:
that is measured here, on the differences between the plans of one decision, the deals halved so that no luck is shared:
  follows  the correlation of the judged differences with the true ones, luck taken out of both (1: orders the plans as they are)
  gains    points of win chance over a plan picked at random, by the plan it likes best on `deals` deals (won on the other half)"""
import gzip
import json
import sys

import numpy as np

MOST, ZONE = 96, {"B": 0, "H": 1, "G": 2, "X": 3}
files = [a for a in sys.argv[1:] if a.endswith((".jsonl", ".jsonl.gz"))]
models = [a for a in sys.argv[1:] if a.endswith(".pt")]
deals = next((int(a.split("=")[1]) for a in sys.argv[1:] if a.startswith("deals=")), 8)

decisions = [json.loads(line) for path in files for line in (gzip.open if path.endswith(".gz") else open)(path, "rt", encoding="utf-8")]
decisions = [d for d in decisions if len(d["plans"]) > 1 and len({len(p) for p in d["playouts"]}) == 1]


def result(p):
    return 0.5 if p["won"] is None else float(p["won"])


def table(value):
    """One array a decision: plans by deals."""
    return [np.array([[value(p) for p in plan] for plan in d["playouts"]], float) for d in decisions]


won = table(result)
judged = {f"hand-made, after {when}": table(lambda p, k=k: result(p) if p["at"][k] is None else p["at"][k]) for k, when in enumerate(("this turn", "the next", "two more"))}


def by_model(path):
    import torch
    from torch import nn

    saved = torch.load(path, map_location="cpu", weights_only=False)
    at = {x: i for i, x in enumerate(saved["names"])}
    flat = [p for d in decisions for plan in d["playouts"] for p in plan]
    open_ = [i for i, p in enumerate(flat) if p["cards"] is not None]
    cards, feats = np.zeros((len(open_), MOST, 14), np.int16), np.array([flat[i]["features"] + flat[i]["rich"] for i in open_], np.float32)
    for n, i in enumerate(open_):
        for j, c in enumerate(flat[i]["cards"][:MOST]):
            v = [at.get(c[0], 0), ZONE[c[1]], c[2]] + c[3:]
            cards[n, j, : len(v)] = v
            if len(c) == 3:
                cards[n, j, 13] = -1

    class Judge(nn.Module):
        """As train.py's CardSet."""
        def __init__(self, width, layers):
            super().__init__()
            self.card, self.zone = nn.Embedding(len(saved["names"]), width, padding_idx=0), nn.Embedding(8, width)
            self.state = nn.Sequential(nn.Linear(10, width), nn.GELU(), nn.Linear(width, width))
            self.board = nn.Linear(feats.shape[1], width)
            self.body = nn.TransformerEncoder(nn.TransformerEncoderLayer(width, 4, width * 2, dropout=0.1, activation="gelu", batch_first=True, norm_first=True), layers, enable_nested_tensor=False)
            self.out = nn.Sequential(nn.LayerNorm(width), nn.Linear(width, 1))

        def forward(self, c, f):
            c = c.long()
            state = c[:, :, 3:13].float() * torch.tensor([1, 1, 0.25, 0.25, 0.25, 0.25, 0.25, 1, 1, 0.5], device=c.device)
            x = self.card(c[:, :, 0]) + self.zone(c[:, :, 1] * 2 + c[:, :, 2]) + self.state(state.clamp(-6, 6))
            x = torch.cat([self.board(f)[:, None], x], 1)
            empty = torch.cat([torch.zeros_like(c[:, :1, 0], dtype=torch.bool), c[:, :, 0] == 0], 1)
            return self.out(self.body(x, src_key_padding_mask=empty)[:, 0])[:, 0]

    where = "cuda" if torch.cuda.is_available() else "cpu"
    judge = Judge(saved["width"], saved["layers"]).eval().to(where)
    judge.load_state_dict(saved["state"])
    f = ((torch.from_numpy(feats) - saved["mean"].cpu()) / saved["std"].cpu()).clamp(-8, 8)
    with torch.no_grad():
        says = np.concatenate([torch.sigmoid(judge(torch.from_numpy(cards[i:i + 512]).to(where), f[i:i + 512].to(where))).cpu().numpy() for i in range(0, len(f), 512)])
    every = np.array([result(p) for p in flat])
    every[open_] = says
    out, start = [], 0
    for w in won:
        out.append(every[start:start + w.size].reshape(w.shape))
        start += w.size
    return out


if models and any(d.get("whole", 10**9) < len(d["playouts"][0]) for d in decisions):
    sys.exit("this study keeps the positions of some deals only (whole=): a model has to be named when it is made (leaf=, value=)")
for path in models:
    judged[path.replace("\\", "/").rsplit("/", 1)[-1] + ", after the next"] = by_model(path)
judged["played to the end"] = won

rng = np.random.default_rng(1)
SPLITS = 40
count = len(won)
halves = [[rng.permutation(w.shape[1]) for w in won] for _ in range(SPLITS)]


def middle(x):
    return x - x.mean(0)


def measure(j):
    """For each decision, summed over the splits: the products the correlation is made of, and the gain of its choice."""
    out = np.zeros((count, 4))
    for split in halves:
        for d, (w, own, order) in enumerate(zip(won, j, split)):
            half = len(order) // 2
            a, b = order[:half], order[half:]
            ja, jb, wa, wb = (middle(x.mean(1)) for x in (own[:, a], own[:, b], w[:, a], w[:, b]))
            few = own[:, a[:deals]].mean(1)
            best = np.flatnonzero(few >= few.max() - 1e-9)
            out[d] += [((ja * wb).sum() + (jb * wa).sum()) / 2, (ja * jb).sum(), (wa * wb).sum(), wb[best].mean()]
    return out / SPLITS


def follows(rows):
    c = rows.sum(0)
    return c[0] / np.sqrt(max(c[1], 1e-12) * max(c[2], 1e-12))


picks = rng.integers(0, count, (400, count))
print(f"{count:,} decisions, {sum(len(w) for w in won):,} plans, {sum(w.size for w in won):,} playouts; a choice made on {deals} deals a plan")
true = measure(won)
print(f"the plans of a decision truly differ by {100 * np.sqrt(max(0, true[:, 2].sum() / sum(len(w) - 1 for w in won))):.1f} points of win chance (standard deviation)")
print(f"{'':<34}{'follows':>9}{'95%':>16}{'gains':>9}{'95%':>16}")
for name, j in judged.items():
    rows = measure(j)
    f, g = [follows(rows[p]) for p in picks], [100 * rows[p, 3].mean() for p in picks]
    print(f"{name:<34}{follows(rows):>9.2f}{np.percentile(f, 2.5):>9.2f} -{np.percentile(f, 97.5):>5.2f}{100 * rows[:, 3].mean():>9.2f}{np.percentile(g, 2.5):>9.2f} -{np.percentile(g, 97.5):>5.2f}")

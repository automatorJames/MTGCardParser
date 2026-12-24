"""replayed.py DATA.npz MODEL.pt [replays=32]: how near a judge comes to the best there could be. DATA: positions of `evalcheck ... replays=32`
through prepare.py, the value of each the share of that many games won from it with the hidden cards dealt again."""
import sys
import numpy as np
import torch
from torch import nn

data, saved = np.load(sys.argv[1]), torch.load(sys.argv[2], map_location="cpu", weights_only=False)
n = next((int(a.split("=")[1]) for a in sys.argv[3:] if a.startswith("replays=")), 32)
keep = ~np.isnan(data["value"])
share, head, cards, feats = data["value"][keep].astype(float), data["head"][keep], data["cards"][keep].copy(), data["feats"][keep]
at = {x: i for i, x in enumerate(saved["names"])}
look = np.array([0 if not x else at.get(x, 0) for x in data["names"].tolist()], np.int16)
cards[:, :, 0] = look[cards[:, :, 0]]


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
        state = c[:, :, 3:13].float() * torch.tensor([1, 1, 0.25, 0.25, 0.25, 0.25, 0.25, 1, 1, 0.5])
        x = self.card(c[:, :, 0]) + self.zone(c[:, :, 1] * 2 + c[:, :, 2]) + self.state(state.clamp(-6, 6))
        x = torch.cat([self.board(f)[:, None], x], 1)
        empty = torch.cat([torch.zeros_like(c[:, :1, 0], dtype=torch.bool), c[:, :, 0] == 0], 1)
        return self.out(self.body(x, src_key_padding_mask=empty)[:, 0])[:, 0]


judge = Judge(saved["width"], saved["layers"]).eval()
judge.load_state_dict(saved["state"])
f = ((torch.from_numpy(feats) - saved["mean"]) / saved["std"]).clamp(-8, 8)
with torch.no_grad():
    says = torch.cat([torch.sigmoid(judge(torch.from_numpy(cards[i:i + 256]), f[i:i + 256])) for i in range(0, len(f), 256)]).numpy().astype(float)

# The true chances behind the shares: the mixture of chances under which they are likeliest (a share of 32 games is a chance and luck).
grid = np.linspace(0.002, 0.998, 250)
won = np.rint(share * n)
like = np.exp(won[:, None] * np.log(grid) + (n - won[:, None]) * np.log(1 - grid))


def best(rows):
    w = np.full(len(grid), 1 / len(grid))
    for _ in range(300):
        post = like[rows] * w
        w = (post / post.sum(1, keepdims=True)).mean(0)
    return w @ np.maximum(grid, 1 - grid), w @ -(grid * np.log(grid) + (1 - grid) * np.log(1 - grid)), np.sqrt(w @ grid**2 - (w @ grid) ** 2)


def line(name, rows):
    p, q = share[rows], says[rows].clip(1e-3, 1 - 1e-3)
    top, loss, spread = best(rows)
    right = np.where(q > 0.5, p, 1 - p).mean()
    held = -(p * np.log(q) + (1 - p) * np.log(1 - q)).mean()
    off = np.sqrt(max(0, ((q - p) ** 2 - p * (1 - p) / (n - 1)).mean()))
    print(f"{name:<12}{len(p):>7}{top * 100:>9.1f}%{right * 100:>9.1f}%{loss:>10.3f}{held:>9.3f}{spread:>10.3f}{off:>9.3f}{np.corrcoef(p, q)[0, 1]:>9.2f}")


print(f"{'':<12}{'':>7}{'right':>19}  {'log loss':>17}{'chances':>11}{'judge':>9}{'':>9}")
print(f"{'turns':<12}{'number':>7}{'at best':>10}{'judge':>10}{'at best':>10}{'judge':>9}{'spread':>10}{'off by':>9}{'follows':>9}")
turn = head[:, 1]
line("all", np.arange(len(share)))
for low, high in ((1, 4), (5, 8), (9, 14), (15, 99)):
    rows = np.flatnonzero((turn >= low) & (turn <= high))
    if len(rows) > 20:
        line(f"{low} to {high}", rows)

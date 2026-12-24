"""train.py DATA.npz [epochs=6] [width=128] [layers=3] [batch=2048] [out=model.pt]: who wins, learned from the cards in a position.
Compares, on the same games kept out of training: the two decks alone, the summary features, features and decks, and a network that
reads the cards (attention over the set of them). The one that knows the decks alone says how much is no judgment of the position."""
import sys, math, time
import numpy as np
import torch
from torch import nn
import torch.nn.functional as F

opts = dict(a.split("=", 1) for a in sys.argv[2:])
num = lambda k, d: type(d)(opts.get(k, d))
torch.manual_seed(1)
dev = "cuda" if torch.cuda.is_available() else "cpu"
data = np.load(sys.argv[1])
head, names, decknames = data["head"], data["names"], data["decknames"]
cards = torch.from_numpy(data["cards"])
feats = torch.from_numpy(data["feats"])
won = torch.from_numpy(head[:, 3].astype(np.float32))
decks = torch.from_numpy(data["decks"].astype(np.int64))
game = head[:, 0].astype(np.int64)
fold = torch.from_numpy((game * 2654435761 % 2**32) % 10)
train, stop, test = ((fold < 8).nonzero()[:, 0], (fold == 8).nonzero()[:, 0], (fold == 9).nonzero()[:, 0])
turn = torch.from_numpy(head[:, 1])
mean, std = feats[train].mean(0), feats[train].std(0).clamp_min(1e-3)
feats = ((feats - mean) / std).clamp(-8, 8)
# (The cards stay in ordinary memory, a batch sent over at a time: those of 80,000 games fill a card of 16 GB, and it crawls.)
feats, won, decks = feats.to(dev), won.to(dev), decks.to(dev)
D = len(decknames)
print(f"{len(won):,} positions, {len(np.unique(game)):,} games; training on {len(train):,}, tested on {len(test):,}; {dev}", flush=True)


class Decks(nn.Module):
    def __init__(self):
        super().__init__()
        self.pair = nn.Embedding(D * D, 1)
        nn.init.zeros_(self.pair.weight)

    def forward(self, i):
        return self.pair(decks[i, 0] * D + decks[i, 1])[:, 0]


class Numbers(nn.Module):
    def __init__(self, with_decks, width=128):
        super().__init__()
        self.with_decks = with_decks
        self.net = nn.Sequential(nn.Linear(feats.shape[1] + (2 * D if with_decks else 0), width), nn.GELU(), nn.Dropout(0.1), nn.Linear(width, width), nn.GELU(), nn.Linear(width, 1))

    def forward(self, i):
        x = feats[i]
        if self.with_decks:
            x = torch.cat([x, F.one_hot(decks[i], D).flatten(1).float()], 1)
        return self.net(x)[:, 0]


class CardSet(nn.Module):
    def __init__(self, width, layers):
        super().__init__()
        self.card = nn.Embedding(len(names), width, padding_idx=0)
        self.zone = nn.Embedding(8, width)  # zone and whose
        self.state = nn.Sequential(nn.Linear(10, width), nn.GELU(), nn.Linear(width, width))
        self.board = nn.Linear(feats.shape[1], width)
        layer = nn.TransformerEncoderLayer(width, 4, width * 2, dropout=0.1, activation="gelu", batch_first=True, norm_first=True)
        self.body = nn.TransformerEncoder(layer, layers, enable_nested_tensor=False)
        self.out = nn.Sequential(nn.LayerNorm(width), nn.Linear(width, 1))

    def forward(self, i):
        c = cards[i.cpu()]
        most = int((c[:, :, 0] > 0).sum(1).max())
        c = c[:, :most].to(dev).long()
        state = c[:, :, 3:13].float() * torch.tensor([1, 1, 0.25, 0.25, 0.25, 0.25, 0.25, 1, 1, 0.5], device=c.device)
        x = self.card(c[:, :, 0]) + self.zone(c[:, :, 1] * 2 + c[:, :, 2]) + self.state(state.clamp(-6, 6))
        x = torch.cat([self.board(feats[i])[:, None], x], 1)
        empty = torch.cat([torch.zeros_like(c[:, :1, 0], dtype=torch.bool), c[:, :, 0] == 0], 1)
        return self.out(self.body(x, src_key_padding_mask=empty)[:, 0])[:, 0]


@torch.no_grad()
def answers(model, rows):
    model.eval()
    with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
        return torch.cat([model(b.to(dev)).float() for b in rows.split(4096)])


def report(name, logit, rows, note=""):
    y, t = won[rows.to(dev)], turn[rows]
    right = ((logit > 0) == (y > 0.5)).float().cpu()
    part = lambda m: f"{right[m].mean() * 100:.1f}" if m.any() else "-"
    print(f"{name:<34}{F.binary_cross_entropy_with_logits(logit, y).item():8.4f}{right.mean() * 100:8.1f}%   {part(t <= 4)} / {part((t > 4) & (t <= 8))} / {part((t > 8) & (t <= 14))} / {part(t > 14)}  {note}", flush=True)


def fit(name, model, epochs, rate, batch, decay=0.01):
    model.to(dev)
    began = time.time()
    steps = epochs * math.ceil(len(train) / batch)
    best, kept, step = 9e9, None, 0
    opt = torch.optim.AdamW(model.parameters(), lr=rate, weight_decay=decay)
    plan = torch.optim.lr_scheduler.OneCycleLR(opt, rate, total_steps=steps, pct_start=0.1)
    for epoch in range(epochs):
        model.train()
        for b in train[torch.randperm(len(train))].split(batch):
            b = b.to(dev)
            with torch.autocast(dev, torch.bfloat16, enabled=dev == "cuda"):
                loss = F.binary_cross_entropy_with_logits(model(b).float(), won[b])
            opt.zero_grad(set_to_none=True)
            loss.backward()
            nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            opt.step()
            plan.step()
        held = F.binary_cross_entropy_with_logits(answers(model, stop), won[stop.to(dev)]).item()
        if held < best:
            best, kept = held, {k: v.detach().clone() for k, v in model.state_dict().items()}
        if epochs * len(train) > 5e6 and isinstance(model, CardSet):
            print(f"  epoch {epoch + 1}: {held:.4f} on the games kept for stopping, {time.time() - began:.0f} s", flush=True)
    model.load_state_dict(kept)
    logit = answers(model, test)
    report(name, logit, test, f"{sum(p.numel() for p in model.parameters()):,} weights, {time.time() - began:.0f} s")
    return logit


batch = num("batch", 2048)
print(f"{'judge':<34}{'log loss':>8}{'right':>9}   by turn: 1-4 / 5-8 / 9-14 / 15+")
if num("others", 1):  # others=0: the cards alone
    fit("the two decks alone", Decks(), 4, 0.02, batch)
    fit("summary features", Numbers(False), 6, 2e-3, batch)
    fit("summary features and the decks", Numbers(True), 6, 2e-3, batch)
model = CardSet(num("width", 128), num("layers", 3))
fit("the cards", model, num("epochs", 6), num("rate", 1e-3), num("batch", 1024))
if "out" in opts:
    # Some answers in full precision, for the engine's own reading of the model to be held against (consoleutility modelcheck).
    some = torch.arange(min(400, len(won)))
    model.eval()
    with torch.no_grad():
        examples = [[int(v) for v in head[i, :3]] + [float(x)] for i, x in zip(some.tolist(), model(some.to(dev)).cpu())]
    torch.save({"examples": examples, "state": model.state_dict(), "names": names.tolist(), "mean": mean, "std": std, "width": num("width", 128), "layers": num("layers", 3)}, opts["out"])

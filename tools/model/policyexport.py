"""policyexport.py MODEL.pt OUT.json POSITIONS.jsonl [examples=GAMES.jsonl]: a learned player as the engine reads it (MTGEngine.Agents PolicyModel).
POSITIONS: any file of `evalcheck … dump=`, for the names of the summary numbers. With examples, up to 300 recorded decisions and what the
model says of them go into OUT.examples.jsonl, for the engine's own reading to be held against (consoleutility policycheck).
policyexport.py small OUT.json POSITIONS.jsonl examples=GAMES.jsonl: a small network with no training, for the test of the engine's reading."""
import base64
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import torch

import decisions
import policy
from policynet import THEIR_LANDS, PolicyNet


def one(net, line):
    """The model's answer to one line, straight from it (the trainer keeps the numbers shorter)."""
    x = json.loads(line)
    x["features"][THEIR_LANDS] = 0
    at = {n: i for i, n in enumerate(net.names)}
    cards, stack, stacklinks, options, links, value = decisions.read(x, lambda n: at.get(n, 0) if n else 0)
    whole = lambda r, w: torch.tensor(r, dtype=torch.long).reshape(-1, w)
    s, l, o = whole(stacklinks, 2), whole(links, 4), whole(options, 7)
    b = {"head": torch.tensor([[0, 0, 0, x["turn"], *decisions.step_of(x), 0, 0]]), "feats": torch.tensor([x["features"] + x["rich"]], dtype=torch.float32), "cards": whole(cards, 16)[None],
         "stack": torch.cat([whole(stack, 3), torch.ones(len(stack), 1, dtype=torch.long)], 1)[None], "stacklinks": (torch.zeros(len(s), dtype=torch.long), s[:, 0], s[:, 1]),
         "options": o, "owner": torch.zeros(len(o), dtype=torch.long), "links": l, "whose": torch.zeros(len(l), dtype=torch.long)}
    b["words"] = torch.tensor(value, dtype=torch.float32).reshape(-1, 8)[:, 6:]
    with torch.no_grad():
        wins, worth, _ = net(b)
    return float(wins[0]), [] if worth is None else [float(w) for w in worth]


def main():
    opts = dict(a.split("=", 1) for a in sys.argv[4:])
    head = json.loads(open(sys.argv[3], encoding="utf-8").readline())
    features = [f"{t}.{side}" for t in head["terms"] for side in ("mine", "theirs")] + head["rich"]
    lines = [l for l in open(opts["examples"], encoding="utf-8")][:: int(opts.get("step", 1))][: int(opts.get("count", 300))] if "examples" in opts else []
    if sys.argv[1] == "small":
        torch.manual_seed(5)
        names = [""] + sorted({c[0] for l in lines for c in json.loads(l)["cards"]})[::2]
        x = torch.tensor([json.loads(l)["features"] + json.loads(l)["rich"] for l in lines])
        net = PolicyNet(names, x.mean(0), x.std(0).clamp_min(0.1), width=16, layers=2, across=2, words=1)
        for p in net.parameters():
            torch.nn.init.normal_(p, std=0.3)
    else:
        net = policy.restore(sys.argv[1])
    net.eval()
    assert len(features) == len(net.mean)
    # The guess and what is added to it are one sum: the engine needs only that.
    state = net.state_dict()
    for k in ("weight", "bias"):
        state["worth." + k] = net.trust * state.pop("guess." + k) + state["worth." + k]
    # So are a card's own vector and what it shares with cards alike.
    if "facts" in state:
        state["card.weight"] = state["card.weight"] + state.pop("facts") @ state.pop("fact.weight").T
    # (What is heard goes into the guess too.)
    if "straight.weight" in state:
        state["straight.weight"] = net.trust * state["straight.weight"]
    text = lambda t: base64.b64encode(t.detach().float().cpu().numpy().astype("<f4").tobytes()).decode()
    json.dump({"kind": "policymodel", "width": net.width, "cards": net.names, "features": features, "tensors": {k: text(v) for k, v in state.items()}}, open(sys.argv[2], "w", encoding="utf-8", newline="\n"), ensure_ascii=False)
    if lines:
        with open(sys.argv[2].removesuffix(".json") + ".examples.jsonl", "w", encoding="utf-8", newline="\n") as f:
            for l in lines:
                wins, worth = one(net, l)
                x = json.loads(l)
                x["features"][THEIR_LANDS] = 0
                keep = {k: x[k] for k in ("turn", "step", "own", "features", "rich", "cards", "combat", "onstack") if k in x}
                keep["options"] = [{"source": decisions.source_of(o, x["cards"])} | {k: v for k, v in o.items() if k in ("kind", "card", "ability", "targets", "attack", "block", "mode", "leaf0", "value0")} for o in x["options"]]
                f.write(json.dumps(keep | {"wins": wins, "worth": worth}, ensure_ascii=False, separators=(",", ":")) + "\n")


if __name__ == "__main__":
    main()

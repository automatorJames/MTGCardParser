"""export.py MODEL.pt POSITIONS.jsonl OUT.json: a judge trained by train.py as the engine reads it (MTGEngine.Agents CardModel). POSITIONS: any of the files it was trained on, for the names of the summary numbers."""
import sys, json, base64
import numpy as np
import torch

model = torch.load(sys.argv[1], map_location="cpu", weights_only=False)
with open(sys.argv[2], encoding="utf-8") as f:
    head = json.loads(f.readline())
features = [f"{t}.{side}" for t in head["terms"] for side in ("mine", "theirs")] + head["rich"]
assert len(features) == len(model["mean"])
text = lambda t: base64.b64encode(t.detach().float().cpu().numpy().astype("<f4").tobytes()).decode()
tensors = {k: text(v) for k, v in model["state"].items()} | {"mean": text(model["mean"]), "std": text(model["std"])}
json.dump({"kind": "cardmodel", "width": model["width"], "cards": model["names"], "features": features, "examples": model["examples"], "tensors": tensors}, open(sys.argv[3], "w", encoding="utf-8", newline="\n"), ensure_ascii=False)

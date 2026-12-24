"""prepare.py OUT.npz DECKS_FOLDER POSITIONS.jsonl [more ...]: positions saved by `evalcheck ... dump= cards=1` as arrays for train.py.
Each position becomes up to 96 cards of 14 numbers, the summary features, who won, and which deck each side plays (told from the cards a side is seen to own)."""
import sys, json, glob, os, re
from concurrent.futures import ProcessPoolExecutor
import numpy as np

MOST = 96
ZONE = {"B": 0, "H": 1, "G": 2, "X": 3}


def chunk(args):
    path, start, end = args
    out = []
    with open(path, "rb") as f:
        f.seek(start)
        while f.tell() < end:
            line = f.readline()
            if not line.strip():
                continue
            x = json.loads(line)
            if "cards" not in x:
                continue  # the header
            out.append((x["game"], x["turn"], x["player"], x["won"], x["features"] + x["rich"], x["cards"], x.get("value")))
    names = sorted({c[0] for r in out for c in r[5]})
    at = {n: i for i, n in enumerate(names)}
    n = len(out)
    cards = np.zeros((n, MOST, 14), np.int16)
    cards[:, :, 0] = -1
    cut = 0
    for i, r in enumerate(out):
        # The battlefield first, then the hand, then the rest: what is cut off a very long list is the oldest graveyard.
        rows = r[5]
        cut += len(rows) > MOST
        for j, c in enumerate(rows[:MOST]):
            v = [at[c[0]], ZONE[c[1]], c[2]] + c[3:]
            cards[i, j, : len(v)] = v
            if len(c) == 3:
                cards[i, j, 13] = -1
    head = np.array([(r[0], r[1], r[2], r[3]) for r in out], np.int32).reshape(-1, 4)
    feats = np.array([r[4] for r in out], np.float32)
    value = np.array([np.nan if r[6] is None else r[6] for r in out], np.float32)
    return names, cards, head, feats, value, cut


def main():
    out, folder, files = sys.argv[1], sys.argv[2], sys.argv[3:]
    jobs = []
    for path in files:
        size = os.path.getsize(path)
        cuts = [0]
        with open(path, "rb") as f:
            for k in range(1, 12):
                f.seek(size * k // 12)
                f.readline()
                cuts.append(f.tell())
        cuts.append(size)
        jobs += [(path, a, b) for a, b in zip(cuts, cuts[1:]) if a < b]
    with ProcessPoolExecutor(8) as pool:
        parts = list(pool.map(chunk, jobs))
    names = sorted({n for p in parts for n in p[0]})
    at = {n: i + 1 for i, n in enumerate(names)}  # 0: no card
    which = {p: i for i, p in enumerate(files)}
    for (path, _, _), (own, cards, head, *_ ) in zip(jobs, parts):
        look = np.array([at[n] for n in own] + [0], np.int16)
        cards[:, :, 0] = look[cards[:, :, 0]]
        head[:, 0] += which[path] * 1_000_000
    cards = np.concatenate([p[1] for p in parts])
    head = np.concatenate([p[2] for p in parts])
    feats = np.concatenate([p[3] for p in parts])
    value = np.concatenate([p[4] for p in parts])
    # Each game once: runs whose seeds overlap play the same games, and one on both sides of the split would be recognised, not judged.
    order = np.lexsort((head[:, 2], head[:, 1], head[:, 0]))
    begins = np.r_[0, np.flatnonzero(np.diff(head[order, 0])) + 1, len(order)]
    seen, keep = set(), np.ones(len(order), bool)
    for s, e in zip(begins, begins[1:]):
        rows = order[s:e]
        print_ = (len(rows), cards[rows[:4]].tobytes(), cards[rows[-2:]].tobytes())
        if print_ in seen:
            keep[rows] = False
        seen.add(print_)
    print(f"{len(begins) - 1:,} games, {len(seen):,} of them different")
    cards, head, feats, value = cards[keep], head[keep], feats[keep], value[keep]
    # Which deck a side plays: the list that shares the most different cards with what that side is seen to own.
    decks = sorted(glob.glob(os.path.join(folder, "*", "*.txt")))
    lists = np.zeros((len(decks), len(names) + 1), np.float32)
    for d, p in enumerate(decks):
        for line in open(p, encoding="utf-8-sig"):
            m = re.match(r"\s*(\d+)\s+(.+?)\s*$", line)
            if m and m[2] in at:
                lists[d, at[m[2]]] = 1
    lists -= lists.mean(0)
    seats, inverse = np.unique(head[:, 0].astype(np.int64) * 2 + head[:, 2], return_inverse=True)
    owned = np.zeros((len(seats), len(names) + 1), np.float32)
    rows, cols = np.nonzero((cards[:, :, 2] == 1) & (cards[:, :, 0] > 0))
    owned[inverse[rows], cards[rows, cols, 0]] = 1
    deck = np.argmax(owned @ lists.T, 1)[inverse]
    other = {s: d for s, d in zip(seats[inverse], deck)}
    theirs = np.array([other.get(s ^ 1, 0) for s in seats[inverse]])
    np.savez(out, cards=cards, head=head, feats=feats, value=value, names=np.array([""] + names), decks=np.stack([deck, theirs], 1), decknames=np.array([os.path.basename(os.path.dirname(p)) for p in decks]))
    print(f"{len(head):,} positions, {len(np.unique(head[:, 0])):,} games, {len(names)} card names, {sum(p[5] for p in parts)} lists cut; decks {np.bincount(deck, minlength=len(decks)).tolist()}")


if __name__ == "__main__":
    main()

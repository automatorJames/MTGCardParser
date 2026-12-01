"""Clusters the non-executable tail by mechanism, from the blockers.txt the interpret command writes beside its report.

usage: python -I -X utf8 tools/blocker_clusters.py <blockers.txt> [--steps N] [--kind K ...] [--cards K]

Each line of blockers.txt is a card name followed by every node kind blocking it, tab-separated. Opaque* kinds are the
override backlog (hand-written IR for literal glyphs), not engine work, so a card counts as "engine-unblocked" once its
non-opaque blockers are gone; the report says separately how many of those still wait on overrides.

The report has three parts:
  1. Per kind: cards it blocks, cards it alone blocks, cards it blocks with opaque nodes only, and its top co-blockers.
     Co-blockers that keep appearing together are one mechanism; do them as one unit.
  2. The greedy worklist: kinds added one at a time, each the one that frees the most cards given the kinds already
     taken; the marginal column is the honest value of each step.
  3. --kind K: the cards K blocks, with their other blockers, to see what one mechanism really covers.
     --cards K: just the names of cards blocked by K, one per line.
"""
import collections, sys

def is_opaque(kind): return kind.startswith("Opaque") or kind == "(not engine-closed)"

def main(argv):
    path, *rest = argv
    steps, show_kinds, list_kind = 40, [], None
    i = 0
    while i < len(rest):
        if rest[i] == "--steps": steps = int(rest[i + 1]); i += 2
        elif rest[i] == "--kind": show_kinds.append(rest[i + 1]); i += 2
        elif rest[i] == "--cards": list_kind = rest[i + 1]; i += 2
        else: raise SystemExit(f"unknown argument {rest[i]}")
    cards = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            parts = line.rstrip("\n").split("\t")
            if len(parts) >= 2:
                cards.append((parts[0], set(parts[1:])))
    engine = [(name, {k for k in ks if not is_opaque(k)}, any(is_opaque(k) for k in ks)) for name, ks in cards]
    only_opaque = sum(1 for _, ks, op in engine if not ks)
    print(f"{len(cards)} non-executable cards; {only_opaque} blocked by opaque nodes only (overrides), {len(cards) - only_opaque} with engine blockers")

    if list_kind:
        for name, ks in cards:
            if list_kind in ks: print(name)
        return
    if show_kinds:
        for kind in show_kinds:
            rows = [(name, sorted(ks - {kind})) for name, ks in cards if kind in ks]
            print(f"\n== {kind}: {len(rows)} cards")
            for name, others in sorted(rows, key=lambda r: (len(r[1]), r[0])):
                print(f"  {name} | {', '.join(others) if others else '-'}")
        return

    blocks = collections.Counter(); sole = collections.Counter(); with_opaque = collections.Counter()
    partners = collections.defaultdict(collections.Counter)
    for name, ks, op in engine:
        for k in ks:
            blocks[k] += 1
            if len(ks) == 1: (with_opaque if op else sole)[k] += 1
            for other in ks:
                if other != k: partners[k][other] += 1
    print("\nPer kind (cards blocked / alone / alone but for opaque nodes), with top co-blockers:")
    for k, n in blocks.most_common(60):
        top = ", ".join(f"{o} {c}" for o, c in partners[k].most_common(4))
        print(f"{n:5} {sole[k]:4} {with_opaque[k]:4}  {k}  [{top}]")

    print("\nGreedy worklist (each step the kind freeing the most cards given the earlier ones; 'freed' counts cards with no engine blocker left, 'now executable' those with no opaque nodes either):")
    taken = set(); freed_total = 0; exec_total = 0
    remaining = [(ks, op) for _, ks, op in engine if ks]
    for step in range(steps):
        best, best_gain, best_exec = None, 0, 0
        for k in blocks:
            if k in taken: continue
            gain = sum(1 for ks, op in remaining if k in ks and ks <= taken | {k})
            if gain > best_gain:
                best, best_gain = k, gain
                best_exec = sum(1 for ks, op in remaining if k in ks and ks <= taken | {k} and not op)
        if best is None: break
        taken.add(best); freed_total += best_gain; exec_total += best_exec
        print(f"{step + 1:3}. +{best_gain:4} freed (+{best_exec:4} now executable; cumulative {freed_total}/{exec_total})  {best}")
        remaining = [(ks, op) for ks, op in remaining if not ks <= taken]

if __name__ == "__main__":
    main(sys.argv[1:])

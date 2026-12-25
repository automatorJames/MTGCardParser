"""Rates the overworld's creatures by the games of `scales --all games.csv` (Bradley and Terry's model) and says whose strength is off.

python tools/world/ratings.py games.csv
"""
import collections
import csv
import math
import sys

rows = list(csv.reader(open(sys.argv[1], encoding="utf-8-sig"), delimiter="\t"))
strength, won, met = {}, collections.Counter(), collections.defaultdict(collections.Counter)
for a, sa, b, sb, w, _ in rows:
    strength[a], strength[b] = int(sa), int(sb)
    won[a] += float(w)
    won[b] += 1 - float(w)
    met[a][b] += 1
    met[b][a] += 1
rating = dict.fromkeys(strength, 1.0)
for _ in range(500):
    # A game won and a game lost against the average keep those who always win or always lose within reason.
    rating = {x: (won[x] + 1) / (sum(n / (rating[x] + rating[y]) for y, n in met[x].items()) + 2 / (rating[x] + 1)) for x in rating}
points = {x: 173.7 * math.log(r) for x, r in rating.items()}
order = sorted(points, key=points.get)
# As many to a strength as there are now, by rank.
counts = collections.Counter(strength.values())
fit, i = {}, 0
for s in sorted(counts):
    for x in order[i:i + counts[s]]:
        fit[x] = s
    i += counts[s]
print(f"{len(rows)} games, {2 * len(rows) / len(strength):.0f} to a creature; so many of each strength: {dict(sorted(counts.items()))}")
for s in sorted(counts):
    own = [points[x] for x in strength if strength[x] == s]
    print(f"strength {s}: {sum(own) / len(own):+.0f} on the average, from {min(own):+.0f} to {max(own):+.0f}")
print("\nname\tpoints\twins\tstrength\tby rank")
for x in order:
    print(f"{x}\t{points[x]:+.0f}\t{100 * won[x] / sum(met[x].values()):.0f}%\t{strength[x]}\t{fit[x]}{'' if abs(fit[x] - strength[x]) < 2 else '  <--'}")

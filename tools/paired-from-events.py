"""Paired result of an arena run from its event log, against a control's output.

    python tools/paired-from-events.py RUN_FOLDER_OR_EVENTS CONTROL.txt

For a run that ended without its summary (a crash, a stopped process): the games it finished, compared game by game
with the control (an arena's output with `pair N (...)` lines, such as a cached control in
%LocalAppData%/MTGBotWorker/controls). Prints the scores, the games whose outcome changed and a sign test, and the
changed games by A's deck.
"""
import json
import math
import os
import re
import sys

POINTS = {'won': 1, 'drew': 0.5, 'lost': 0}

events = sys.argv[1]
if os.path.isdir(events):
    events = os.path.join(events, 'events.jsonl')
control = {}
for m in re.finditer(r'pair +(\d+) \(.*\):  A first (\w+) on turn \d+  A second (\w+)', open(sys.argv[2], encoding='utf-8').read()):
    p = int(m[1]) - 1
    control[2 * p], control[2 * p + 1] = POINTS.get(m[2]), POINTS.get(m[3])

played, deck = {}, {}
for line in open(events, encoding='utf-8'):
    e = json.loads(line)
    if e.get('type') == 'game' and e.get('outcome') in POINTS:
        played[e['game']] = POINTS[e['outcome']]
        deck[e['game']] = e.get('deck', '?')

common = [g for g in played if control.get(g) is not None]
better = sum(played[g] > control[g] for g in common)
worse = sum(played[g] < control[g] for g in common)
n = better + worse
z = max(0, abs(better - n / 2) - 0.5) / math.sqrt(n / 4) if n else 0
print(f"{len(common)} games both played: A {sum(played[g] for g in common) / len(common):.1%} against the control's "
      f"{sum(control[g] for g in common) / len(common):.1%}; {n} changed, {better} better and {worse} worse "
      f"(sign test p = {math.erfc(z / math.sqrt(2)):.3f})")
by_deck = {}
for g in common:
    if played[g] != control[g]:
        by_deck.setdefault(deck[g], [0, 0])[0 if played[g] > control[g] else 1] += 1
print('Changed games by A\'s deck (better-worse): ' + '; '.join(
    f"{d} {b}-{w}" for d, (b, w) in sorted(by_deck.items(), key=lambda x: -sum(x[1]))))

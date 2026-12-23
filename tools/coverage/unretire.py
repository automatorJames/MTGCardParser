"""unretire.py: overrides retired since the last commit whose line the rules no longer read completely are put back where they were.

A line is retired when the rules read it as its override does. If the rule that did so is then narrowed, the line is left with neither;
run this after `settle.py diff` whenever a rule has been taken back. Prints what it restores.
"""
import subprocess, sys, os
sys.path.insert(0, os.path.dirname(__file__)); import settle, json

RULES = sys.argv[1] if len(sys.argv) > 1 else 'C:/tmp/cov/now/rules.jsonl' # the corpus as lowered now, overrides applied
broken = set(); restored = 0
for row in map(json.loads, open(RULES, encoding='utf-8')):
    for line in row['Lines']:
        if not line['EngineClosed']:
            for name in [row['Name'], *row['Name'].split(' // ')]: broken.add((name.lower(), line['Text'].lower()))
for path in subprocess.run(['git', 'diff', '--name-only', '--', 'MTGRulesIR/Overrides'], capture_output=True, text=True).stdout.split():
    old = subprocess.run(['git', 'show', f'HEAD:{path}'], capture_output=True).stdout.decode('utf-8-sig').replace('\r\n', '\n').splitlines()
    now = open(path, encoding='utf-8-sig').read().splitlines() if os.path.exists(path) else []
    keep = []
    for line in old:
        if line in now: keep.append(line); continue
        if not line.strip(): continue
        row = json.loads(line); key = (row['Card'].lower(), row['Text'].lower())
        if key in broken:
            keep.append(line); restored += 1; print('restored', key[0], '|', key[1][:90])
    if len(keep) > len(now):
        open(path, 'w', encoding='utf-8', newline='').write('\r\n'.join(keep) + '\r\n')
print(restored, 'restored')

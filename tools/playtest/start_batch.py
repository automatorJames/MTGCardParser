"""Set up one playtest batch: five matches against the Search bot on the local duel service.

Usage: python -I -X utf8 tools/playtest/start_batch.py BATCH [--url http://localhost:5385]

Picks ten decks with random.seed(BATCH) from the service's library (40+ main-deck cards, no problems, not
commander/brawl/unknown), pairs them, sets each match up with run_game.py --setup-only, and writes the
playtester's prompt for each to %TEMP%/prompt-<match>.txt from prompt-template.txt. Prints the match ids;
launch one subagent per match with the line printed under them.
"""
import json
import os
import random
import subprocess
import sys
import tempfile
import urllib.request

here = os.path.dirname(os.path.abspath(__file__))
batch = int(sys.argv[1])
url = sys.argv[sys.argv.index("--url") + 1] if "--url" in sys.argv else "http://localhost:5385"

with urllib.request.urlopen(f"{url}/api/library") as response:
    library = json.load(response)
decks = library["decks"] if isinstance(library, dict) else library
ok = [d["id"] for d in decks
      if d.get("mainCount", 0) >= 40 and not d.get("problems")
      and (d.get("format") or "None") not in ("commander", "brawl", "unknown", "None")]
random.seed(batch)
picked = random.sample(ok, 10)
template = open(os.path.join(here, "prompt-template.txt"), encoding="utf-8").read()

matches = []
for mine, theirs in zip(picked[0::2], picked[1::2]):
    out = subprocess.run([sys.executable, "-I", "-X", "utf8", os.path.join(here, "run_game.py"), "--setup-only", "--mine", mine, "--theirs", theirs],
                         capture_output=True, text=True, encoding="utf-8", check=True).stdout.strip().splitlines()[-1]
    setup = json.loads(out)
    match = setup["match"]
    path = os.path.join(tempfile.gettempdir(), f"prompt-{match}.txt")
    with open(path, "w", encoding="utf-8") as f:
        f.write(template.replace("{MATCH}", match) + setup["prompt"])
    matches.append(match)
    print(f"{match}  {mine}  vs  {theirs}")

print()
print("Subagent prompt (model sonnet, background), one per match:")
print("Read your full instructions from <TEMP>/prompt-<match>.txt (use the Read tool or `cat` it with bash) and follow them exactly: "
      "you are a playtester playing one duel game through the `duel` command in the working folder that file names.")
print(f"<TEMP> = {tempfile.gettempdir()}")

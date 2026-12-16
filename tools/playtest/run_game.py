"""Has a model play debug games against the Search bot through ClaudeApiHarness, one harness task (one context) per game,
filing bug reports as it finds them.

Each game: two random playable decks from the player's decks, a debug match on the duel server (seat 0 played from
outside, seat 1 the Search bot), seat 0 switched to external playtesting, a working folder with duel.env and a `duel`
command (tools/playtest/duel.py), and a harness task told to play the game to its end. The script waits for the task,
stops the playtest, and prints what it cost and which reports it filed.

    run_game.py [--games N] [--model claude-sonnet-5-5] [--effort medium] [--max-cost 8] [--duel URL] [--harness URL]
"""
import argparse
import json
import os
import random
import sys
import time
import urllib.error
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
PYTHON = sys.executable

SYSTEM = """You are a playtester for a Magic: The Gathering rules engine and its bot opponent. You play one game, seat 0, against the Search bot, through the `duel` command in your working folder (run it with bash: `./duel help` lists everything). You find bugs by playing; you don't fix them, and you never touch any file outside your working folder.

How to play:
- `./duel next` shows the board and your decision with numbered options; `./duel decide SEQ index=N` (or picks=1,3 / yes / no / number=N / cancel, as the decision says) answers it and prints the next one. Mana is paid for you. Keep each bash call to one duel command, and don't narrate moves: just play.
- Play properly and to win, as a competent player would: keep a reasonable hand, develop mana, use your cards well, attack and block sensibly.

How to find bugs:
- Watch every outcome. When a spell or ability resolves, a trigger fires (or should have), combat damage is dealt, or the bot acts, check it against the card's text (`./duel card NAME`) and the rules. `./duel log` shows what happened (`./duel log 30 search=TEXT` to look for something), `./duel events FROM` the raw events, `./duel bot` the bot's choices and the plans it weighed.
- Bugs worth filing: the engine doing what the rules don't allow or failing to do what they require (category engine); a clear bot misplay a competent player wouldn't make (category bot); the decision text, options or log wording misleading the player (category interface).
- Before filing, check `./duel reports` for the same problem. Then write the description to a file and file it: `./duel report engine "Card name: what goes wrong" desc.txt`. The description says what happened (turn, card names, log line numbers like #345), what the card text or rules say should have happened, and why. Title names the card and the symptom.
- Don't file guesses, cosmetic wording, close strategic calls, or the same problem twice. One real bug per report.

When a duel command says the match is over, stop. End with a short summary: the result, and each report you filed (title) or "nothing filed"."""

PROMPT = """Play the game: you're seat 0 with {mine} against the Search bot with {theirs}. Start with `./duel next`."""


def call(method, url, body=None, timeout=60):
    data = json.dumps(body).encode("utf-8") if body is not None else None
    request = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=timeout) as response:
            text = response.read().decode("utf-8")
            return json.loads(text) if text.strip() else None
    except urllib.error.HTTPError as e:
        sys.exit(f"{method} {url}: {e.code} {e.read().decode('utf-8', 'replace')[:500]}")


def pick_decks(duel):
    decks = [d for d in call("GET", f"{duel}/api/mydecks") if not d["problems"] and d["mainCount"] >= 40]
    if len(decks) < 2:
        sys.exit("Fewer than two playable decks.")
    return random.choice(decks), random.choice(decks)


def play_one(args):
    mine, theirs = pick_decks(args.duel)
    setup = {
        "seats": [
            {"name": "Playtester", "human": True, "bot": None, "deckId": "my/" + mine["id"]},
            {"name": "Search", "human": False, "bot": {"kind": "search", "settings": {}}, "deckId": "my/" + theirs["id"]},
        ],
        "bestOf": 1,
        "debug": True,
    }
    match = call("POST", f"{args.duel}/api/matches", setup)["id"]
    call("POST", f"{args.duel}/api/matches/{match}/playtest/0?mode=external")
    folder = os.path.join(os.environ["LOCALAPPDATA"], "MTGDuel", "playtests", match)
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "duel.env"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"DUEL_URL={args.duel}\nDUEL_MATCH={match}\nDUEL_SEAT=0\n")
    python = PYTHON.replace("\\", "/")
    script = os.path.join(HERE, "duel.py").replace("\\", "/")
    with open(os.path.join(folder, "duel"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f'#!/bin/sh\nexec "{python}" -I -X utf8 "{script}" "$@"\n')
    print(f"Match {match}: {mine['name']} vs {theirs['name']} (Search); folder {folder}", flush=True)

    task = call("POST", f"{args.harness}/api/tasks", {
        "prompt": PROMPT.format(mine=mine["name"], theirs=theirs["name"]),
        "system": SYSTEM,
        "model": args.model,
        "effort": args.effort,
        "workingDirectory": folder,
        "tools": ["bash"],
        "maxTurns": args.max_turns,
        "maxCostUsd": args.max_cost,
        "caller": "mtg-playtest",
    })
    print(f"Harness task {task['id']} started.", flush=True)
    started = time.time()
    while True:
        done = call("GET", f"{args.harness}/api/tasks/{task['id']}/wait?seconds=120", timeout=180)
        if done["status"] not in ("queued", "running"):
            break
        status = next((x for x in call("GET", f"{args.duel}/api/matches") if x.get("id") == match), {})
        print(f"  {int(time.time() - started)}s, ${done.get('costUsd') or 0:.2f}, match {status.get('phase', 'gone')}", flush=True)
    call("POST", f"{args.duel}/api/matches/{match}/playtest/0?mode=stop")
    print(f"Task {done['status']} after {int(time.time() - started)}s, ${done.get('costUsd') or 0:.2f}"
          + (f": {done.get('error')}" if done.get("error") else ""), flush=True)
    if done.get("resultText"):
        print(done["resultText"], flush=True)
    return done


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--games", type=int, default=1)
    parser.add_argument("--model", default="claude-sonnet-5-5")
    parser.add_argument("--effort", default="medium")
    parser.add_argument("--max-cost", type=float, default=8)
    parser.add_argument("--max-turns", type=int, default=600)
    parser.add_argument("--duel", default="http://localhost:5385")
    parser.add_argument("--harness", default="http://127.0.0.1:5199")
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    stop = os.path.join(HERE, "STOP")
    for game in range(args.games):
        if os.path.exists(stop):
            print("STOP file found: no more games.")
            break
        print(f"Game {game + 1} of {args.games}", flush=True)
        play_one(args)


if __name__ == "__main__":
    main()

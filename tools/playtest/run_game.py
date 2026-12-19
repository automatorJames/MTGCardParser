"""Has a model play debug games against the Search bot through ClaudeApiHarness, one harness task (one context) per game,
filing bug reports as it finds them.

Each game: two random playable decks from the player's decks, a debug match on the duel server (seat 0 played from
outside, seat 1 the Search bot), seat 0 switched to external playtesting, a working folder with duel.env and a `duel`
command (tools/playtest/duel.py), and a harness task told to play the game to its end. The script waits for the task,
stops the playtest, and prints what it cost and which reports it filed.

    run_game.py [--games N] [--model claude-sonnet-5-5] [--effort medium] [--max-cost 8] [--duel URL] [--harness URL]
"""
import argparse
import concurrent.futures
import threading
import json
import os
import random
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
PYTHON = sys.executable

SYSTEM = """You are a playtester for a Magic: The Gathering rules engine and its bot opponent. You play one game, seat 0, against the Search bot, through the `duel` command in your working folder (run it with bash: `./duel help` lists everything). You find bugs by playing; you don't fix them, and you never touch any file outside your working folder.

How to play:
- `./duel next` shows the board and your decision with numbered options; `./duel decide SEQ index=N` (or picks=1,3 / at=0,1 for what attackers attack / yes / no / number=N / cancel, as the decision says) answers it and prints the next one. Mana is paid for you. Keep each bash call to one duel command, and don't narrate moves: just play.
- Play properly and to win, as a competent player would: keep a reasonable hand, develop mana, use your cards well, attack and block sensibly.

How to find bugs (this is the job; winning is secondary). Follow this routine; it isn't optional:
1. At the start, run `./duel reports 40` once, so you know what's been filed already.
2. Every time the turn number changes, before your next decision, run `./duel log 80 from=N` where N is one past the last log index you checked (start from 0). Read every line. For each spell, ability, trigger, combat damage, life change, zone change and counter, ask whether the rules and the cards' text (`./duel card NAME` for any card whose text you haven't read this game) allow exactly that. Look for what should have happened but didn't, too: a trigger that never fired, damage not dealt, a creature that should have died.
3. When the bot does something surprising, run `./duel bot 5` to see the plans it weighed, and judge whether a competent player would have done it.
4. Keep `notes.md` in your folder: one line per suspicion with the log index. When a suspicion is confirmed (from the card text, the rules, `./duel events FROM` for the raw events), file it at once.
5. When the match is over, do a last pass: `./duel log 200 from=0`, re-check anything in notes.md, and file what's confirmed.

Filing:
- Bugs worth filing: the engine doing what the rules don't allow, or failing to do what they require (category engine); a clear bot misplay a competent player wouldn't make (category bot); the decision text, options, board display or log wording misleading the player (category interface).
- Write the description to a file, then file it: `./duel report engine "Card name: what goes wrong" desc.txt`. Say what happened (turn, card names, log indices like #345), what the card text or rules say should have happened, and why. The title names the card and the symptom.
- Don't file guesses, close strategic calls, or something already in the reports. One real bug per report.

When the match is over and your last pass is done, stop. End with a short summary: the result, each report you filed (title), and any suspicions you couldn't confirm."""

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


def pick_decks(args):
    """Two random playable decks of 40 cards or more: the player's own, or with --library, the deck library's, filtered by
    --tag (all of them) and --any-tag (one of them). Each as (deck id, summary)."""
    if args.library:
        query = "&".join([f"tag={urllib.parse.quote(t)}" for t in args.tag] + [f"any={urllib.parse.quote(t)}" for t in args.any_tag] + ["playable=true"])
        # Not Commander or Brawl decks: the engine isn't built for that format (no command zone).
        decks = [(d["id"], d) for d in call("GET", f"{args.duel}/api/library?{query}")
                 if d["mainCount"] >= 40 and not {"commander", "brawl"} & set(d["tags"])]
    else:
        decks = [("my/" + d["id"], d) for d in call("GET", f"{args.duel}/api/mydecks?bots=true") if not d["problems"] and d["mainCount"] >= 40]
    if len(decks) < 2:
        sys.exit("Fewer than two playable decks.")
    return random.choice(decks), random.choice(decks)


def library_deck(args, deck_id):
    deck = call("GET", f"{args.duel}/api/library/{deck_id}")
    return deck["id"], deck


def setup_game(args, say=print):
    """A debug match with seat 0 played from outside: its id, working folder (duel.env and a `duel` command) and decks."""
    if args.mine and args.theirs:
        (mine_id, mine), (theirs_id, theirs) = library_deck(args, args.mine), library_deck(args, args.theirs)
    else:
        (mine_id, mine), (theirs_id, theirs) = pick_decks(args)
    setup = {
        "seats": [
            {"name": "Playtester", "human": True, "bot": None, "deckId": mine_id},
            {"name": "Search", "human": False, "bot": {"kind": "search", "settings": {}}, "deckId": theirs_id},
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
    say(f"Match {match}: {mine['name']} vs {theirs['name']} (Search); folder {folder}", flush=True)
    return match, folder, mine, theirs


def play_one(args, say=print):
    match, folder, mine, theirs = setup_game(args, say)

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
    say(f"Harness task {task['id']} started.", flush=True)
    started = time.time()
    while True:
        done = call("GET", f"{args.harness}/api/tasks/{task['id']}/wait?seconds=120", timeout=180)
        if done["status"] not in ("queued", "running"):
            break
        status = next((x for x in call("GET", f"{args.duel}/api/matches") if x.get("id") == match), {})
        say(f"  {int(time.time() - started)}s, ${done.get('costUsd') or 0:.2f}, match {status.get('phase', 'gone')}", flush=True)
    call("POST", f"{args.duel}/api/matches/{match}/playtest/0?mode=stop")
    say(f"Task {done['status']} after {int(time.time() - started)}s, ${done.get('costUsd') or 0:.2f}"
          + (f": {done.get('error')}" if done.get("error") else ""), flush=True)
    if done.get("resultText"):
        say(done["resultText"], flush=True)
    return done


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--games", type=int, default=1)
    parser.add_argument("--parallel", type=int, default=1, help="games played at once")
    parser.add_argument("--model", default="claude-sonnet-5-5")
    parser.add_argument("--effort", default="high")
    parser.add_argument("--max-cost", type=float, default=8)
    parser.add_argument("--max-turns", type=int, default=500)
    parser.add_argument("--duel", default="http://localhost:5385")
    parser.add_argument("--setup-only", action="store_true", help="create the match and its folder, print them as JSON, and play nothing (a subagent plays)")
    parser.add_argument("--stop", default=None, help="stop the external playtest of this match id and exit")
    parser.add_argument("--mine", default=None, help="with --theirs: the library deck id seat 0 plays (lib/...)")
    parser.add_argument("--theirs", default=None, help="with --mine: the library deck id the Search bot plays")
    parser.add_argument("--library", action="store_true", help="pick decks from the deck library instead of the player's decks")
    parser.add_argument("--tag", action="append", default=[], help="with --library: a tag every deck must have (repeatable)")
    parser.add_argument("--any-tag", action="append", default=[], help="with --library: tags of which a deck must have one (repeatable)")
    parser.add_argument("--harness", default="http://127.0.0.1:5199")
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    if args.stop:
        call("POST", f"{args.duel}/api/matches/{args.stop}/playtest/0?mode=stop")
        return
    if args.setup_only:
        match, folder, mine, theirs = setup_game(args, say=lambda *a, **k: None)
        print(json.dumps({"match": match, "folder": folder.replace("\\", "/"), "mine": mine["name"], "theirs": theirs["name"],
                          "system": SYSTEM, "prompt": PROMPT.format(mine=mine["name"], theirs=theirs["name"])}, ensure_ascii=False))
        return
    stop = os.path.join(HERE, "STOP")
    lock = threading.Lock()

    def one(game):
        # Each game's lines are tagged with its number, so games run side by side stay readable.
        def say(text="", flush=True):
            with lock:
                for line in str(text).splitlines() or [""]:
                    print(f"[{game + 1}] {line}" if args.parallel > 1 else line, flush=True)
        if os.path.exists(stop):
            say("STOP file found: no more games.")
            return
        say(f"Game {game + 1} of {args.games}")
        try:
            play_one(args, say)
        except Exception as error:
            say(f"Game failed: {error}")

    with concurrent.futures.ThreadPoolExecutor(max_workers=max(1, args.parallel)) as pool:
        for game in range(args.games):
            pool.submit(one, game)
            # Staggered, so two games don't pick decks and start matches at the same moment.
            time.sleep(5 if args.parallel > 1 else 0)


if __name__ == "__main__":
    main()

"""Playtest runner: AI agents play debug games against the Search bot on the duel server, then audit them for bugs.

Each game: a debug match (seat 0 played from outside, seat 1 the Search bot), a working folder, then two phases, each
handed to an agent adapter (adapters.py) with the duel tools (PROTOCOL.md):
  1. play: the playing agent plays the game to its end, noting suspicions (note) as it goes. Cheap.
  2. audit: a separate agent (possibly another model) reads the whole game once (audit_bundle: the notes, the server's
     invariant findings, every card's text, the turn-by-turn digest) and files reports.
The runner then writes game.json (decks, seed, log, adapters and models, tokens, the server's count of tool output,
reports filed) in the game's folder and prints a summary line.

    playtest.py run [--games 5] [--parallel 5] [--player claude-code] [--player-model sonnet]
                    [--auditor claude-code] [--auditor-model opus] [--no-audit] [--batch 1024] [--duel URL] ...
    playtest.py setup [--mine LIB_ID --theirs LIB_ID]     a match and its folder, as JSON (to play by hand or by a sub-agent)
    playtest.py audit MATCH [--auditor ...]               audit a game played already
    playtest.py stop MATCH                                end a match's external playtest
    playtest.py adapters                                  which adapters can run here

Decks: by default two random playable library decks (40+ main-deck cards, not Commander or Brawl); --batch N picks them
with seed N (the playtest loop's batch number); --mine/--theirs name them; --tag/--any-tag filter the library.
"""
import argparse
import concurrent.futures
import json
import os
import random
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import adapters  # noqa: E402

PYTHON = sys.executable.replace("\\", "/")


def prompt_file(name):
    with open(os.path.join(HERE, "prompts", name), encoding="utf-8") as f:
        return f.read().strip()


def call(method, url, body=None, timeout=60):
    data = json.dumps(body).encode("utf-8") if body is not None else None
    request = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=timeout) as response:
            text = response.read().decode("utf-8")
            return json.loads(text) if text.strip() else None
    except urllib.error.HTTPError as e:
        raise RuntimeError(f"{method} {url}: {e.code} {e.read().decode('utf-8', 'replace')[:500]}")


def library(args):
    """Playable library decks of 40+ cards, not Commander, Brawl or unknown format, filtered by --tag and --any-tag."""
    query = "&".join([f"tag={urllib.parse.quote(t)}" for t in args.tag] + [f"any={urllib.parse.quote(t)}" for t in args.any_tag] + ["playable=true"])
    # (The server reads the library from the database on the first request after it starts: minutes, once.)
    found = call("GET", f"{args.duel}/api/library?{query}", timeout=900)
    decks = found["decks"] if isinstance(found, dict) else found
    return sorted(d["id"] for d in decks if d.get("mainCount", 0) >= 40 and not d.get("problems")
                  and (d.get("format") or "None") not in ("commander", "brawl", "unknown", "None")
                  and not {"commander", "brawl"} & set(d.get("tags") or []))


def pairings(args):
    if args.mine and args.theirs:
        return [(args.mine, args.theirs)] * args.games
    ok = library(args)
    if len(ok) < 2:
        raise SystemExit("Fewer than two playable decks in the library.")
    rng = random.Random(args.batch) if args.batch is not None else random.Random()
    picked = rng.sample(ok, min(len(ok), 2 * args.games))
    return list(zip(picked[0::2], picked[1::2]))


def write_folder(args, folder, match, role):
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "duel.env"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"DUEL_URL={args.duel}\nDUEL_MATCH={match}\nDUEL_SEAT=0\nDUEL_ROLE={role}\n")
    with open(os.path.join(folder, "duel"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f'#!/bin/sh\nexec "{PYTHON}" -I -X utf8 "{os.path.join(HERE, "duel.py").replace(chr(92), "/")}" "$@"\n')
    # Windows shells without sh (cmd, PowerShell): duel.cmd.
    with open(os.path.join(folder, "duel.cmd"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write(f'@"{PYTHON}" -I -X utf8 "{os.path.join(HERE, "duel.py")}" %*\n')


def setup_game(args, mine, theirs):
    """A debug match with seat 0 played from outside, and its folder (play/ and audit/ working folders)."""
    setup = {"seats": [{"name": "Playtester", "human": True, "bot": None, "deckId": mine},
                       {"name": "Search", "human": False, "bot": {"kind": "search", "settings": {}}, "deckId": theirs}],
             "bestOf": 1, "debug": True}
    if args.seed is not None:
        setup["seed"] = args.seed
    match = call("POST", f"{args.duel}/api/matches", setup)["id"]
    query = f"mode=external&auto={args.auto}&stops={args.stops}&stretch={args.stretch}" + ("&fileInvariants=true" if args.file_invariants else "")
    call("POST", f"{args.duel}/api/matches/{match}/playtest/0?{query}")
    folder = os.path.join(args.root, match)
    write_folder(args, os.path.join(folder, "play"), match, "play")
    write_folder(args, os.path.join(folder, "audit"), match, "audit")
    return match, folder


def status_of(args, match):
    return next((x for x in call("GET", f"{args.duel}/api/matches") if x.get("id") == match), None)


def session_of(args, match):
    try:
        return call("GET", f"{args.duel}/api/matches/{match}/playtest/0")
    except RuntimeError:
        return None


def task_for(args, role, match, folder, mine, theirs, say):
    if role == "play":
        prompt = f"Play the game: you're seat 0 with {mine} against the Search bot with {theirs}. Start with next_decision."
        return adapters.Task("play", os.path.join(folder, "play"), prompt_file("play.md"), prompt, f"{args.duel}/mcp", match, 0,
                             args.player_model, args.player_effort, args.max_turns, args.timeout, say)
    prompt = f"Audit the game just played in match {match} ({mine}, the playtester, against the Search bot with {theirs}). Start with audit_bundle part=1."
    return adapters.Task("audit", os.path.join(folder, "audit"), prompt_file("audit.md"), prompt, f"{args.duel}/mcp", match, 0,
                         args.auditor_model, args.auditor_effort, args.max_turns, args.timeout, say)


def usage(result):
    return None if result is None else {"status": result.status, "error": result.error, "seconds": round(result.seconds), "turns": result.turns,
                                        "inputTokens": result.input_tokens, "cacheReadTokens": result.cache_read_tokens,
                                        "cacheWriteTokens": result.cache_write_tokens, "outputTokens": result.output_tokens,
                                        "costUsd": result.cost_usd, "text": (result.text or "")[-1500:]}


def reports_for(args, match):
    try:
        return [r for r in call("GET", f"{args.duel}/api/reports") if r.get("matchId") == match]
    except RuntimeError:
        return []


def play_game(args, mine, theirs, say):
    match, folder = setup_game(args, mine, theirs)
    say(f"match {match}: {mine} vs {theirs} (Search); folder {folder}")
    manifest = {"match": match, "duel": args.duel, "mine": mine, "theirs": theirs, "batch": args.batch, "player": args.player,
                "playerModel": args.player_model, "playerEffort": args.player_effort, "auditor": None if args.no_audit else args.auditor,
                "auditorModel": args.auditor_model, "auto": args.auto, "stops": args.stops, "stretch": args.stretch,
                "startedUtc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}
    player = adapters.make(args.player)
    played = player.run(task_for(args, "play", match, folder, mine, theirs, say))
    # Each stretch of play (--stretch turns) in a fresh context, until the game ends; a player that stopped early without
    # playing on (a crash, a turn limit) is started again a few times.
    stretches, stalled = 1, 0
    shown = (session_of(args, match) or {}).get("decisionsShown", 0)
    while stretches < args.max_stretches:
        status = status_of(args, match)
        if not status or status.get("phase") != "playing" or played.status == "unavailable":
            break
        now = (session_of(args, match) or {}).get("decisionsShown", 0)
        stalled = stalled + 1 if now == shown or played.status != "ok" else 0
        shown = now
        if stalled > args.retries:
            say(f"the player stopped making progress ({played.status}{': ' + played.error if played.error else ''}); giving up on the game")
            break
        if stalled:
            say(f"the game isn't over ({played.status}{': ' + played.error if played.error else ''}); starting the player again")
        more = task_for(args, "play", match, folder, mine, theirs, say)
        more.prompt = (f"Continue the game: you're seat 0 with {mine} against the Search bot with {theirs}. Your notes so far are kept. "
                       "Call next_decision: it shows the whole board, then play on.")
        played = merge(played, player.run(more))
        stretches += 1
    manifest["stretches"] = stretches
    status = status_of(args, match) or {}
    manifest["play"] = usage(played)
    manifest["result"] = status.get("games")
    say(f"played: {status.get('phase')}, {played.status}, {played.seconds / 60:.1f} min, {played.total_input + played.output_tokens:,} tokens")
    if status.get("phase") == "playing":
        # Never left running: a game the agent couldn't finish is stopped and still audited as far as it got.
        call("POST", f"{args.duel}/api/matches/{match}/playtest/0?mode=stop")
    audited = None
    if not args.no_audit:
        audited = adapters.make(args.auditor).run(task_for(args, "audit", match, folder, mine, theirs, say))
        manifest["audit"] = usage(audited)
        say(f"audited: {audited.status}, {audited.seconds / 60:.1f} min, {audited.total_input + audited.output_tokens:,} tokens")
    finish(args, match, folder, manifest, say)
    return manifest


def merge(a, b):
    return adapters.Result(b.status, b.text or a.text, a.input_tokens + b.input_tokens, a.cache_read_tokens + b.cache_read_tokens,
                           a.cache_write_tokens + b.cache_write_tokens, a.output_tokens + b.output_tokens,
                           None if a.cost_usd is None and b.cost_usd is None else (a.cost_usd or 0) + (b.cost_usd or 0),
                           a.turns + b.turns, a.seconds + b.seconds, b.error)


def finish(args, match, folder, manifest, say):
    session = session_of(args, match) or {}
    manifest["server"] = {k: session.get(k) for k in ("protocol", "seed", "logs", "currentLog", "autoAnswered", "decisionsShown", "tools")}
    manifest["notes"] = session.get("notes")
    manifest["invariants"] = session.get("invariants")
    manifest["reports"] = [{"file": r["file"], "title": r["title"], "category": r["category"], "source": r.get("source")} for r in reports_for(args, match)]
    manifest["finishedUtc"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
    with open(os.path.join(folder, "game.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    call("POST", f"{args.duel}/api/matches/{match}/playtest/0?mode=stop")
    chars = sum(v.get("chars", 0) for v in (session.get("tools") or {}).values())
    say(f"done: {len(manifest['reports'])} report(s), {len(manifest['notes'] or [])} note(s), {len(manifest['invariants'] or [])} invariant finding(s), "
        f"{chars:,} characters of tool output; {os.path.join(folder, 'game.json')}")
    for r in manifest["reports"]:
        say(f"  [{r['category']}] {r['title']} ({r['file']})")


def audit_only(args):
    status = status_of(args, args.match)
    if status is None:
        raise SystemExit(f"No match {args.match} on {args.duel} (an audit needs the match still loaded: the bot's plans live there).")
    folder = os.path.join(args.root, args.match)
    write_folder(args, os.path.join(folder, "audit"), args.match, "audit")
    seats = status["seats"]
    manifest_path = os.path.join(folder, "game.json")
    manifest = json.load(open(manifest_path, encoding="utf-8")) if os.path.exists(manifest_path) else {"match": args.match, "duel": args.duel}
    result = adapters.make(args.auditor).run(task_for(args, "audit", args.match, folder, seats[0]["deckId"], seats[1]["deckId"], print))
    manifest["audit"] = usage(result)
    manifest["auditor"], manifest["auditorModel"] = args.auditor, args.auditor_model
    print(f"audited: {result.status}{': ' + result.error if result.error else ''}, {result.seconds / 60:.1f} min")
    finish(args, args.match, folder, manifest, print)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("command", choices=["run", "setup", "audit", "stop", "adapters"])
    parser.add_argument("match", nargs="?")
    parser.add_argument("--games", type=int, default=1)
    parser.add_argument("--parallel", type=int, default=0, help="games at once (default: all of them)")
    parser.add_argument("--player", default="claude-code", help=f"the playing agent's adapter: {', '.join(adapters.ADAPTERS)}")
    parser.add_argument("--player-model", default=None)
    parser.add_argument("--player-effort", default="low", help="the player's reasoning effort (playing well counts for nothing)")
    parser.add_argument("--auditor", default=None, help="the auditing agent's adapter (default: the player's)")
    parser.add_argument("--auditor-model", default=None)
    parser.add_argument("--auditor-effort", default=None)
    parser.add_argument("--no-audit", action="store_true")
    parser.add_argument("--auto", default="trivial", choices=["trivial", "off"], help="decisions with one possible answer: answered by the server (trivial) or asked")
    parser.add_argument("--file-invariants", action="store_true", help="file the invariant checks' high-confidence findings as reports as they're found")
    parser.add_argument("--max-turns", type=int, default=600)
    parser.add_argument("--timeout", type=int, default=5400, help="seconds per phase")
    parser.add_argument("--retries", type=int, default=2, help="times a player that stopped mid-game without progress is started again")
    parser.add_argument("--stretch", type=int, default=4, help="turns of play per agent context (0: the whole game in one; fresh contexts keep each call small)")
    parser.add_argument("--max-stretches", type=int, default=80)
    parser.add_argument("--stops", default="lean", choices=["lean", "full"], help="lean: no priority stops on the opponent's turn unless it puts something on the stack, none after your own spells; full: the duel screen's stops")
    parser.add_argument("--batch", type=int, default=None, help="seed for the deck choice (the playtest loop's batch number)")
    parser.add_argument("--seed", type=int, default=None, help="the match's seed (shuffles, who starts)")
    parser.add_argument("--mine", default=None)
    parser.add_argument("--theirs", default=None)
    parser.add_argument("--tag", action="append", default=[])
    parser.add_argument("--any-tag", action="append", default=[])
    parser.add_argument("--duel", default=os.environ.get("DUEL_URL", "http://localhost:5385"))
    parser.add_argument("--root", default=os.path.join(os.environ.get("LOCALAPPDATA", "."), "MTGDuel", "playtests"), help="where the games' folders go")
    args = parser.parse_args()
    args.duel = args.duel.rstrip("/")
    args.auditor = args.auditor or args.player
    sys.stdout.reconfigure(encoding="utf-8")

    if args.command == "adapters":
        for name in adapters.ADAPTERS:
            ok, why = adapters.make(name).available()
            print(f"{name}: {'available' if ok else 'unavailable: ' + why}")
        return
    if args.command == "stop":
        call("POST", f"{args.duel}/api/matches/{args.match}/playtest/0?mode=stop")
        return
    if args.command == "audit":
        if not args.match:
            raise SystemExit("audit needs the match id.")
        audit_only(args)
        return
    if args.command == "setup":
        # Matches for agents the runner doesn't start (a harness's own sub-agents): each folder's PROMPT.md is the whole
        # brief, for an agent with a shell; audit each game afterwards with `playtest.py audit MATCH`. Such an agent plays
        # the whole game in one context: no stretches.
        args.stretch = 0
        for mine, theirs in pairings(args):
            match, folder = setup_game(args, mine, theirs)
            play = os.path.join(folder, "play")
            task = task_for(args, "play", match, folder, mine, theirs, print)
            with open(os.path.join(play, "PROMPT.md"), "w", encoding="utf-8") as f:
                f.write(f"Your working folder is {play.replace(chr(92), '/')}: cd there first and run every duel command from it.\n\n"
                        f"{task.system}\n\n{adapters.CLI_HINT}\n\n{task.prompt.replace('Start with next_decision.', 'Start with `./duel next`.')}\n")
            print(json.dumps({"match": match, "mine": mine, "theirs": theirs, "prompt": os.path.join(play, "PROMPT.md").replace(chr(92), "/")}, ensure_ascii=False))
        print("Start one agent per match with: \"Read <prompt> and follow it exactly: you are a playtester playing one duel game through the "
              "`duel` command in the working folder it names.\" When it reports, run: playtest.py audit <match>")
        return

    for name in {args.player, args.auditor if not args.no_audit else args.player}:
        ok, why = adapters.make(name).available()
        if not ok:
            raise SystemExit(f"The {name} adapter can't run here: {why}")
    games = pairings(args)
    lock = threading.Lock()
    stop = os.path.join(HERE, "STOP")

    def one(number, mine, theirs):
        def say(text=""):
            with lock:
                for line in str(text).splitlines() or [""]:
                    print(f"[{number}] {line}", flush=True)
        if os.path.exists(stop):
            say("STOP file found: no more games.")
            return None
        try:
            return play_game(args, mine, theirs, say)
        except Exception as error:  # one game's failure doesn't end the batch
            say(f"game failed: {error!r}")
            return None

    with concurrent.futures.ThreadPoolExecutor(max_workers=args.parallel or len(games)) as pool:
        futures = []
        for number, (mine, theirs) in enumerate(games, 1):
            futures.append(pool.submit(one, number, mine, theirs))
            time.sleep(2)
        done = [f.result() for f in futures]
    finished = [m for m in done if m]
    reports = sum(len(m["reports"]) for m in finished)
    print(f"batch done: {len(finished)} of {len(games)} games, {reports} report(s).")


if __name__ == "__main__":
    main()

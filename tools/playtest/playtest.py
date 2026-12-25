"""Playtest runner: AI agents play debug games against the Search bot on the duel server, then audit them for bugs.

Each game: a debug match (seat 0 played from outside, seat 1 the Search bot), a working folder, then two phases, each
handed to an agent adapter (adapters.py) with the duel tools (PROTOCOL.md):
  1. play: the playing agent plays the game to its end, noting suspicions (note) as it goes. Cheap.
  2. audit: a separate agent (possibly another model) reads the whole game once (audit_bundle: the notes, the server's
     invariant findings, every card's text, the turn-by-turn digest) and files reports.
The runner then writes game.json (decks, seed, log, adapters and models, tokens, the server's count of tool output,
reports filed) in the game's folder and prints a summary line.

    playtest.py run [--games 5|0] [--parallel 5] [--player claude-code] [--player-model sonnet]
                    [--auditor claude-code] [--auditor-model opus] [--no-audit] [--batch 1024] [--duel URL]
                    [--orchestrator NAME] ...      --games 0 plays until stopped
    playtest.py setup [--mine LIB_ID --theirs LIB_ID]     a match and its folder, as JSON (to play by hand or by a sub-agent)
    playtest.py audit MATCH [--auditor ...]               audit a game played already
    playtest.py audit-run --run-id ID                     audit the games a bulk-audit state file lists (the dashboard's "Audit all")
    playtest.py stop MATCH                                end a match's external playtest
    playtest.py stop-run RUN_ID [--now]                   a run finishes its games and stops (--now: the server ends it at once)
    playtest.py adapters [--json]                         which adapters can run here
    playtest.py orchestrator --name NAME [--platform claude-code --model opus] [--activity "fixing round 1024"] [--off]
                                                          register or heartbeat an orchestrator on the dashboard

Runs: each `run` is a run with an id, its state in the runs folder (<id>.json: settings, who started it, each game's
phase), which the duel server's playtest dashboard (#/playtest) reads; a file <id>.stop there stops it ("finish": no more
games; "now": at once). The dashboard starts runs the same way. A run started by an orchestrating agent says so with
--orchestrator NAME (or PLAYTEST_ORCHESTRATOR). --resume picks up a run whose runner was lost (the server does it after a
restart). The runner waits out a server restart (a publish) rather than failing.

Decks: by default two random playable library decks (40+ main-deck cards, not Commander or Brawl); --batch N picks them
with seed N (the playtest loop's batch number); --mine/--theirs name them; --tag/--any-tag filter the library.
"""
import argparse
import json
import os
import random
import socket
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
# How long a call waits out a server that isn't answering (a publish restarts it), in seconds.
SERVER_WAIT = 300


def now_utc():
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())


def prompt_file(name):
    with open(os.path.join(HERE, "prompts", name), encoding="utf-8") as f:
        return f.read().strip()


def call(method, url, body=None, timeout=60, wait=None):
    """A JSON call to the duel server; a server that isn't answering (restarting) is waited for, up to SERVER_WAIT seconds."""
    data = json.dumps(body).encode("utf-8") if body is not None else None
    deadline = time.time() + (SERVER_WAIT if wait is None else wait)
    while True:
        request = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(request, timeout=timeout) as response:
                text = response.read().decode("utf-8")
                return json.loads(text) if text.strip() else None
        except urllib.error.HTTPError as e:
            # 502/503: a proxy or the server starting; anything else is the answer.
            if e.code in (502, 503) and time.time() < deadline:
                time.sleep(5)
                continue
            raise RuntimeError(f"{method} {url}: {e.code} {e.read().decode('utf-8', 'replace')[:500]}")
        except (urllib.error.URLError, ConnectionError, socket.timeout, TimeoutError) as e:
            if time.time() >= deadline:
                raise RuntimeError(f"{method} {url}: the server isn't answering ({e})")
            time.sleep(5)


def library(args):
    """Playable library decks of 40+ cards, not Commander, Brawl or unknown format, filtered by --tag and --any-tag."""
    query = "&".join([f"tag={urllib.parse.quote(t)}" for t in args.tag] + [f"any={urllib.parse.quote(t)}" for t in args.any_tag] + ["playable=true"])
    found = call("GET", f"{args.duel}/api/library?{query}", timeout=900)
    decks = found["decks"] if isinstance(found, dict) else found
    return sorted(d["id"] for d in decks if d.get("mainCount", 0) >= 40 and not d.get("problems")
                  and (d.get("format") or "None") not in ("commander", "brawl", "unknown", "None")
                  and not {"commander", "brawl"} & set(d.get("tags") or []))


class Decks:
    """The pairs of decks the games play, drawn as they're needed (a run until stopped has no end), seeded by --batch."""

    def __init__(self, args, skip=0):
        self.args = args
        self.lock = threading.Lock()
        self.ok = None
        self.rng = random.Random(args.batch) if args.batch is not None else random.Random()
        self.used = set()
        self.pairs = []
        for _ in range(skip):  # a resumed run's games already played take the same draws
            self.next()

    def next(self):
        with self.lock:
            if self.args.mine and self.args.theirs:
                return self.args.mine, self.args.theirs
            if self.args.decks:
                # Rounds: the bot plays each deck once a round, always against another of them.
                if not self.pairs:
                    ids = sorted(self.args.decks.split(","))
                    if len(ids) < 2:
                        raise SystemExit("--decks needs at least two decks.")
                    ring = self.rng.sample(ids, len(ids))
                    step = self.rng.randrange(1, len(ids))
                    self.pairs = [(ring[(i + step) % len(ring)], deck) for i, deck in enumerate(ring)]
                return self.pairs.pop(0)
            if self.ok is None:
                self.ok = library(self.args)
                if len(self.ok) < 2:
                    raise SystemExit("Fewer than two playable decks in the library.")
            fresh = [d for d in self.ok if d not in self.used]
            if len(fresh) < 2:  # every deck played: start again
                self.used.clear()
                fresh = self.ok
            mine, theirs = self.rng.sample(fresh, 2)
            self.used.update((mine, theirs))
            return mine, theirs


def write_folder(args, folder, match, role):
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "duel.env"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"DUEL_URL={args.duel}\nDUEL_MATCH={match}\nDUEL_SEAT=0\nDUEL_ROLE={role}\n")
    with open(os.path.join(folder, "duel"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f'#!/bin/sh\nexec "{PYTHON}" -I -X utf8 "{os.path.join(HERE, "duel.py").replace(chr(92), "/")}" "$@"\n')
    # Windows shells without sh (cmd, PowerShell): duel.cmd.
    with open(os.path.join(folder, "duel.cmd"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write(f'@"{PYTHON}" -I -X utf8 "{os.path.join(HERE, "duel.py")}" %*\n')


def model_of(adapter_name, model):
    """The model a role runs on: as given, or the adapter's own default when it knows it."""
    if model:
        return model
    try:
        return adapters.make(adapter_name).default_model
    except SystemExit:
        return None


def setup_game(args, mine, theirs):
    """A debug match with seat 0 played from outside, and its folder (play/ and audit/ working folders)."""
    setup = {"seats": [{"name": "Playtester", "human": True, "bot": None, "deckId": mine},
                       {"name": "Search", "human": False, "bot": {"kind": "search", "settings": dict(x.split("=", 1) for x in args.bot)}, "deckId": theirs}],
             "bestOf": 1, "debug": True}
    if args.seed is not None:
        setup["seed"] = args.seed
    match = call("POST", f"{args.duel}/api/matches", setup)["id"]
    query = {"mode": "external", "auto": args.auto, "stops": args.stops, "stretch": args.stretch}
    if args.file_invariants:
        query["fileInvariants"] = "true"
    # Who plays and audits it, so the reports they file say so.
    for role, adapter, model, effort in (("player", args.player, args.player_model, args.player_effort),
                                         ("auditor", None if args.no_audit else args.auditor, args.auditor_model, args.auditor_effort)):
        if adapter:
            query[role] = adapter
            if model_of(adapter, model):
                query[role + "Model"] = model_of(adapter, model)
            if effort:
                query[role + "Effort"] = effort
    if getattr(args, "run_id", None):
        query["run"] = args.run_id
    call("POST", f"{args.duel}/api/matches/{match}/playtest/0?{urllib.parse.urlencode(query)}")
    folder = os.path.join(args.root, match)
    write_folder(args, os.path.join(folder, "play"), match, "play")
    write_folder(args, os.path.join(folder, "audit"), match, "audit")
    return match, folder


def stop_match(args, match):
    """Ends a match's external playtest; a match the server no longer has (it ended and the server restarted) is fine."""
    try:
        call("POST", f"{args.duel}/api/matches/{match}/playtest/0?mode=stop")
    except RuntimeError as error:
        if "404" not in str(error):
            raise


def status_of(args, match):
    return next((x for x in call("GET", f"{args.duel}/api/matches") if x.get("id") == match), None)


def status_or_lost(args, match):
    """The match's status; a match the server doesn't list is waited for (after a restart it resumes its matches by
    replaying their logs, which takes a while), then taken as lost: the game fails rather than being audited as played."""
    deadline = time.time() + SERVER_WAIT
    while (status := status_of(args, match)) is None:
        if time.time() > deadline:
            raise RuntimeError(f"the server lost match {match} (restarted without it)")
        time.sleep(10)
    return status


def session_of(args, match):
    try:
        return call("GET", f"{args.duel}/api/matches/{match}/playtest/0")
    except RuntimeError:
        return None


def task_for(args, role, match, folder, mine, theirs, say):
    if role == "play":
        prompt = f"Play the game: you're seat 0 with {mine} against the Search bot with {theirs}. Start with next_decision."
        return adapters.Task("play", os.path.join(folder, "play"), prompt_file("play-win.md" if args.goal == "win" else "play.md"), prompt, f"{args.duel}/mcp", match, 0,
                             args.player_model, args.player_effort, args.max_turns, args.timeout, say)
    prompt = f"Audit the game just played in match {match} ({mine}, the playtester, against the Search bot with {theirs}). Start with audit_bundle part=1."
    return adapters.Task("audit", os.path.join(folder, "audit"), prompt_file("review.md" if args.goal == "win" else "audit.md"), prompt, f"{args.duel}/mcp", match, 0,
                         args.auditor_model, args.auditor_effort, args.max_turns, args.timeout, say)


def usage(result):
    return None if result is None else {"status": result.status, "error": result.error, "seconds": round(result.seconds), "turns": result.turns,
                                        "inputTokens": result.input_tokens, "cacheReadTokens": result.cache_read_tokens,
                                        "cacheWriteTokens": result.cache_write_tokens, "outputTokens": result.output_tokens,
                                        "costUsd": result.cost_usd, "model": result.model, "text": (result.text or "")[-1500:]}


def reports_for(args, match):
    try:
        return [r for r in call("GET", f"{args.duel}/api/reports") if r.get("matchId") == match]
    except RuntimeError:
        return []


class Run:
    """
    A run's state file in the runs folder, which the dashboard reads: written whole (a rename) on every change and every
    20 seconds as a heartbeat. The stop file beside it ends the run: "finish" starts no more games, "now" ends at once.
    """

    def __init__(self, args, state):
        self.args = args
        self.state = state
        self.lock = threading.RLock()
        self.path = os.path.join(args.runs, f"{state['id']}.json")
        self.stop_path = os.path.join(args.runs, f"{state['id']}.stop")
        self.beating = True

    @classmethod
    def start(cls, args):
        os.makedirs(args.runs, exist_ok=True)
        if args.resume:
            path = os.path.join(args.runs, f"{args.run_id}.json")
            with open(path, encoding="utf-8") as f:
                state = json.load(f)
            settings = state.get("settings") or {}
            # The run's own settings, not this command line's (the server resumes it with only --resume).
            for key, name in (("games", "games"), ("parallel", "parallel"), ("player", "player"), ("playerModel", "player_model"),
                              ("playerEffort", "player_effort"), ("auditor", "auditor"), ("auditorModel", "auditor_model"),
                              ("auditorEffort", "auditor_effort"), ("noAudit", "no_audit"), ("batch", "batch"), ("stops", "stops"), ("stretch", "stretch"),
                              ("goal", "goal"), ("decks", "decks"), ("bot", "bot")):
                if key in settings and settings[key] is not None:
                    setattr(args, name, settings[key])
            args.auditor = args.auditor or args.player
            if state.get("root"):
                args.root = state["root"]
            state.update({"pid": os.getpid(), "status": "running", "finishedUtc": None})
            state.setdefault("events", []).append({"atUtc": now_utc(), "text": f"runner {os.getpid()} took it up again"})
            for game in state.get("games") or []:
                if game.get("phase") in ("setup", "playing", "auditing"):
                    game.update({"phase": "interrupted", "finishedUtc": now_utc(), "error": "the runner was lost"})
        else:
            by = {"kind": args.started_by, "name": args.started_by_name}
            if args.orchestrator:
                by = {"kind": "orchestrator", "name": args.orchestrator}
            state = {"id": args.run_id, "pid": os.getpid(), "duel": args.duel, "root": args.root, "startedBy": by,
                     "settings": {"games": args.games, "parallel": args.parallel or (args.games or 1), "player": args.player, "playerModel": model_of(args.player, args.player_model),
                                  "playerEffort": args.player_effort, "auditor": args.auditor, "auditorModel": None if args.no_audit else model_of(args.auditor, args.auditor_model),
                                  "auditorEffort": args.auditor_effort, "noAudit": args.no_audit, "batch": args.batch, "stops": args.stops,
                                  "stretch": args.stretch, "resume": not args.no_resume, "tags": args.tag + args.any_tag,
                                  "goal": args.goal, "decks": args.decks, "bot": args.bot},
                     "status": "running", "startedUtc": now_utc(), "updatedUtc": now_utc(), "games": [], "events": [],
                     "log": args.log}
            if os.path.exists(os.path.join(args.runs, f"{args.run_id}.json")):
                # Started by the dashboard, which wrote a first state: keep its events.
                try:
                    with open(os.path.join(args.runs, f"{args.run_id}.json"), encoding="utf-8") as f:
                        written = json.load(f)
                    state["events"] = written.get("events") or []
                    state["startedUtc"] = written.get("startedUtc") or state["startedUtc"]
                except (OSError, json.JSONDecodeError):
                    pass
        run = cls(args, state)
        run.save()
        threading.Thread(target=run.heartbeat, daemon=True).start()
        return run

    def save(self):
        with self.lock:
            self.state["updatedUtc"] = now_utc()
            temporary = self.path + f".{os.getpid()}.tmp"
            with open(temporary, "w", encoding="utf-8") as f:
                json.dump(self.state, f, indent=2, ensure_ascii=False)
            for attempt in range(10):
                try:
                    os.replace(temporary, self.path)
                    return
                except PermissionError:  # a reader has it open for a moment
                    time.sleep(0.1 * (attempt + 1))

    def heartbeat(self):
        while self.beating:
            time.sleep(20)
            stop = self.stop_requested()
            if self.beating:
                with self.lock:
                    # Asked to finish: shown as stopping (the server wrote that, but this process's state is what's saved).
                    if stop == "finish" and self.state.get("status") == "running":
                        self.state["status"] = "stopping"
                    self.save()
            if stop == "now":
                # The server ends the process tree; if it couldn't, end here.
                print("stopped at once (stop file)", flush=True)
                os._exit(3)

    def stop_requested(self):
        if os.path.exists(os.path.join(HERE, "STOP")):
            return "finish"
        try:
            with open(self.stop_path, encoding="utf-8") as f:
                return f.read().strip() or "finish"
        except OSError:
            return None

    def event(self, text):
        with self.lock:
            self.state.setdefault("events", []).append({"atUtc": now_utc(), "text": text})
            self.save()

    def counted(self):
        """Games that count toward the total: all but those a restart or a stop lost."""
        return sum(1 for g in self.state["games"] if g.get("phase") not in ("interrupted", "stopped"))

    def add_game(self, mine, theirs):
        with self.lock:
            number = max([g["number"] for g in self.state["games"]] + [0]) + 1
            self.state["games"].append({"number": number, "match": None, "mine": mine, "theirs": theirs, "phase": "setup",
                                        "startedUtc": now_utc(), "finishedUtc": None, "reports": 0, "error": None})
            self.save()
            return number

    def update_game(self, number, **changes):
        with self.lock:
            for game in self.state["games"]:
                if game["number"] == number:
                    game.update(changes)
                    if changes.get("phase") in ("done", "failed", "stopped", "interrupted"):
                        game["finishedUtc"] = now_utc()
            self.save()

    def finish(self, status):
        with self.lock:
            self.beating = False
            self.state["status"] = status
            self.state["finishedUtc"] = now_utc()
            self.save()


def play_game(args, mine, theirs, say, run=None, number=None):
    def phase(name, **more):
        if run:
            run.update_game(number, phase=name, **more)

    match, folder = setup_game(args, mine, theirs)
    say(f"match {match}: {mine} vs {theirs} (Search); folder {folder}")
    phase("playing", match=match)
    manifest = {"match": match, "duel": args.duel, "run": getattr(args, "run_id", None), "mine": mine, "theirs": theirs, "batch": args.batch,
                "player": args.player, "playerModel": model_of(args.player, args.player_model), "playerEffort": args.player_effort,
                "auditor": None if args.no_audit else args.auditor, "auditorModel": None if args.no_audit else model_of(args.auditor, args.auditor_model),
                "auditorEffort": args.auditor_effort, "auto": args.auto, "stops": args.stops, "stretch": args.stretch, "goal": args.goal, "bot": args.bot,
                "startedUtc": now_utc()}
    player = adapters.make(args.player)
    played = player.run(task_for(args, "play", match, folder, mine, theirs, say))
    # Each stretch of play (--stretch turns) in a fresh context, until the game ends; a player that stopped early without
    # playing on (a crash, a turn limit) is started again a few times.
    stretches, stalled, shown = 1, 0, 0
    while stretches < args.max_stretches:
        status = status_or_lost(args, match)
        if status.get("phase") != "playing" or played.status == "unavailable":
            break
        if run and run.stop_requested() == "now":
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
    status = status_or_lost(args, match)
    manifest["play"] = usage(played)
    manifest["result"] = status.get("games")
    say(f"played: {status.get('phase')}, {played.status}, {played.seconds / 60:.1f} min, {played.total_input + played.output_tokens:,} tokens")
    if status.get("phase") == "playing":
        # Never left running: a game the agent couldn't finish is stopped and still audited as far as it got.
        stop_match(args, match)
    audited = None
    if not args.no_audit:
        phase("auditing")
        audited = adapters.make(args.auditor).run(task_for(args, "audit", match, folder, mine, theirs, say))
        manifest["audit"] = usage(audited)
        say(f"audited: {audited.status}, {audited.seconds / 60:.1f} min, {audited.total_input + audited.output_tokens:,} tokens")
    finish(args, match, folder, manifest, say)
    phase("done", reports=len(manifest["reports"]))
    return manifest


def merge(a, b):
    return adapters.Result(b.status, b.text or a.text, a.input_tokens + b.input_tokens, a.cache_read_tokens + b.cache_read_tokens,
                           a.cache_write_tokens + b.cache_write_tokens, a.output_tokens + b.output_tokens,
                           None if a.cost_usd is None and b.cost_usd is None else (a.cost_usd or 0) + (b.cost_usd or 0),
                           b.model or a.model, a.turns + b.turns, a.seconds + b.seconds, b.error)


def finish(args, match, folder, manifest, say):
    session = session_of(args, match) or {}
    manifest["server"] = {k: session.get(k) for k in ("protocol", "seed", "logs", "currentLog", "autoAnswered", "decisionsShown", "tools")}
    manifest["notes"] = session.get("notes")
    manifest["invariants"] = session.get("invariants")
    manifest["reports"] = [{"file": r["file"], "title": r["title"], "category": r["category"], "source": r.get("source")} for r in reports_for(args, match)]
    manifest["finishedUtc"] = now_utc()
    with open(os.path.join(folder, "game.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    stop_match(args, match)
    chars = sum(v.get("chars", 0) for v in (session.get("tools") or {}).values())
    say(f"done: {len(manifest['reports'])} report(s), {len(manifest['notes'] or [])} note(s), {len(manifest['invariants'] or [])} invariant finding(s), "
        f"{chars:,} characters of tool output; {os.path.join(folder, 'game.json')}")
    for r in manifest["reports"]:
        say(f"  [{r['category']}] {r['title']} ({r['file']})")


def audit_only(args):
    try:
        audit_match(args, args.match, print)
    except LookupError as error:
        raise SystemExit(str(error))


def audit_match(args, match, say):
    """Audits a game played already (its match still loaded on the server) and rewrites its game.json; the audit's Result.
    LookupError: the server doesn't have the match."""
    status = status_of(args, match)
    if status is None:
        raise LookupError(f"No match {match} on {args.duel} (an audit needs the match still loaded: the bot's plans live there).")
    folder = os.path.join(args.root, match)
    write_folder(args, os.path.join(folder, "audit"), match, "audit")
    seats = status["seats"]
    manifest_path = os.path.join(folder, "game.json")
    manifest = json.load(open(manifest_path, encoding="utf-8")) if os.path.exists(manifest_path) else {"match": match, "duel": args.duel}
    # Name the auditor on the session, so its reports say who filed them.
    query = {"mode": "external", "auditor": args.auditor}
    if model_of(args.auditor, args.auditor_model):
        query["auditorModel"] = model_of(args.auditor, args.auditor_model)
    if args.auditor_effort:
        query["auditorEffort"] = args.auditor_effort
    try:
        call("POST", f"{args.duel}/api/matches/{match}/playtest/0?{urllib.parse.urlencode(query)}")
    except RuntimeError:
        pass
    result = adapters.make(args.auditor).run(task_for(args, "audit", match, folder, seats[0]["deckId"], seats[1]["deckId"], say))
    manifest["audit"] = usage(result)
    manifest["auditor"], manifest["auditorModel"], manifest["auditorEffort"] = args.auditor, model_of(args.auditor, args.auditor_model), args.auditor_effort
    say(f"audited: {result.status}{': ' + result.error if result.error else ''}, {result.seconds / 60:.1f} min")
    finish(args, match, folder, manifest, say)
    return result, manifest


def audit_run(args):
    """
    A bulk audit the dashboard started: its state file (written by the server, kind "audit") lists the games to audit,
    each "queued"; they're audited `parallel` at a time with the run's auditor, each game's phase kept in the state file
    as a play run's are, until all are done or the stop file says stop. Not resumed after a server restart: the matches
    an audit needs don't outlive one.
    """
    with open(os.path.join(args.runs, f"{args.run_id}.json"), encoding="utf-8") as f:
        state = json.load(f)
    settings = state.get("settings") or {}
    args.auditor = settings.get("auditor") or args.auditor
    args.auditor_model, args.auditor_effort = settings.get("auditorModel"), settings.get("auditorEffort")
    args.root = state.get("root") or args.root
    state.update({"pid": os.getpid(), "status": "running", "finishedUtc": None})
    run = Run(args, state)
    run.save()
    threading.Thread(target=run.heartbeat, daemon=True).start()
    queue = [g for g in state.get("games") or [] if g.get("phase") == "queued"]
    ok, why = adapters.make(args.auditor).available()
    if not ok:
        run.event(f"the {args.auditor} adapter can't run here: {why}")
        for game in queue:
            run.update_game(game["number"], phase="failed", error=why)
        run.finish("failed")
        return
    lock = threading.Lock()
    failures = [0]
    print(f"audit run {args.run_id}: {len(queue)} game(s), {settings.get('parallel') or 1} at a time; auditor {args.auditor} "
          f"{model_of(args.auditor, args.auditor_model) or ''} {args.auditor_effort or ''}", flush=True)

    def take():
        with lock:
            if not queue or run.stop_requested() or failures[0] >= args.max_failures:
                return None
            return queue.pop(0)

    def worker(slot):
        time.sleep(2 * slot)
        while (game := take()) is not None:
            number, match = game["number"], game["match"]

            def say(text=""):
                with lock:
                    for line in str(text).splitlines() or [""]:
                        print(f"[{number} {match}] {line}", flush=True)
            run.update_game(number, phase="auditing", startedUtc=now_utc())
            try:
                result, manifest = audit_match(args, match, say)
                filed = sum(1 for r in manifest.get("reports") or [] if r.get("source") == "ai-audit")
                run.update_game(number, phase="done" if result.status == "ok" else "failed", reports=filed, error=result.error)
                failures[0] = 0 if result.status == "ok" else failures[0] + 1
            except Exception as error:  # one game's failure doesn't end the audit
                say(f"audit failed: {error!r}")
                failures[0] += 1
                run.update_game(number, phase="failed", error=repr(error)[:500])

    threads = [threading.Thread(target=worker, args=(slot,), daemon=True) for slot in range(max(1, settings.get("parallel") or 1))]
    for thread in threads:
        thread.start()
    for thread in threads:
        thread.join()
    stop = run.stop_requested()
    for game in queue:  # not reached: stopped, or too many failures
        run.update_game(game["number"], phase="stopped", error="the audit run stopped before it")
    status = "failed" if failures[0] >= args.max_failures else "stopped" if stop else "done"
    if status == "failed":
        run.event(f"{failures[0]} audits failed in a row: the run gave up")
    games = state["games"]
    run.finish(status)
    print(f"audit run {status}: {sum(1 for g in games if g['phase'] == 'done')} of {len(games)} audited, {sum(g.get('reports') or 0 for g in games)} report(s).", flush=True)


def adapters_listing(as_json):
    found = []
    for name in adapters.ADAPTERS:
        adapter = adapters.make(name)
        ok, why = adapter.available()
        default = adapter.default_model if ok else None
        models = ([default] if default else []) + [m for m in adapter.models if m != default]
        found.append({"name": name, "available": ok, "why": why, "models": models, "efforts": adapter.efforts, "effortNote": adapter.effort_note, "defaultModel": default})
    if as_json:
        print(json.dumps(found))
    else:
        for a in found:
            print(f"{a['name']}: {'available' if a['available'] else 'unavailable: ' + a['why']}")


def orchestrator(args):
    """Registers an orchestrator with the dashboard, or heartbeats it (every call is one), or signs it off (--off)."""
    if not args.name:
        raise SystemExit("orchestrator needs --name.")
    body = {"name": args.name, "platform": args.platform, "model": args.model, "activity": args.activity, "signOff": args.off}
    if args.stale_after:
        body["staleAfterSeconds"] = args.stale_after
    print(json.dumps(call("POST", f"{args.duel}/api/playtest/orchestrator", body, wait=10), ensure_ascii=False))


def run(args):
    """Plays the run's games, `parallel` at a time, until it has played `games` of them (0: until stopped)."""
    for name in {args.player, args.auditor if not args.no_audit else args.player}:
        ok, why = adapters.make(name).available()
        if not ok:
            raise SystemExit(f"The {name} adapter can't run here: {why}")
    state = Run.start(args)
    total = args.games
    parallel = args.parallel or (total or 1)
    decks = Decks(args, skip=len(state.state["games"]))
    lock = threading.Lock()
    failures = [0]
    print(f"run {args.run_id}: {'until stopped' if total == 0 else f'{total} game(s)'}, {parallel} at a time; "
          f"player {args.player} {model_of(args.player, args.player_model) or ''} {args.player_effort or ''}; "
          f"auditor {'none' if args.no_audit else f'{args.auditor} {model_of(args.auditor, args.auditor_model) or ""} {args.auditor_effort or ""}'}", flush=True)

    def take():
        """The next game to play (its number and decks), or None when the run has played enough or was told to stop."""
        with lock:
            if state.stop_requested() or failures[0] >= args.max_failures:
                return None
            if total and state.counted() >= total:
                return None
            mine, theirs = decks.next()
            return state.add_game(mine, theirs), mine, theirs

    def worker(slot):
        time.sleep(2 * slot)  # the games' starts spread out
        while True:
            taken = take()
            if taken is None:
                return
            number, mine, theirs = taken

            def say(text=""):
                with lock:
                    for line in str(text).splitlines() or [""]:
                        print(f"[{number}] {line}", flush=True)
            try:
                play_game(args, mine, theirs, say, state, number)
                failures[0] = 0
            except Exception as error:  # one game's failure doesn't end the run
                say(f"game failed: {error!r}")
                failures[0] += 1
                state.update_game(number, phase="failed", error=repr(error)[:500])

    threads = [threading.Thread(target=worker, args=(slot,), daemon=True) for slot in range(parallel)]
    for thread in threads:
        thread.start()
    for thread in threads:
        thread.join()
    stop = state.stop_requested()
    status = "failed" if failures[0] >= args.max_failures else "stopped" if stop else "done"
    if status == "failed":
        state.event(f"{failures[0]} games failed in a row: the run gave up")
    games = state.state["games"]
    reports = sum(g.get("reports") or 0 for g in games)
    state.finish(status)
    print(f"run {status}: {sum(1 for g in games if g['phase'] == 'done')} of {len(games)} games done, {reports} report(s).", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("command", choices=["run", "setup", "audit", "audit-run", "stop", "stop-run", "adapters", "orchestrator"])
    parser.add_argument("match", nargs="?")
    parser.add_argument("--games", type=int, default=1, help="games to play (0: until stopped)")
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
    parser.add_argument("--max-failures", type=int, default=3, help="games failing in a row (setup, an adapter erroring) that end a run")
    parser.add_argument("--stretch", type=int, default=None, help="turns of play per agent context (0: the whole game in one; fresh contexts keep each call small)")
    parser.add_argument("--max-stretches", type=int, default=80)
    parser.add_argument("--stops", default=None, choices=["lean", "full"], help="lean: no priority stops on the opponent's turn unless it puts something on the stack, none after your own spells; full: the duel screen's stops")
    parser.add_argument("--batch", type=int, default=None, help="seed for the deck choice (the playtest loop's batch number)")
    parser.add_argument("--seed", type=int, default=None, help="the match's seed (shuffles, who starts)")
    parser.add_argument("--goal", default="bugs", choices=["bugs", "win"], help="bugs: brisk play to find rules bugs (play.md, audit.md); "
                        "win: play to win and judge the bot's play (play-win.md, review.md), the whole game in one context with full stops; best at a higher effort")
    parser.add_argument("--decks", default=None, help="deck ids separated by commas: the bot plays each once a round, against another of them")
    parser.add_argument("--bot", action="append", default=[], metavar="NAME=VALUE", help="a setting of the Search bot (threads=6); may be given again")
    parser.add_argument("--mine", default=None)
    parser.add_argument("--theirs", default=None)
    parser.add_argument("--tag", action="append", default=[])
    parser.add_argument("--any-tag", action="append", default=[])
    parser.add_argument("--duel", default=os.environ.get("DUEL_URL", "http://localhost:5385"))
    parser.add_argument("--root", default=None, help="where the games' folders go (default: the server's playtests folder)")
    parser.add_argument("--runs", default=None, help="where run state files go (default: the server's runs folder)")
    parser.add_argument("--run-id", default=None, help="the run's id (default: a new one)")
    parser.add_argument("--resume", action="store_true", help="take up the run --run-id again from its state file (its own settings)")
    parser.add_argument("--no-resume", action="store_true", help="after a server restart that lost the runner, mark the run interrupted instead of resuming it")
    parser.add_argument("--started-by", default="cli", choices=["cli", "human", "orchestrator"])
    parser.add_argument("--started-by-name", default=None)
    parser.add_argument("--orchestrator", default=os.environ.get("PLAYTEST_ORCHESTRATOR"), help="the orchestrator starting this run (its registered name)")
    parser.add_argument("--log", default=None, help="write the output to this file (a run the server starts)")
    parser.add_argument("--json", action="store_true", help="adapters: as JSON")
    parser.add_argument("--now", action="store_true", help="stop-run: at once")
    parser.add_argument("--name", default=None, help="orchestrator: its name")
    parser.add_argument("--platform", default=None, help="orchestrator: what it runs on (claude-code, codex, …)")
    parser.add_argument("--model", default=None, help="orchestrator: its model")
    parser.add_argument("--activity", default=None, help="orchestrator: what it's doing now")
    parser.add_argument("--stale-after", type=int, default=None, help="orchestrator: seconds without a word before it's shown stale")
    parser.add_argument("--off", action="store_true", help="orchestrator: sign off")
    args = parser.parse_args()
    args.duel = args.duel.rstrip("/")
    args.auditor = args.auditor or args.player
    # A player who plays to win needs its instants on the bot's turn, and one mind for the whole game.
    args.stops = args.stops or ("full" if args.goal == "win" else "lean")
    args.stretch = args.stretch if args.stretch is not None else 0 if args.goal == "win" else 4
    if args.log:
        log = open(args.log, "a", encoding="utf-8", buffering=1)
        sys.stdout = sys.stderr = log
    elif sys.stdout is not None:
        sys.stdout.reconfigure(encoding="utf-8")

    if args.command == "adapters":
        adapters_listing(args.json)
        return
    if args.command == "orchestrator":
        orchestrator(args)
        return
    # Where the server keeps runs and games, unless told.
    if args.root is None or args.runs is None:
        try:
            config = call("GET", f"{args.duel}/api/playtest/config", wait=30) or {}
        except RuntimeError:
            config = {}
        base = os.path.join(os.environ.get("LOCALAPPDATA", "."), "MTGDuel")
        args.root = args.root or config.get("playtestsFolder") or os.path.join(base, "playtests")
        args.runs = args.runs or config.get("runsFolder") or os.path.join(base, "playtest-runs")
    if args.command == "stop":
        call("POST", f"{args.duel}/api/matches/{args.match}/playtest/0?mode=stop")
        return
    if args.command == "stop-run":
        if not args.match:
            raise SystemExit("stop-run needs the run id.")
        try:
            print(json.dumps(call("POST", f"{args.duel}/api/playtest/runs/{args.match}/stop?now={'true' if args.now else 'false'}", wait=10))["status"])
        except RuntimeError:
            # No server: the stop file still stops it.
            with open(os.path.join(args.runs, f"{args.match}.stop"), "w", encoding="utf-8") as f:
                f.write("now" if args.now else "finish")
            print("stop file written")
        return
    if args.command == "audit":
        if not args.match:
            raise SystemExit("audit needs the match id.")
        audit_only(args)
        return
    if args.command == "audit-run":
        if not args.run_id:
            raise SystemExit("audit-run needs --run-id (a state file the dashboard wrote).")
        audit_run(args)
        return
    if args.command == "setup":
        # Matches for agents the runner doesn't start (a harness's own sub-agents): each folder's PROMPT.md is the whole
        # brief, for an agent with a shell; audit each game afterwards with `playtest.py audit MATCH`. Such an agent plays
        # the whole game in one context: no stretches.
        args.stretch = 0
        decks = Decks(args)
        for _ in range(args.games):
            mine, theirs = decks.next()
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
    if args.resume and not args.run_id:
        raise SystemExit("--resume needs --run-id.")
    args.run_id = args.run_id or f"{time.strftime('%Y%m%d-%H%M%S', time.gmtime())}-{random.Random().getrandbits(16):04x}"
    run(args)


if __name__ == "__main__":
    main()

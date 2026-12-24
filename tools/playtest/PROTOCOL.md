# Playtest protocol (version 2.0)

How an AI agent plays a debug game against the duel server's bot, and how another audits it, whichever model or harness runs them. The duel server's MCP tools are the single source of truth: their descriptions carry the rules, so prompts stay short and model-neutral. `duel.py` (the command line) and the adapters' own loops list the tools from the server, so nothing here can drift from it.

## Endpoint, identity and roles

- MCP over streamable HTTP at `http://<server>/mcp` (the live service is `http://localhost:5385`).
- Which match and seat: the headers `X-Duel-Match` and `X-Duel-Seat`, or the URL's query (`/mcp?match=<id>&seat=0&role=play`) for clients that can't send headers.
- Role: `X-Duel-Role` header or `role=` query. It decides which tools `tools/list` shows:
  - `play`: `next_decision`, `decide`, `board`, `note`, `card`, `log`, `protocol`.
  - `audit`: `audit_bundle`, `notes`, `invariants`, `card`, `log`, `events`, `bot_decisions`, `decisions`, `reports`, `file_report`, `protocol`.
  - none: every tool (the duel screen's own assistant).
- `protocol` returns the version and the role's tools. The version changes when a tool's arguments or output change shape.

## Starting a playtest (HTTP)

- `POST /api/matches` with `{"seats": [{"name":"Playtester","human":true,"deckId":…}, {"name":"Search","human":false,"bot":{"kind":"search","settings":{}},"deckId":…}], "bestOf":1, "debug":true, "seed": optional}`.
- `POST /api/matches/{id}/playtest/{seat}?mode=external&auto=trivial|off&stops=full|lean&stretch=N&fileInvariants=true|false` puts the seat in external playtest mode; `mode=stop` ends it.
  - `auto=trivial` (default): the server answers decisions with only one possible answer (priority where passing is all the player can do, a choice of one, a number with one value, targets that must all be chosen and can't be backed out of, attacks or blocks with no creature able to). They're listed in the next result as `auto-answered for you: …`. `auto=off` asks the agent everything.
  - `stops=lean`: no priority stops on the opponent's turn unless it puts something on the stack the player could answer, and none right after the player's own spells; `full` (default) keeps the duel screen's stops and asks after the player's own spells too. Lean means fewer decisions, so fewer model calls.
  - `stretch=N`: after N turns the tools answer `STRETCH DONE: …` and the agent stops; the next call starts the next stretch with the whole board, so a fresh agent context can take over (the runner starts one per stretch). Each call's context stays small instead of growing with the whole game. `0` (default): the whole game in one.
  - `fileInvariants=true`: high-confidence invariant findings are filed as reports (source `invariant`) as they're found; otherwise they're only kept for the auditor.
  - `player=`, `playerModel=`, `playerEffort=`, `auditor=`, `auditorModel=`, `auditorEffort=` name the agents (platform, model, effort) and `run=` the runner's run; reports from the play and audit roles record their agent as `agent: {platform, model, effort, role}`, and the dashboard shows who plays each game. A later call with only `auditor…` (the runner does this before auditing) changes just those.
  - These settings are kept in the match's playtest folder (`session-seat<n>.json`), so a server restart resumes the seat with the same stops, stretch and agents.
- `GET /api/matches/{id}/playtest/{seat}`: the session: protocol version, auto mode, decisions shown and auto-answered, notes, invariant findings, the game logs and seed, and per role and tool the calls made and the characters returned (a model-independent measure of what the agents read).

## Playing (role `play`)

`next_decision(waitSeconds=60, full=false)` waits for the seat's next decision. `decide(seq, …)` answers one and returns the next. Both return text in this fixed form:

```
t5 Main1 (your turn)                      heading: turn, step, whose turn
-- t5 Main1                               a step marker when the log moves on
#121 Search casts Lightning Bolt targeting Grizzly Bears.   new log lines, "#<event index> <text>" (at most 60)
auto-answered for you: pass x3            decisions the server answered
you: life 20->18                          changed counts: life, poison, energy, library, the opponent's hand size
hand: +Forest #61 -Shock #40              your hand's changes
opp's graveyard +Lightning Bolt #52       graveyard arrivals
+ opp #50 Llanowar Elves 1/1 sick         a permanent entered
- you #45 Grizzly Bears -> Graveyard      a permanent left (to where, if you can see it)
~ you #33 Hill Giant 3/3 T dmg2           a permanent changed (shown as it is now)
stack (top first): Shock #40 (Spell, you) -> Search
DECISION seq=12 action: Your main phase.
 0: Pass
 3: Cast Shock (of #40)
answer: index
```

- `decide(seq, index=3, expect="Cast Shock")`: `expect` is the start of the chosen option's text. If the option at that index now says something else, the answer is refused with an error, so a stale index (from a list that changed after a land was played) can't pick another option.
- The first decision of a game, `full=true`, and the `board` tool show the whole board instead: `BOARD …`, each player's line (`you 20 life, hand 7, library 33, graveyard 0`), your hand, every permanent one per line, graveyards and exile by name, the stack.
- A permanent: `#id Name P/T [keywords] T sick dmgN counter:n atk(#target) blk#id on#id (limits) owner <who>`. `you` and `opp` are the two players.
- Decision kinds and the field each answer takes (the `answer:` line names it):
  - `action`: `index` (an option's number; passing is an option). Mana is paid automatically.
  - `targets`, `bottom`: `picks` (option numbers; `[]` for none), or `cancel=true` where the line says `or cancel`.
  - `attackers`: `picks`, and `at` (per pick, the `at N` defender it attacks; the player by default).
  - `blockers`: `picks` (each option is one blocker–attacker pair).
  - `choose`: `index`, or `name` where any card may be named.
  - `number`: `number` within the range shown.
  - `divide` (a creature's combat damage among the creatures it fights): `amounts`, one for each creature listed, in order, all of the damage together; left out, as suggested.
  - `mulligan`: `yes=true` keeps, `yes=false` mulligans. `yesno`: `yes`.
- A wrong answer is refused with the reason, and nothing is chosen. The result `GAME OVER: …` ends play; `STRETCH DONE: …` ends this agent's stretch.
- `note(text, logIndex)` records a suspicion in one line for the auditor (kept on the server in the match's playtest folder, `notes-seat0.jsonl`). The player doesn't investigate or file.

## Auditing (role `audit`)

- `audit_bundle(part=1)` returns `[part i of n]` and about 40,000 characters: a header (seats, decks, result), the playtester's notes, the invariant findings, then the game digest (every card's printed text; each turn's life, hands and permanents; the log; each spell or ability resolving with its targets and the changes it made). Built by replaying the game's log through the current engine.
- `notes`, `invariants`, `events(from)`, `bot_decisions`, `decisions`, `card(name, ir=false)`, `reports(count, search)` for detail.
- `file_report` files one bug (below).

## Reports

`file_report(category, title, logIndex, cards, expected, actual, description, force)`:
- `category`: `engine` (a rule or card text applied wrongly, or a legal play missing), `bot` (a clear misplay), `interface` (the text, options or log misleading).
- `title`: the card and the symptom. `logIndex`: the `#index` where it shows; it must be in the game's log. `cards`: the card names, separated by `;` (required for engine reports; each must be a card the corpus knows). `expected`: what the card text or rules say. `actual`: what happened. `description`: anything more.
- For playtest and audit roles the server refuses a report missing any of these, saying which, and refuses a likely duplicate of an open, reopened or not-a-bug report (same card in the title and similar words), naming it; `force=true` files it anyway. An addressed report coming back is filed (a regression).
- Saved as `%LocalAppData%/MTGDuel/reports/<stamp>-<match>-g<game>-t<turn>.json` with the whole state, the recent log and events, a copy of the game log up to that moment (`*.log.jsonl`), and `client.structured` = `{logIndex, cards, expected, actual}`. `source` is `ai-playtest` (play role), `ai-audit` (audit role) or `invariant` (the server's checks).
- An audit report is bound to the log line it cites rather than to the end of the game: its file name and `position` carry that line's turn and step, `position.logIndex` and `boundTo: "logIndex"`, `position.decisions` replays to the decision after it, and the log copy ends there (the state saved is still the game's end, which `stateIsFrom` says).

## Invariant checks

Run by the server at every decision of a playtested match, no AI. At priority only (704.3): a creature with 0 or less toughness (high), lethal damage on a creature that isn't indestructible and has no shield counter (medium), a player at 0 life or 10 poison who hasn't lost (medium), two legendary permanents with one name under one controller (medium), an aura attached to nothing (medium). At any decision: a card listed in two zones, or in a zone list it isn't in, or in no list (high); from the events, a flier blocked by a creature without flying or reach, and a creature with defender attacking (medium). High: nothing in the rules allows it. Medium: a rare card could, so the auditor judges. Each is found once per game and object, and kept in the match's `invariants.jsonl`.

## Reproducing a game

Each game's log (`%LocalAppData%/MTGDuel/games/<stamp>-<match>-g<n>.jsonl`) holds the header (seed, decks, engine commit) and every decision, so it replays exactly: `dotnet MTGDuel.Server.dll audit --digest-only <log>` replays it through the current engine into a digest; `GET /api/replays/<log name>` steps through it on the duel screen; a report's `position.decisions` is how far to replay to reach the moment it was filed. The runner's `game.json` in the game's folder records the match, decks, seed, log names, adapters and models, tokens, the tools' output counts, notes, invariant findings and reports.

## The dashboard's endpoints

`GET /api/playtest/dashboard` (games in flight, runs, orchestrators, adapters), `/bugs`, `/stats?range=24h|7d|30d|90d|all&bucket=hour|day|batch`, `/config`, `/adapters`; `POST /api/playtest/runs` with `{"settings": {games (0 = until stopped), parallel, player, playerModel, playerEffort, auditor, auditorModel, auditorEffort, noAudit, batch, stops, stretch, resume}, "startedBy": {kind, name}}` starts the runner, `POST /api/playtest/runs/{id}/stop[?now=true]` and `/runs/stop-all` stop runs, `GET /api/playtest/runs/{id}/log` is a run's output; `POST /api/playtest/orchestrator` `{name, platform, model, activity, staleAfterSeconds, signOff}` is an orchestrator's heartbeat. A run is a JSON state file the runner keeps in the runs folder (`Duel:PlaytestRunsFolder`) and `<id>.stop` asks it to stop (`finish` or `now`).

## Versions

- 2.0 (2026-12-20): deltas between decisions, `board`, `note`/`notes`, `invariants`, `audit_bundle`, `protocol`, roles, URL-query identity, auto-answers, lean stops, stretches, validated reports, compact `card`.
- 1: the full board with every decision, reports with a free-text description only.

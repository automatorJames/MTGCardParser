# The playtest/bugfix loop

One of the workstreams in this repository (see `AGENTS.md` for the others). Agents play games against the Search bot on the local duel service and file bug reports; each batch of reports is fixed as an engine round, committed, published, and followed by the next batch. This file is the whole manual for the loop. Asked to "continue the playtest loop", read this file (only this one), then pick up at the step the current state names.

## Current state

- **Last round:** 1031 (parts 1–4), committed and published. Nothing is running.
- **Next:** start batch 1047, which feeds engine round 1047. Its tests go in `MTGEngine.Tests/EngineRoundOneThousandFortySevenTests.cs`. (Paused 2026-12-21 after round 1046: the user moved focus back to IR/engine coverage. Batch 1046's three bot reports are still open: Hyena Umbra's planned target not used because the aura prompt is "Choose a creature to enchant", not "Choose a target" (`SearchAgent` matches the prompt text in three places); Deceit evoked paying {U}{B}; Day of Black Sun with no opposing creatures.)
- **Numbering:** batch N's reports become round N. (Through round 1017 a batch took the number of the round just committed, so round N came from batch N−1; batch number 1017 was skipped to switch.)
- **Next checkpoint:** round 1050, compared against round 1040 (see Checkpoints). The r1040 checkpoint found no regressions against r1030: verify the same (lowering unchanged, 100 simulated games played through, 0 threw, none inconsistent); abilitycheck only improved (Nick Fury, Spymaster no longer skips, Dance of Many changes something); castcheck and castcheck frugal have 0 threw and 0 amounts differing, and Silver Surfer, Cosmic Voyager no longer skips. (Its verify.sh run was stopped for low memory and its steps were rerun one at a time in the foreground.)
- **Corpus grew (2026-12-19):** lower-r15 now holds 31,937 cards, 29,498 executable. The card table was completed from the printings table and 5,709 cards from commander products, Modern Horizons, Lord of the Rings and the like joined the corpus (`tools/carddb/complete_cards.py --corpus`); 3,287 of them run. So the pool, the library's playable decks and the checkpoint counts all grow: compare the 1030 checkpoint's old cards against r1020 and treat the new cards as new. The pre-growth files are `lower-r15/*-before-new-cards.*`. The new cards' blocked lines are worked by override batches (from 664) in `forge-study/lower-r16`; the game is two-player traditional Magic, so Commander-only text that does nothing here (partner and the other pairing abilities, "{this} can be your commander", "if you control a commander …" riders) is read by the grammar (`CommanderPairing`, `PartnerWithReminder`, `CommanderEligibility`, `CommanderRider`) and lowers to nothing, while lines that would need Commander or multiplayer rules (your commander's actions, the command zone, lieutenant, monarch, initiative, goad, voting, …) stay blocked.
- **Outstanding bugs:** "Open items" at the end of this file, and the open rows of `SWEEP-BACKLOG.md`.
- **Suite sizes:** about 7,297 engine, 267 duel and 199 lowering tests. The corpus runs 30,752 of 31,938 cards (twelve vanilla-creature adventures joined in round 1028) (after override wave 4, files 980–1016); the next free override file is 1021.
- **Game logs record attack targets** from round 1024 (part 17): a log written before it replays attacks at a planeswalker as attacks at its controller, and logs from before round 1024's Tangle Wire fix (part 8) diverge where Tangle Wire taps.

Keep this section current: rewrite it at the end of each round.

## How the loop runs

- Go round after round without stopping to report, until the user asks you to pause. Between batches (while the games play), work `SWEEP-BACKLOG.md`, biggest gaps first.
- When asked to pause, stop at a round boundary: everything committed, pushed and published, no batch running, this section up to date.
- Fix the pattern, not the card (see the sibling sweep in step 4).

## The loop

1. **Run a batch** numbered for the round its reports will become (batch N feeds round N; the deck choice is seeded with N):
   `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/playtest/playtest.py run --batch 1024 --games 5`
   The runner (`tools/playtest/playtest.py`; the protocol is `tools/playtest/PROTOCOL.md`) creates five debug matches against the Search bot, and for each runs two agents through an adapter: a player that plays the game to its end and notes suspicions with the `note` tool, then an auditor that reads the whole game once (the notes, the server's invariant findings, every card's text, the turn-by-turn digest) and files the reports. All five games run in parallel; each prints a summary line and writes `game.json` (decks, seed, log, tokens, notes, invariant findings, reports) in `%LocalAppData%/MTGDuel/playtests/<match>/`. It stops each match itself.
   - Adapters: `--player` and `--auditor` take `claude-code` (the default: `claude -p` with the duel server as its only MCP server), `codex` (`codex exec` with the MCP server; the CLI is found on the PATH, in `~/.codex/packages/standalone/current/bin` where the Codex app keeps it, or in the Codex app's package; `PLAYTEST_CODEX` overrides), `deepseek` (Claude Code pointed at DeepSeek's Anthropic-compatible API by the environment in `~/.claude/deepseek.json`, the file `claude-ds` uses; `PLAYTEST_DEEPSEEK_SETTINGS` overrides the path; the key in it is read at run time and never copied), `deepseek-api` or `openai` (this runner's own OpenAI-compatible loop; DeepSeek's key from `DEEPSEEK_API_KEY` or the same settings file, or `PLAYTEST_OPENAI_BASE`/`PLAYTEST_OPENAI_KEY_ENV`/`PLAYTEST_OPENAI_MODEL`), `harness` (ClaudeApiHarness, bash and the `duel` command) and `antigravity` (`agy -p`, bash and the `duel` command: agy's MCP servers are global settings, so a game's match can't go in them; its ACP server, `agy acp`, takes MCP servers per session and would be the clean way in). `--player-model sonnet --auditor-model opus` pick the models and `--player-effort`/`--auditor-effort` the efforts; `playtest.py adapters` says which can run here.
   - `--games 0` plays until stopped. Each `run` is a run with an id and a state file in the server's runs folder, which the dashboard shows; `playtest.py stop-run ID` (or the dashboard) stops it: it finishes its games, or with `--now` ends at once.
   - **Games played to win** (`--goal win`, from 2026-12-25) are for the bot's play, not the rules: the player gets `prompts/play-win.md`, plays the whole game in one context with the duel screen's own stops, and notes the bot's poor plays; the reviewer gets `prompts/review.md` and files each clear mistake with the decision, the plan taken and the better one. `--decks a,b,c` has the bot play each deck once a round, `--bot threads=4` sets the bot. Then `tools/playtest/judge.py` has strong players play both plans out from the position: a report is mended only if that bears it out, or if I've read it and say why the judge is wrong. Run them on a server of their own (its own port and folders, below-normal priority), never the user's.
   - In the other games (`--goal bugs`, the default) playing well counts for nothing: the games are for finding bugs. The player is cheap (it doesn't investigate); the auditor is where a stronger model pays.
   - To play the games with your own harness's sub-agents instead: `playtest.py setup --batch 1024 --games 5` creates the matches and prints, for each, a `PROMPT.md` a shell-only agent follows; when an agent reports, audit its game with `playtest.py audit <match>` (any adapter).
   - A `STOP` file in `tools/playtest` keeps a running batch from starting more games.
   - The **playtest dashboard** (the duel setup page's "Playtest dashboard" link, `#/playtest`) shows the games in flight, who plays and audits them and where each stands (turn, step, whose turn, and how long it has waited on its decision: a stalled game shows), the orchestrator, every run (its start time and duration, with Stop, Stop now and its log), the open reports with who filed them (point at a card for its image), the bugs-per-game trend with the engine rounds marked, and per-adapter time, tokens and cost; each run expands to its games with their audit state and cost (reported by the platform, or ~estimated from tokens at list prices). It also starts runs (adapter, model and effort for the player, parallelism, a number of games or until stopped; the auditor comes from its Auditor settings panel), and "Audit all (N) unaudited games" audits the finished games played without an audit (or whose audit failed) in bulk (`playtest.py audit-run`), as long as the server still has their matches: a finished match doesn't outlive a restart, so audit before publishing. A run started there is the server's child but outlives a restart; a publish that loses a run's runner stops its games in flight and resumes the run for the games it still owes (or marks it interrupted), so publishing mid-batch costs those games and nothing else.
2. **When the batch is done**, read the summary lines; `playtest.py stop <match>` ends a match's playtest by hand if a run was killed.
3. **Triage each report.** Reports are in `%LocalAppData%/MTGDuel/reports/<stamp>-<match>-g1-tN.json` (skip `*.log.jsonl`). Game logs are in `%LocalAppData%/MTGDuel/games/*-<match>-g1.jsonl`; read the `events` and `decision` rows with a short Python script to confirm what happened. A match stuck in `error` names its exception in `GET http://localhost:5385/api/matches`.
   - Confirm against the card's lowered IR: `grep -m1 '"Name":"Card"' C:/Users/James/source/forge-study/lower-r15/rules.jsonl`.
   - The notes the auditor dismissed (its summary, and `notes` in each `game.json`) and the medium-confidence invariant findings are worth a look too. Several real bugs came from unfiled suspicions, and from reading the logs yourself.
   - Leave genuine judgement calls open (close strategic choices, "maybe it wanted to re-trigger X").
4. **Fix the reports as round N** (next: 1018). Each fix gets a test in `MTGEngine.Tests/EngineRoundOneThousandEighteenTests.cs`, including a negative case. Copy the class header and `Put` helper from the previous round's test class.
   - Cards a test needs must be in the fixture set: `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/add_test_cards.py C:/Users/James/source/forge-study/lower-r15/rules.jsonl "Card A" "Card B"`. It rewrites the whole `MTGEngine.Tests/Cards/cards.jsonl` from lower-r15 (keeping the cards already there); always feed it lower-r15.
   - A fix in the lowering (`MTGRulesIR`) needs the corpus lowered again before the fixtures are refreshed: rebuild with `dotnet build ConsoleUtility -c Release`, run `dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll lower "$L" every > "$L/lower-log.txt"` (`L=C:/Users/James/source/forge-study/lower-r15`), and diff `rules.jsonl` against a copy taken before: every changed card should be one you meant to change.
   - Prove a test catches the bug: disable the fix temporarily (a guard that's false at run time), watch the test fail, then restore.
   - **Sibling sweep (every fix).** Fix the pattern, not the card. Query `lower-r15/rules.jsonl` with a short Python script for other cards with the same IR shape or wording (the same node and fields, the same phrase in `Text`), and check that the fix covers them; add one sibling to the test when it's cheap. Fix the root cause where it breaks (the lowering, the resolver), not a fallback where it's consumed. An IR bug with more than a couple of siblings gets a lowering fix, not an override; a bot rule should read the effect's shape, not one card's situation. Say in the commit message how many siblings the fix covers, and list any left unfixed under "Open items".
   - Run one test class: `dotnet test MTGEngine.Tests --filter "FullyQualifiedName~EngineRoundOneThousandEighteen"`.
   - Run the full suites before committing: `MTGEngine.Tests`, `MTGDuel.Tests`, `MTGRulesIR.Tests`, one at a time. `SearchTests.TheTreeSearchCastsTheBiggerCreature` occasionally flakes; rerun it alone.
5. **Wait until every game in the batch has reported**, then record, commit and publish:
   - Append a line for the round to the end of `ROUND-HISTORY.md`: `- round N (batch N): …`, the rules as they now work, in the plain style of the lines before it.
   - Move the round's fixed rows in `SWEEP-BACKLOG.md` to its Done list (newest first), and rewrite "Current state" above.
   - Commit straight to master with a one-paragraph, unwrapped message: `Engine round N, from batch N playtests: … (X engine, Y duel, and Z lowering tests)`, each fix as the rule it now follows with the card that showed it in parentheses. Push.
   - Publish: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File MTGDuel.Server/Service/publish.ps1`. This restarts the service on localhost:5385 and prints the served commit. Never publish while a batch is running, since it restarts the server under the games. Its "N match(es) in progress were saved and resumed" message counts every saved match, the user's own included; leave the user's alone.
   - Mark the batch's reports addressed: for each match of the batch, every `%LocalAppData%/MTGDuel/reports/*<match>*.json` gets `status` = `"addressed"` and `updatedUtc` (ISO UTC, `Z`), nothing else changed. Use Python `json.dump(..., indent=2, ensure_ascii=False)`.
6. Start the next batch (N + 1) and repeat.

## Orchestrating: tell the dashboard you're there

An agent running this loop is its orchestrator, and says so, so the user sees on the dashboard that someone is triaging and fixing (or that no one is). Post at each step of the loop, at least every 20 minutes while working (a post is the heartbeat; after its `--stale-after`, 1200 seconds by default, the dashboard calls it stale), and sign off when pausing:
```
P="C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/playtest/playtest.py"
$P orchestrator --name "Claude Code (loop)" --platform claude-code --model opus --activity "running batch 1024"
$P orchestrator --name "Claude Code (loop)" --activity "fixing round 1024: 3 of 5 reports"
$P orchestrator --name "Claude Code (loop)" --off
```
(Or `POST /api/playtest/orchestrator` with `{"name","platform","model","activity","staleAfterSeconds"}`; `DELETE /api/playtest/orchestrator/{name}` signs off.) Start batches with `--orchestrator "Claude Code (loop)"` (or `PLAYTEST_ORCHESTRATOR` in the environment) so the dashboard shows the runs as yours rather than a person's.

## Checkpoints (rounds ending in 0; next: 1050, diff against r1040)

With `L=C:/Users/James/source/forge-study/lower-r15`, run these one at a time:
```
bash tools/verify.sh --lower > $L/verify-r1050.txt
dotnet build ConsoleUtility -c Release
dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll abilitycheck $L/rules.jsonl $L/abilitycheck-r1050.txt
dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll castcheck $L/rules.jsonl $L/castcheck-r1050.txt
dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll castcheck $L/rules.jsonl $L/castcheck-frugal-r1050.txt frugal
```
Compare each with its `-r1040` counterpart, and look into any regressions. A background run can be stopped by Claude Code when the machine is short of memory (r1040's was, mid-lowering; `rules.jsonl` survived because the lowering writes it at the end): then run verify.sh's steps one at a time in the foreground (lower about 3 minutes, the lowering tests 2½, simulate under 1; abilitycheck about 6½ and each castcheck about 5½, all inside the 10-minute limit). On other rounds, the round's own test class and the three suites are enough.

## Where fixes usually go

- **Engine rules:** `MTGEngine.Core/Rules/Game.cs` (casting, legal actions, mode choice, steps), `Combat.cs`, `Casting.cs`, `ManaPayment.cs`, `Triggers.cs`.
- **Effects and quantities:** `MTGEngine.Core/Interpretation/Interpreter.cs`, `Quantities.cs` (also holds conditions such as `IsKind`), `Resolver.cs`, `Filters.cs`.
- **Card and token construction:** `MTGEngine.Core/Model/CardDefinition.cs` (`FromToken`), `KeywordAbilities.cs`.
- **The lowering:** `MTGRulesIR/Lowering/` (`Rules.*.cs` per construct, `SelfReferenceRepair.cs` for "it" and "this" bound wrongly, `CorpusLowering.cs` for how a line's sentences join).
- **The duel service and its text:** `MTGDuel.Server/Views/` (`ViewProjector.cs`, `LogFormatter.cs`, `TargetWording.cs`), `MTGDuel.Server/Play/` (matches and their saving).
- **Bots:** `MTGEngine.Agents/Heuristics/HeuristicAgent.cs`, `Restraint.cs` (`Pointless`, `DeadMode`, `UntappedLandHelps`), `TargetIntent.cs`, and `MTGEngine.Agents/Search/SearchAgent.cs`. Keep the bot fair: no hidden-information peeking unless it's an explicit cheat tier.
- **When the IR itself is wrong for one card** (the sibling sweep found no others with the same lowering), an override is fine:
  - Add a file `MTGRulesIR/Overrides/line-overrides-681.jsonl` (next number: 1091; 700–1019 are held by the parallel wave agents and the orchestrator until their merges). It holds a `//` comment line, then JSON lines `{"Card","Text","Abilities"}`.
  - Rebuild ConsoleUtility Release and check the file was copied to `bin/Release/net10.0/Overrides/`.
  - Lower the corpus again (step 4), then refresh the fixtures.
- Comments in code explain the rule with the card that showed it (see any recent round for the style).

## Rules of the road

`AGENTS.md` has the rules for every workstream (git, secrets, what to leave alone, Forge, Windows editing). For this loop also:
- **Game scope:** two-player only. Skip Commander and Brawl decks (the batch script already does).
- **Out of bounds:** don't work on the 17 pinned "intentional exception" cards (ante, dexterity, subgames, contraptions, data gaps).
- **Test files:** engine test classes have no `using` lines but `System.Collections.Immutable` and the `MTGEngine.Agents.*` namespaces. Create new files with a file-write tool, not shell heredocs.
- **Usage:** treat model usage as unlimited (it's throttled upstream); five games a batch keeps a round's reports manageable.

## Open items

- **Engine and bot reports still open:** a bot report from batch 1024 that needs the search to weigh more than its candidate filters give it. Phyrexian Revoker kept home into an empty board (`20261220-165113-196583de38`) didn't reproduce on any built board, and its log no longer replays past Tangle Wire.
- **Bot reports left open as judgement calls:** Murmuring Mystic sent with four 1/1 fliers into an untapped 9/9 first striker, not lethal (`20261221-112155-7a40f6b755`); Search not blocking a 5/1 Dark Confidant with an animated Mutavault at 11 life, and casting Standstill at 4 life facing 9 power (batch 1034, `20261221-115714-bf50d9d152`); Rishadan Port tapping the opponent's land on Search's own turn (batch 1036, `20261221-121443-b8de71020e`); blocking against an on-board activated pump (Ezuri's +3/+3 trample made five Elves lethal, Search blocked with two of four, `20261221-125418-c81ff0d221`) and Stinkweed Imp left unblocking at 9 life on a painful mana base (`20261221-125444-12cd19e774`), both needing combat planning that counts activated pumps and future pain; About Face cast in Search's own draw step with no attack to follow (`20261221-141535-f46cf15679`); Lotus Cobra's landfall mana left to empty with Sword of Fire and Ice castable, a near-even search pass over 12 rollouts (`20261221-143621-c1a53781aa`); Search at 13 took 12 rather than block a 4/3 with its 10/2 Plating-carrying Ornithopter, its rollouts preferring the carrier alive (`20261221-145510-51021482ed`). (Karn, the Great Creator cast and never used was fixed in round 1032; Skymarch Bloodletter, Drown in the Loch on its own token and Pernicious Deed at X=0 in round 1024.)
- **User interface request** (`20261218-145231-7cb3d3e383-g1-t12.json`): graphical ordering for simultaneous triggers, with a default order and a way to rewind and change it.
- **Waiting on the user's OK** (don't do these unasked): color indicators from the Scryfall bulk file (Dryad Arbor, Green Sun's Zenith), and battles' defense from the same file (the card database has no defense column, so Sieges enter with no counters).

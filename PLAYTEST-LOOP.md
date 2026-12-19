# Playtest-driven engine rounds: how to continue

**Round 1016 is complete. Start batch 1016 for engine round 1017.** All five batch 1015 games finished and their reports were handled: one match (7c73d8ff68) was in error before its first move (two saves of the match at once collided on its temporary file), Ride Down gave no trample to what the destroyed blocker had blocked, and a Forest enchanted by Old-Growth Troll under Urborg was tapped for {B}{B}. Five idle matches from an accidental second batch 998 start (73796466a4, f1d53ece5d, 2ee27bc413, 74e2cdef16, 6b3bb2ceca) sit in the service's saved matches awaiting the user's decision. Open: Crimestopper Sprite collecting evidence to stun its own creature (84a0d178c4), Search never activating Nissa, Who Shakes the World's +1 (6ade113454-t22), and the Warping Wail auto-pay report (fef712dacd); unfiled from batch 997, Galvanic Iteration cast with nothing to copy. Between batches, keep working SWEEP-BACKLOG.md, biggest gaps first (next: the 7-card "it" bound to Self row, which round 1016 surveyed: Augury Adept's "its mana value", Summoner's Egg's "if it's a creature card, put it", Salvager of Ruin's "return it"). The next checkpoint is round 1020 against round 1010. See HANDOFF.md line 3 for the history.

## The loop

1. **Start a batch** (seed = batch number, e.g. 978):
   `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/playtest/start_batch.py 978`
   It prints five match ids. Launch one background subagent per match (model: sonnet) with the prompt it prints, naming that match's prompt file. Five games run in parallel; each takes 3–15 minutes.
2. **As each agent reports**, stop its match: `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/playtest/run_game.py --stop <match>`. Stop a match only after its own agent has reported.
3. **Triage each report.** Reports are in `%LocalAppData%/MTGDuel/reports/<stamp>-<match>-g1-tN.json` (skip `*.log.jsonl`). Game logs are in `%LocalAppData%/MTGDuel/games/*-<match>-g1.jsonl`; read the `events` and `decision` rows with a short Python script to confirm what happened.
   - Confirm against the card's lowered IR: `grep -m1 '"Name":"Card"' C:/Users/James/source/forge-study/lower-r15/rules.jsonl`.
   - Agents' unfiled "suspicions" are worth a look too. Several real bugs came from them, and from reading the logs yourself.
   - Leave genuine judgement calls open (close strategic choices, "maybe it wanted to re-trigger X").
4. **Fix the reports as round N** (next: 1017). Each fix gets a test in `MTGEngine.Tests/EngineRoundOneThousandSeventeenTests.cs`, including a negative case. Copy the class header and `Put` helper from `EngineRoundOneThousandTenTests.cs`.
   - Cards a test needs must be in the fixture set: `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/add_test_cards.py C:/Users/James/source/forge-study/lower-r15/rules.jsonl "Card A" "Card B"`. It rewrites the whole `MTGEngine.Tests/Cards/cards.jsonl`; always feed it lower-r15.
   - Prove a test catches the bug: revert the fix temporarily, watch it fail, then restore.
   - **Sibling sweep (every fix).** Fix the pattern, not the card. Query `lower-r15/rules.jsonl` with a short Python script for other cards with the same IR shape or wording (the same node and fields, the same phrase in `Text`), and check that the fix covers them; add one sibling to the test when it's cheap. Fix the root cause where it breaks (the lowering, the resolver), not a fallback where it's consumed. An IR bug with more than a couple of siblings gets a lowering fix, not an override; a bot rule should read the effect's shape, not one card's situation. Say in the commit message how many siblings the fix covers, and list any left unfixed under "Open items carried over".
   - Run one test class: `dotnet test MTGEngine.Tests --filter "FullyQualifiedName~EngineRoundOneThousandSeventeen"`.
   - Run the full suites before committing: `MTGEngine.Tests`, `MTGDuel.Tests`, `MTGRulesIR.Tests` (about 6,327 / 227 / 129 tests). Run dotnet commands one at a time. `SearchTests.TheTreeSearchCastsTheBiggerCreature` occasionally flakes; rerun it alone.
5. **Wait until every game in the batch has reported**, then commit and publish:
   - Append a "; round N: …" clause to the long sentence on **line 3 of HANDOFF.md**. Write it in the same plain style: the rule as it now works, then the card in parentheses.
   - Commit straight to master with a one-paragraph, unwrapped message: `Engine round N, from Sonnet subagent playtests: … (X tests)`. Push.
   - Publish: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File MTGDuel.Server/Service/publish.ps1`. This restarts the service on localhost:5385 and prints the served commit. Never publish while a batch is running, since it restarts the server under the games. Its "N match(es) in progress were saved and resumed" message refers to the user's own games; leave those alone.
   - Mark each fixed report: set only `status` = `"addressed"` and `updatedUtc` (ISO UTC, `Z`). Use Python `json.dump(..., indent=2, ensure_ascii=False)`.
6. Start the next batch (seed + 1) and repeat.

## Checkpoints (rounds ending in 0; next: 1020, diff against r1010)

With `L=C:/Users/James/source/forge-study/lower-r15`, run these one at a time:
```
bash tools/verify.sh --lower > $L/verify-r1020.txt
dotnet build ConsoleUtility -c Release
dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll abilitycheck $L/rules.jsonl $L/abilitycheck-r1020.txt
dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll castcheck $L/rules.jsonl $L/castcheck-r1020.txt
dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll castcheck $L/rules.jsonl $L/castcheck-frugal-r1020.txt frugal
```
Compare each with its `-r1010` counterpart, and look into any regressions.

## Where fixes usually go

- **Engine rules:** `MTGEngine.Core/Rules/Game.cs` (casting, legal actions, mode choice, steps), `Combat.cs`, `Casting.cs`, `ManaPayment.cs`, `Triggers.cs`.
- **Effects and quantities:** `MTGEngine.Core/Interpretation/Interpreter.cs`, `Quantities.cs` (also holds conditions such as `IsKind`), `Resolver.cs`, `Filters.cs`.
- **Card and token construction:** `MTGEngine.Core/Model/CardDefinition.cs` (`FromToken`), `KeywordAbilities.cs`.
- **Bots:** `MTGEngine.Agents/Heuristics/HeuristicAgent.cs`, `Restraint.cs` (`Pointless`, `DeadMode`, `UntappedLandHelps`), `TargetIntent.cs`, and `MTGEngine.Agents/Search/SearchAgent.cs`. Keep the bot fair: no hidden-information peeking unless it's an explicit cheat tier.
- **When the IR itself is wrong for one card** (the sibling sweep found no others with the same lowering), an override is fine:
  - Add a file `MTGRulesIR/Overrides/line-overrides-664.jsonl` (next number: 664). It holds a `//` comment line, then JSON lines `{"Card","Text","Abilities"}`.
  - Rebuild ConsoleUtility Release and check the file was copied to `bin/Release/net10.0/Overrides/`.
  - Re-lower with `dotnet ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll lower "$L" every > "$L/lower-log.txt"`, then refresh the fixtures.
- Comments in code explain the rule with the card that showed it (see any recent round for the style).

## Rules of the road

- **Never commit** `.agents/`, `.codex/`, `MTGBotWorker/Properties/`, or a stray ProbeTests.cs. Never leave anything staged.
- **API key:** never read or print `%LOCALAPPDATA%\ClaudeHarness\appsettings.Local.json`.
- **Leave alone:**
  - The user's decks in `%LocalAppData%/MTGDuel/decks`; use temp folders for testing.
  - Port 5380, which is the user's Visual Studio debug server.
  - Any process you didn't start.
- **Game scope:** two-player only. Skip Commander and Brawl decks (the batch script already does).
- **Out of bounds:**
  - Forge (`C:/Users/James/source/forge-study`) is a design reference only. Don't couple to it or translate its scripts.
  - Don't work on the 17 pinned "intentional exception" cards (ante, dexterity, subgames, contraptions, data gaps).
- **Python:** use `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8`. When editing C# files, open with `newline=''`, normalise CRLF, assert the old text occurs exactly once, and write back with CRLF preserved. Create new files with a file-write tool, not bash heredocs.
- **Budget:** playtests cost real money (the user set a budget of about $100). Keep to five games per batch.

## Open items carried over

- **User interface request still open** (`20261218-145231-7cb3d3e383-g1-t12.json`). The user wants graphical ordering for simultaneous triggers, with a default order and a way to rewind and change it. Round 978 leaves this request open.

- **Bot reports left open as judgement calls:** Skymarch Bloodletter attacking into an untapped blocker, Drown in the Loch on Search's own Shark (re-triggers Shark Typhoon), and Pernicious Deed at X=0.
- **Dryad Arbor / Green Sun's Zenith** (color indicators): waiting on the user's OK to add color indicators from the Scryfall bulk file. Don't do it unasked.
- **Bug rate over batches 970–975:** about 0.8 reports per game, roughly 4–6 per batch, flat. Mostly engine one-card cases; batch 975 found a core gap (first-strike damage step).

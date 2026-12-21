# Grammar/engine wave brief for a parallel agent

You are one of several agents, each working one **theme** of blocked cards in its own git worktree. The orchestrator
merges your branch into master when you finish, re-verifies and publishes. Read this once; it replaces rediscovering
the conventions. Read `AGENTS.md` too (the repo rules): its git, secrets, CRLF and "leave alone" rules hold for you.

## The pipeline

Card text → grammar (glyphs in `MTGGlyphs/GlyphDefinitions/*.cs`) → **rules IR** (`MTGRulesIR`: records in
`MTGRulesIR/Model/*.cs`, lowering rules `Rule<G.X>((g, ctx) => ...)` in `MTGRulesIR/Lowering/Rules.*.cs`, new-corpus
rules usually in `Rules.NewCorpus.cs`) → engine (`MTGEngine.Core`). A card is *executable* when no line has a blocker:
an `OpaqueAbility` (no glyph matched: `"Glyph":"Unmatched"`) or an IR shape the engine's report
(`MTGEngine.Core/Report/InterpretReport.cs`) doesn't accept. The grammar app/MCP server is off: you edit glyph source
files directly and check them with `lowerlines`.

Your theme's candidates are in `$MAIN/tools/coverage/wave<N>-<LETTER>.tsv (the orchestrator tells you N and your letter)` (card TAB unread sentence). Base: the counts the orchestrator gives you (as of 2026-12-21: 31,938 cards, 30,763 executable).

## Notes

Earlier waves already took the big families: what's left is mostly one-off lines. Overrides (below) are the normal tool
now; a glyph or lowering change is worth it when it frees two or more cards. Expect roughly 10-20 cards; spend effort on
correctness and tests, not on lines that need a large new engine subsystem. Check `git log --oneline -40` on master for
what was just done (e.g. the "Sacrificed" object trigger, lasting CombatantLimit, "TargetCount", "Colored" mana spent).

## How to choose work

Work in **families**: a phrase shape shared by two or more cards, fixed once in a general glyph/lowering/engine form.
Group your candidate sentences by shape first and take the biggest families. Singletons are fine when cheap, either
as a small glyph, or as a hand-written line override (below). After every fix, **sweep for siblings**: grep the corpus
for the same shape in other wordings and other blocked cards, and take them in the same commit.

Take only what you can do *correctly*. A wrong card counted executable is worse than a blocked one. Skip anything
needing Commander or more than two players (the game is always two-player; "each opponent" is the one opponent).
Draft-matters cards (Conspiracy), ante, subgames and dexterity cards are out.

## Setup (once)

```
PY=/c/Users/James/AppData/Local/Programs/Python/Python312/python.exe     # always: $PY -I -X utf8
MAIN=/c/Users/James/source/repos/MTGCardParser                           # main checkout: read-only for you
L=/c/Users/James/source/forge-study/agent-<letter>                       # your corpus folder, already seeded
C=ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll                  # relative to YOUR worktree
```

`$L/rules.jsonl` and `$L/blockers-base.txt` are the base. **Never write to `forge-study/lower-r15`**
(the orchestrator's live corpus) or pass it to any command; the only file there you may read is `rules-w<N>base.jsonl`. Every run uses your `$L`. Run
everything from your worktree (its own `bin/`), never from `$MAIN`. Shell state doesn't persist: set variables in
each command.

## Loop per family

1. **Probe.** Write rows `Zorblax Quimby<TAB>Types<TAB>sentence.` to a tsv and run
   `dotnet $C lowerlines in.tsv out.jsonl` (grammar only, no overrides) to see what a sentence lowers to. Probe
   near-variants that *do* lower to find the glyph to extend (`grep -rln "phrase" MTGGlyphs/GlyphDefinitions`).
   Find a precedent card with a similar working phrase in `$L/rules.jsonl` and reuse its IR shape.
2. **Fix** in the most general place: extend a glyph's slot (a `OneOf<>` alternative, an `[Optional]` prop, an `Alt(...)`
   literal), add a glyph, add a lowering rule, fold a shape in `MTGEngine.Core/Model/CardDefinition.cs`, or add engine
   support (Interpretation/Interpreter.cs effects, Quantities.cs quantities and conditions, Filters.cs, Resolver.cs,
   History.cs, Rules/Triggers.cs, Characteristics.cs, Casting.cs, Game.cs). New IR node types must be registered in
   InterpretReport (`_effects`, `_quantities`, `_conditions`, `_selectors`, IsStaticHandled, the NamedEvent kinds) or
   the report keeps blocking them. Comment each new case quoting the card phrase (house style).
3. **Re-lower and diff** (rebuild first; overrides are copied at build time):
   ```
   dotnet build ConsoleUtility -c Release 2>&1 | grep -E " error |Build succeeded" | sort -u | head
   cp $L/rules.jsonl $L/rules-prev.jsonl
   dotnet $C lower "$L" every > "$L/lower-log.txt" 2>&1; grep -c Exception $L/lower-log.txt
   dotnet $C interpret "$L/rules.jsonl" "$L" 2>&1 | grep Cards:
   $PY -I -X utf8 $MAIN/tools/coverage/rdiff.py $L/rules-prev.jsonl $L/rules.jsonl
   ```
   `lost` must be empty and Exception count 0. Read every `changed` card's new IR for regressions.
   `grep "^Card Name" $L/blockers.txt` shows what still blocks a card.
4. **Test** (Debug): a test class per family, `MTGEngine.Tests/<Family>Tests.cs`, prefixed with your letter's theme
   word so names can't collide (see your assignment). Fixtures: `$PY -I -X utf8 tools/add_test_cards.py $L/rules.jsonl "Card" ...`.
   Test the rule with a negative case (condition false, wrong target). Helpers to copy: `MTGEngine.Tests/CastTimingTests.cs`
   (Put, Started, Settle, CanCast, EagerAgent). Gotchas: `GameExtensions.Started(deckA, deckB, agent0, agent1, handSize)`;
   the last argument is the opening hand size, not a seed. `StepBegan(step, player)` only moves priority; use
   `TurnBegan(n, player)` to change the active player. `game.ResolveStack()` + `CheckStateAndTriggers()` to settle.
   Run `dotnet test MTGEngine.Tests -c Debug --filter "FullyQualifiedName~<Class>"`, then the whole engine suite
   (`dotnet test MTGEngine.Tests -c Debug`, about a minute) before each commit. If you changed `MTGRulesIR`, run
   `dotnet test MTGRulesIR.Tests -c Debug` (about 2.5 minutes) at least before your final report.
5. **Commit** on your worktree branch, one commit per family, message one unwrapped paragraph in the house style,
   without counts: `<Family title>: "<quoted phrase>" <what it now means>. <Cards> play. Tests: <Class>`. Add only the
   files you changed (glyphs, lowering, engine, overrides, tests, `MTGEngine.Tests/Cards/cards.jsonl`).

## Overrides

For one-off lines the grammar can't reasonably read: `MTGRulesIR/Overrides/line-overrides-<N>.jsonl`, using only
**your number range**. A `//` comment line, then one JSON object per line: `{"Card","Text","Abilities","Note"}`.
Text is the line's exact lowered text; back faces key by the face's own name. Check with
`$PY -I -X utf8 $MAIN/tools/coverage/check_overrides.py $L/rules.jsonl <override file>`. Copy IR shapes from working cards
(including `"Vocabulary"` fields on qualifiers/terms). Prefer a glyph when two or more cards share the shape.

## Grammar gotchas

- `OneOf<>` takes at most 12 type arguments; group extras into a `GlyphOneOf` (the lowerer unwraps it).
- A sentence's ", then …" is split into steps before a glyph sees it.
- A `string` prop with `[RegexPattern]` doesn't work; use `Pattern("…")` and `ctx.TextOf(g)` in the lowering. A
  `bool?` with `[Optional][RegexPattern("…")]` works.
- "each player …" sentences need a `Prop(Subject)` slot, not a literal.
- Glyphotype (the `Glyphotype/` engine project) stays corpus-generic: no card-game words there, comments included.
  Never edit it for this work.

## Rules

- **Files:** create new files with the Write tool, or Python writing with `newline=''`. Source files are CRLF: keep
  them CRLF (after a Python `str.replace` edit, normalise with `re.sub(rb'\r?\n', b'\r\n', data)`); assert the old text
  occurs exactly once. Bash heredocs with C# `\n` escapes get mangled.
- Run `dotnet` commands one at a time.
- Never push, never touch master or `$MAIN`, never commit `.agents/`, `.codex/`, `MTGBotWorker/Properties/` or a
  stray `ProbeTests.cs`. Don't run `publish.ps1`, don't touch ports 5380/5385 or any process you didn't start, and
  never read `%LOCALAPPDATA%\ClaudeHarness\appsettings.Local.json`.
- Forge (`forge-study/forge`) is not an answer key: don't read its card scripts.
- Other agents edit other themes in parallel. Keep changes to shared files (Game.cs, Interpreter.cs, InterpretReport.cs,
  CardDefinition.cs, big shared `OneOf` lists) small and additive so the merge stays easy.
- The bot must not see hidden information; engine choices go through `Decide(...)`.

## When to stop and report

Stop when your candidates are exhausted of doable families, or after about 15 family commits, or about 4 hours.
Then reply with a short factual report:
1. Worktree path, branch name, list of commit hashes with one line each (family, cards freed).
2. Final `Cards:` line from your interpret and total freed vs base (rdiff against `$L/blockers-base.txt`'s corpus:
   `$PY -I -X utf8 $MAIN/tools/coverage/rdiff.py /c/Users/James/source/forge-study/lower-r15/rules-w<N>base.jsonl $L/rules.jsonl`; reading that one snapshot file is allowed).
3. **Every new glyph, IR record, IR kind, event name, qualifier or vocabulary name you added**, and every shared file
   you touched (the orchestrator checks for collisions between agents).
4. Every card name you passed to `add_test_cards.py` (the orchestrator regenerates the fixture file at merge).
5. Test numbers: engine passed/total, IR tests if run.
6. Families you looked at and skipped, one reason each (helps the next wave).

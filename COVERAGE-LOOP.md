# Coverage loop: closing the last blocked cards

The playbook for the IR/engine coverage workstream: making every card in the corpus executable, except the excluded
ones. Any agent or harness can pick it up from here. Read `AGENTS.md` first for the repository rules (git, secrets,
CRLF, what to leave alone), then this file. `HANDOFF.md` explains the architecture; read its top sections only, since
it's hundreds of kilobytes.

**Cold start:** "Continue the coverage loop" means: read this file, regenerate the to-do list, and work it as
described below.

## Goal and current state

- **Goal (user, 2026-12-21): 100% of cards executable, excluding the excluded cards.** The playtest/bugfix loop
  (`PLAYTEST-LOOP.md`) is paused at round 1046 until this is done.
- **Finished (2026-12-22): every card that isn't excluded is executable.** The work goes on in `NEXT-STEPS.md`: first a
  validator for cards that count as executable but play wrong. Unit 75 brought in the Commander and "each other player" cards the
  user had agreed to count.
- **State on 2026-12-22** with 31,938 cards and 61,266 lines. The interpreter can execute 31,879 cards (99.8%)
  and 61,195 lines. Lowering marks 31,880 cards and 61,195 lines engine-closed. Use the interpreter for progress.
  Of 59 blocked cards, **59 are excluded** and **0 are to do**, with 0 blocked lines.
- One hundred and twenty-one serial units have landed. The unit 60 checkpoint against `*-coverage50.txt` found one fault, in Grell Philosopher (fixed in unit 61): nothing threw, and the amounts that differ are the same ones. Unit 30's
  own tests found about 20 playable cards wrong, all put right in it: a die row's later sentences (`Lowering/DieRows.cs`), and
  statics given by another static, which the engine had ignored. The unit 70 checkpoint was clean; the next is unit 80. Compare against `*-coverage70.txt`
  in lower-r15. The ability check has 16 amount differences and one skip; Decimator Web and Glowing One are only the
  checker looking for a player's counters on the permanent. Both casting policies skip only Skull Storm and have zero
  amount differences, and 100 simulated games play through.
- The big families were taken by earlier waves. What's left is mostly one-off lines. Expect hand-written overrides and
  small glyphs, plus an engine feature now and then.

### Excluded (don't work these)

- **The 17 pinned exceptions:** nine ante cards, Chaos Orb and Falling Star (dexterity), Shahrazad (subgame), Steamflogger
  Boss (contraptions), and Apocalypse Chime, City in a Bottle, Golgothian Sylex and Mysterious Tome (card data gaps).
  They are listed in HANDOFF.md under "Intentional exceptions".
- **More-than-two-player rules.** The game is always traditional two-player Magic. Lines needing players to your left or right,
  a player other than the two and the like stay blocked. Reminder text in brackets doesn't count, and "anywhere other than your hand" is not another player: until
  unit 65 the pattern left out 20 cards for those and for votes.
  - Some multiplayer wording is fine to read as two-player when the meaning survives: "each opponent" is the one
    opponent; "your team" is you. But "attacks one of your opponents" is *not* plain "attacks", so don't collapse it.
  - Commander text is covered (unit 75). No object is a commander and the command zone stays empty, so a line that can then do
    nothing lowers to nothing (`Rules.Commander.cs`, `_commanderOnlyLine` and `_nothingWithoutCommander` in CorpusLowering),
    and a line that still does something has a record that does that.
- **Supported despite sounding multiplayer:** monarch, initiative, goad, voting, partner with, myriad, melee and
  dethrone all work two-player now and are not excluded.
- **Cards legal in no format** (un-cards, playtest cards, holiday and Astral cards). The user said on 2026-12-22 not to worry about
  joke cards that aren't tournament-playable; a joke card that is legal in some format stays on the list. Judge it by the
  `legalities` in `%LocalAppData%/MTGDuel/assets/bulk/default-cards.jsonl.gz`, not by feel. They are `NOT_LEGAL` in `todo.py`;
  the Arena-only Alchemy cards are `ARENA_ONLY`.
- **Planechase, draft-matters (Conspiracy), un-sets and Alchemy** aren't in the corpus, or are excluded by the pattern.
- **Battle defense:** Sieges get no defense counters, because the Magic DB has no `Card.Defense`. Don't add it from
  Scryfall without the user's OK. The same goes for color indicators.

`tools/coverage/todo.py` encodes these exclusions (its `SKIP` pattern and `PINNED` list). If you think a line is
wrongly excluded or included, fix the pattern there and say so in your commit.

## Paths and tools

```
PY="/c/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8"
L=/c/Users/James/source/forge-study/lower-r15          # the live corpus: rules.jsonl, blockers.txt, lower-log.txt
C=ConsoleUtility/bin/Release/net10.0/ConsoleUtility.dll
```

- `lower-r15` is the live corpus: the duel service and test fixtures are built from it. Snapshots of it
  (`rules-wNbase.jsonl`) are the bases for diffs. It is 23 GB, so never copy the whole folder; copy `rules.jsonl` and
  `blockers.txt` only.
- **Re-lower the whole corpus:** about 3 minutes. Rebuild first, because override files are copied at build time.
  ```
  dotnet build ConsoleUtility -c Release 2>&1 | grep -E " error |Build succeeded" | sort -u
  cp $L/rules.jsonl /tmp/rules-before.jsonl
  dotnet $C lower $L every > $L/lower-log.txt 2>&1; grep -E "^Cards:|^Lines:" $L/lower-log.txt; grep -c Exception $L/lower-log.txt
  $PY tools/coverage/rdiff.py /tmp/rules-before.jsonl $L/rules.jsonl     # gained / lost / changed
  dotnet $C interpret $L/rules.jsonl $L > $L/interpret-log.txt
  head -2 $L/interpret-report.txt
  ```
  `lost` must be empty. Read the new IR of every gained or changed card. Run `interpret` after each lower to refresh
  `blockers.txt` and `closed-blockers.tsv`. The latter adds lines that lowered but the interpreter cannot execute
  to the to-do list. Without a fresh report, the script warns and lists only lowering blockers.
- **To-do list:** `$PY tools/coverage/todo.py $L/rules.jsonl tools/coverage/waveN` writes `waveN-{A,B,C}.tsv` (A
  timing and activated, B "whenever", C statics, spells and the rest). `tools/coverage/wave5-*.tsv` is the current list.
- **What blocks a card:** `grep "^Card Name" $L/blockers.txt`, or `$PY tools/coverage/showcard.py "Card Name"`.
- **Grammar-only probe:** `dotnet $C lowerlines in.tsv out.jsonl` takes rows of `name<TAB>types<TAB>sentence` and
  shows the IR (or the unmatched spans) the grammar gives a sentence, without overrides.
- **Find an IR shape to copy:** `$PY tools/coverage/corpus_examples.py $L/rules.jsonl 400 "phrase" ...` prints the
  first fully lowered corpus line containing each phrase, with its IR.
- **Paraphrase into an override:** `dotnet $C paraphrase in.tsv out.jsonl` takes rows of `name<TAB>types<TAB>exact
  line text<TAB>rewording the grammar reads ({this} for the card)<TAB>note`. It lowers each rewording and writes an
  override for the original text when the IR closes. Read the IR before keeping it. About 1 in 4 tries works now.
- **Try overrides without a lower (under a second):** `dotnet $C trylines $L/rules.jsonl draft.jsonl[,more.jsonl] [cards.jsonl]`
  applies them to the lowered corpus, prints what still blocks each line and counts the cards that become executable.
  The full lower is still required before a commit.
- **Write overrides in Python:** `tools/coverage/irb.py` has builders for the common nodes, checks every enum and
  vocabulary value against the corpus, looks up the exact line text from a fragment, and writes the file.
- **Paraphrase rows from a short list:** `$PY tools/coverage/parabuild.py $L/rules.jsonl <todo-prefix> spec.txt out.tsv`,
  with spec lines `face ~ fragment ~ paraphrase`. Split a long tsv and run the parts side by side.
- **Check an override file after a lower:** `$PY tools/coverage/check_overrides.py $L/rules.jsonl MTGRulesIR/Overrides/line-overrides-N.jsonl | grep -v ^OK`.
  `BAD … None` means the `Text` didn't match the line, so fix the text. Back faces key by the face's own name. `BAD … ['X.Y']` means the engine left a slot open.
- **Copy one card's override to identical lines:** `$PY tools/coverage/siblings.py out.jsonl N` gives blocked lines
  another card's override IR when the text matches up to how the card names itself. Rerun it after each batch.
- **Compare the corpus in seconds:** run `tools/coverage/stay.sh` in the background once (two and a half minutes: it reads every
  card and stays). After each build of ConsoleUtility in Release, `$PY tools/coverage/settle.py diff BASE.jsonl` lowers everything
  again and prints the changed lines. Start it again after a change to the grammar (MTGGlyphs, Glyphotype); it says so itself.
- **Retire overrides:** `$PY tools/coverage/settle.py exact` takes out those the rules now reproduce and rewrites their test cards;
  `near` lists the ones read completely but differently, `play` plays each both ways, and `take "Card"` retires the ones you have
  read and judged the same. Playing alike is no proof by itself: the plays may not reach the difference.
- **What the unread lines are missing:** `$PY tools/coverage/gaps.py`.
- **Overrides the grammar now covers:** `$PY tools/coverage/redundant.py` (SAME/DIFF).
  `$PY tools/coverage/literals.py` drafts card-specific literal glyphs.
- The grammar app and MCP server (DocumentAnalysisInterface, `.claude/skills/grammar/SKILL.md`) are optional. Glyph
  source files in `MTGGlyphs/GlyphDefinitions/*.cs` can be edited directly and checked with `lowerlines`.

## The fix ladder, cheapest correct fix first

Take only what you can do **correctly**: a wrong card counted as executable is worse than a blocked one.

1. **Family glyph or lowering rule.** Use this when two or more blocked lines share a shape: extend a glyph's slot (a
   `OneOf<>` alternative, `[Optional]`, `Alt(...)`), add a glyph, or add a `Rule<G.X>` in
   `MTGRulesIR/Lowering/Rules.*.cs` (new-corpus rules usually go in `Rules.NewCorpus.cs`). Sweep the corpus for the
   same shape in other wordings.
2. **Hand-written IR.** Its home is the card's own glyph class (`ICardSpecific`: `Reads` with words the grammar reads, else `Means` with the IR); none is left in JSON since 2026-12-23. In a burst of work a JSON override is still
   fine, and `tools/overrides-to-classes` moves it into a class afterwards. For a one-off line: `MTGRulesIR/Overrides/line-overrides-N.jsonl`, with a `//`
   comment line, then one `{"Card","Text","Abilities","Note"}` object per line. `Text` is the line's exact lowered
   text. Copy IR shapes from working cards, including the `"Vocabulary"` fields. **The next free file number is 1091**;
   bump it in PLAYTEST-LOOP.md's step list and here. The loaders validate `$kind` discriminators and enum values. A field name the record doesn't have was dropped without a word until unit 22; `LineOverrideTests.EveryFieldAnOverrideNamesIsOneItsRecordHas` now fails on one. The
   override section of HANDOFF.md lists the shapes that tripped earlier authors.
3. **Engine feature.** When the IR is right but `MTGEngine.Core/Report/InterpretReport.cs` doesn't accept it, or a
   mechanic is missing: add the effect, quantity or condition (`Interpretation/Interpreter.cs`, `Quantities.cs`,
   `Filters.cs`, `Resolver.cs`, `Rules/*.cs`) and register new node kinds in InterpretReport (`_effects`,
   `_quantities`, `_conditions`, `_selectors`, `IsStaticHandled`), or the report keeps blocking them.
   - Comment each new case by quoting the card phrase; that's the house style.
   - Keep `MTGEngine.Core` platform-free.
   - The bot must never see hidden information; engine choices go through `Decide(...)`.

**Lowering pitfalls:** see the memory-style notes in HANDOFF.md's override section.
- Property cycles crash startup.
- An older override file may already own the line.
- New terms need a `Vocabulary`.
- Keep pre-existing cards byte-identical unless the change is meant to touch them.
- Glyphotype (the `Glyphotype/` parsing engine) stays corpus-generic: no Magic words in it, comments included.

## Per-unit procedure (serial)

1. Pick a family (or 5–15 one-offs) from the to-do list.
2. Fix it, rebuild ConsoleUtility Release, re-lower, then rdiff (no `lost`; read the `changed` cards) and
   check_overrides.
3. Test.
   - Fixtures: `$PY tools/add_test_cards.py $L/rules.jsonl "Card" ...` adds cards to `MTGEngine.Tests/Cards/cards.jsonl`.
     Always feed it `lower-r15`, since it rewrites the whole file.
   - Engine behavior gets a test with a negative case; helpers to copy are in `MTGEngine.Tests/CastTimingTests.cs`
     and the `EngineRound*Tests.cs` classes.
   - Pure override batches need no tests beyond `check_overrides` and a read of the IR.
   - Run `bash tools/coverage/tests.sh` before each commit (all of MTGEngine.Tests, 16,348 at the last one, in shards
     side by side), or `tests.sh ir` when `MTGRulesIR` changed (adds the 203 of MTGRulesIR.Tests).
4. Commit straight to master, one unwrapped paragraph in house style ending with the counts:
   `<What>: "<phrase>" now means <...>. <Cards> play. (<executable> executable)`. Push. Never leave anything staged.
5. Publish the duel service: `& ./MTGDuel.Server/Service/publish.ps1` in PowerShell (it serves on localhost:5385).
6. After each change to the executable count, report a Then/Now table of cards, lines and tests.

**Every 10th unit**, run the regression net that PLAYTEST-LOOP.md's checkpoint section describes: `tools/verify.sh`
steps, `abilitycheck`, `castcheck`. Diff each against the previous checkpoint.

## Parallel waves (faster, costs more tokens)

When the user wants speed, run 3–4 worktree agents, each on one theme list. The full agent brief is
`tools/coverage/WAVE-BRIEF.md`.

1. **Set up.**
   - Snapshot `cp $L/rules.jsonl $L/rules-wNbase.jsonl`.
   - Generate `tools/coverage/waveN-{A,B,C}.tsv`.
   - Seed one corpus folder per agent, `forge-study/agent-<letter>N/`, with `rules.jsonl` and
     `blockers.txt → blockers-base.txt` copied from `lower-r15`.
   - Give each agent a disjoint override number range, a test-class prefix and its tsv.
2. **Launch** each agent with `isolation: "worktree"` and the brief. They commit on their branch and never push.
3. **Merge serially.**
   - Check the agents' reported new glyph, record and event names against each other: git merges same-named records
     silently.
   - `git merge --no-ff --no-commit`, taking ours for `cards.jsonl`, then run `add_test_cards.py` on the merged corpus
     with the agents' reported card names.
   - Re-lower, rdiff, run both suites, commit, push, publish.
4. **Expect** about 25–45 cards per agent per wave now, at 15–20k agent tokens per card. With low free memory (each
   `lower` is heavy), use 3 agents rather than 4.

Waves 1–4 (2026-12-20/21) took the corpus from 30,287 to 30,740. Wave 5 was prepared but not launched: its lists are
`tools/coverage/wave5-{A,B,C}.tsv`, and the free override ranges start at 1091.

## Where the remaining lines cluster (2026-12-21)

The most common openings of blocked lines: "at the beginning" (61), "when this creature" (36), "whenever one or more"
(34), "whenever you cast" (28), "whenever this creature" (22), "whenever a creature" (14). The tail after that is
almost all singletons. In the lower log, 1,255 of the blocked lines are `Unmatched` (no glyph). The rest are a few
lines each of dynamic-glyph-as-effect shapes, plus `SpendAnyManaRule`, `LosesOtherCharacteristics` and
`CopiesTargetDifferent`: small grammar families worth doing first.

Still-open items noted by earlier work:
- Erestor, Model of Unity, Trap the Trespassers, Vault 11.
- Reflexive "when you reveal/exile a card this way" (a Delayed PlayerAction; 4 cards).
- Non-mana squad costs (2 cards).
- "Activate only during your turn, before attackers are declared" (about 26 lines; check what is still blocked).

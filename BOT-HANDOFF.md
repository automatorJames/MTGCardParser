# Bot work: handoff for the next session

State as of 2026-12-02. This covers the computer opponent (`MTGEngine.Agents`, the arena in `ConsoleUtility`). The
engine and card-lowering work has its own handoff, `HANDOFF.md`. Read `BOT-ROADMAP.md` (the plan and a results log
of every A/B) and `SEARCH.md` (how the agents work) next.

## Goal and the user's direction

An MTG engine bot strong enough to beat most human players most of the time, for an offline Shandalar-like game. The
user's priorities, in their words and since:
- **Maximum skill first.** Personalities and deliberate mistakes come later; they're easy to add to a strong bot.
- **Archetype strategy with real net decks**, not random cards.
- **Use published work** where it exists.
- **Work autonomously.** Improve, measure, commit and merge at each step; don't pause unless told to.

## Where the work happens

- **Repo:** `C:\Users\James\source\repos\MTGCardParser`, which is the `master` checkout. Another agent works on master
  there (the engine rounds), so bot work is done on the branch `bot-tuning` in the worktree
  `C:\Users\James\source\repos\MTGCardParser-bots`.
- **Landing a change:** commit on `bot-tuning`, push, then fast-forward master:
  ```
  cd ../MTGCardParser && git merge --ff-only bot-tuning && git push origin master
  ```
  If master has moved, merge it into `bot-tuning` first, fix the conflicts, then fast-forward.
- **State now:** both are at `54978734`, and the tree is clean.
- **Commit rules:**
  - Don't hard-wrap commit messages.
  - Stage only the paths you touched, never `git add -A`.
  - `.codex/`, `.agents/` and `.dev/` stay untracked. `.dev/tuning/` holds fitted weight files.
- **Editing files:** PowerShell `Get-Content`/`Set-Content` corrupts non-ASCII, so edit with the Edit tool or Python.
  Write Python patch scripts to a file with the Write tool rather than through bash heredocs: long heredocs with
  quotes broke once.
- **Other constraints:**
  - The Forge clone (`C:\Users\James\source\forge-study`) is a design reference only; no code is copied from it.
  - Never touch production data.

## Running things

- **Rules corpus:** the arena needs `rules.jsonl`. The current one is
  `C:/Users/James/source/forge-study/lower-r15/rules.jsonl`, copied to `/tmp/rules-search.jsonl` (bash `/tmp` is
  `C:\Users\James\AppData\Local\Temp`).
- **Decks:** run commands from the worktree root, because `decks=premodern` reads `decks/premodern/` relative to the
  working directory.
- **Builds:** build ConsoleUtility to a separate folder per experiment, so a running arena's DLLs aren't locked:
  ```
  dotnet build ConsoleUtility/ConsoleUtility.csproj -c Release -o "$(cygpath -w /tmp/cu-NAME)"
  ```
- **Tests:**
  ```
  dotnet build MTGEngine.Tests/MTGEngine.Tests.csproj && dotnet test MTGEngine.Tests/MTGEngine.Tests.csproj --no-build
  ```
  618 tests pass; a run takes about 1–2 minutes.

### Commands

- **arena:**
  ```
  arena rules.jsonl a=SPEC b=SPEC decks=premodern pairs=N seed=S parallel=4 [stop=1] [verbose=1] [mulligans=1] [maxturns=40]
  ```
  - Plays both decks of each pair with both agents and reports sweeps (pairs one agent won both games of) with a
    Wilson interval. Sweeps are the number to trust; splits are the decks deciding.
  - `stop=1` stops once the sweeps settle it at 99%.
  - `verbose=1` prints stack tops for games that threw.
  - `workers=1` also plays games on the bot workers: the `MTGBotWorker` service on other machines (`MTGBotWorker/README.md`).
    Each finished game goes to stderr; "remotely" marks a worker's.
  - **Agent specs:** `heuristic`, `search`, `tree`, `random`, `search-random`, each with options after commas:
    - search: `rollouts=`, `horizon=`, `targets=`, `candidates=`, `combat=`, `prune=0/1`, `prior=0.02`,
      `eval=weights.json`;
    - tree: `iterations=`, `explore=`, `opplevels=0/1`;
    - search also: `keystops=0/1`, `read=0` (know the opponent's decklist, a cheat; by default the search guesses their deck from the net decks and the cards it has seen), `threads=` (rollouts at once);
    - search also: `skips=0/1`, `holdtricks=0/1`, `keepprior=0/1` (all measured and left off);
    - heuristic: `instants=`, `abilities=`, `extra=`, `roles=`, `yes=`, `lands=`, `abilityroles=`, `mulligan=`, `fetch=`, `animate=`, `ramp=`, `reanimate=`,
      `names=` (on), `discard=` (on), `scaling=` (on), `removalworth=`, `tricks=`, `mullcolors=`, `curve=` (off). Each switch's meaning is in
      ArenaMonitor's glossary (`ArenaMonitor/Services/Glossary.cs`).
  - `why="..."` records what the run is meant to show; ArenaMonitor shows it on the run's card and in the runs table. A
    `why.txt` in the run's folder (`%LocalAppData%\MTGBotWorker\runs\<id>`) sets or replaces it any time.
  - `deck=ARCHETYPE` makes every pair's first deck that archetype (`deck=reanimator`): a fix for one deck is measured on
    games that use it.
  - **Speed:** heuristic-vs-heuristic runs about 1,000 games in 3–5 minutes. With `workers=1` (the pool), search-vs-search runs 600 games in about 20–30 minutes; alone on one machine, 200 games in
    1.5–4 hours.
- **eval= files and the pool:** until 2026-12-04 a full path (`eval=/tmp/x.json`) wasn't shipped to the boxes: they
  failed and every game ran on FRACTAL alone (twice as slow, the pool idle). Full paths now ship as `evals/<name>`; still
  check a run's log shows games `on` several boxes.
- **Learned evaluation (2026-12-04, stage 2 of the plan the user chose):** `evalcheck … agent=search workers=1 dump=pos.jsonl`
  saves every position of self-play games with the standard features and `PositionFeatures`; `evaltrain pos.jsonl [more]
  hidden=32 out=model.json [linear=1]` compares logistic and a one-layer network against the standard features on
  held-out games and saves the model; `a=search,eval=model.json` plays with it (`LearnedModel`, checked against this
  build's feature names: retrain after changing `PositionFeatures` or the terms). Log loss partly measures which deck is
  stronger, which can't change a decision: the paired arena is the test.
- **Paired arenas in one command (2026-12-04):** `arena … a=CANDIDATE b=search against=search stop=1` plays the control
  (`a=search` on the same games) first, or reuses it from `%LocalAppData%\MTGBotWorker\controls` (keyed by the build,
  rules, decks and settings), then the candidate, stopping once the games whose outcome changed decide at 99%. It prints
  the paired result and the changed games by A's deck (what paircmp.py did). `against=file.txt` compares with a run's output.
- **Search-value labels:** `evalcheck … agent=search every=1 dump=` notes every searched decision with the search's value
  (`SearchAgent.LastValue`), about six times the positions per game; `evaltrain … target=value|mix|outcome` trains on it
  (tested on who won either way, beside the search's own value). Keep old dumps: evaltrain takes several files.
- **ladder:** `ladder rules.jsonl [a=search] [only=NAME]` plays the bot against the fixed opponents in `bot-ladder.json`,
  one arena per rung, and appends each result (with the commit) to `bot-ladder-results.jsonl`, printing each rung beside
  its last result. A rung pins every setting of a past version, so it plays the same way after defaults change: the
  ladder is how to tell whether the bot got stronger, which self-play against today's defaults can't show. Add a rung
  for each adopted version (a new name, seed and spec); never edit an old one. Run it from the worktree root. About an
  hour on the pool for the three rungs.
- **searchtrace:** `searchtrace rules.jsonl seed=5 [decks=premodern] [maxturns=40] [deck=Landstill] [against=goblins] [keystops=0] [mulligans=0]` plays one search-vs-heuristic
  game and prints every searched decision with its candidates (win chance/rollouts), marking a move played as the
  fallback's choice (`PriorMargin`). `deck=` matches the archetype's name, not the folder (`deck=Zombie Infestation`).
  It mulligans as the arena does, and takes the same switches as the arena (`names=0`, `discard=0`, `holdtricks=1`, ...). `TRACE_ALL=1` also prints the options offered on the
  opponent's turns.
- **evalcheck:**
  ```
  evalcheck rules.jsonl games=3000 decks=premodern seed=11 out=plain.json rolesout=roles.json
  ```
  Fits evaluation weights to heuristic games and reports held-out log loss, including a fit conditioned on matchup
  roles.
- **deckcheck:** `deckcheck rules.jsonl decks` reports which net decks are playable, and the cards that keep the most
  decks out.
- **fetch-decks:** `python tools/fetch-decks.py PREM 4` fetches more MTGTop8 decks. It waits one second between
  requests.
- **Profiling:** dotnet-counters and dotnet-trace are installed. Start the arena in the background, then attach:
  ```
  pid=$(dotnet-counters ps | grep seed=NN | awk '{print $1}')
  dotnet-trace collect -p $pid --profile dotnet-sampled-thread-time --duration 00:00:00:45 -o file.nettrace
  dotnet-trace report file.nettrace topN -n 30
  ```
- **Stopping a stray arena:** find it with `dotnet-counters ps`, then `taskkill //PID n //F`. Only kill your own arena
  processes.

## What exists

The agents are in `MTGEngine.Agents`:

### `Search/SearchAgent.cs`: the main bot

A flat Monte Carlo search: successive halving over 24 rollouts, with common random numbers. Each rollout:
1. redeals hidden cards (`HiddenInformation.Redeal`);
2. carries out the candidate;
3. plays to the end of the next turn with the heuristic on both sides;
4. scores the result with `BoardEvaluator.WinProbability`.

The candidates are:
- each distinct action;
- target plans (the likeliest targets, found by a probe copy that stops at the prompt);
- mode plans (each mode, with its targets);
- combat plans (from `CombatPlans`).

Two newer behaviours, which together lost to neither (47.0% over 300 games, pairs 11–19), measured alone since:
- **Prune** (off by default): no mana abilities on their own, and no passing while a land can be played. Alone, it lost
  from the pain land payment bug; it's being measured again.
- **PriorMargin** (0.02 by default): take the heuristic's choice when it's within this much of the best. Alone, it beat
  no prior 53.7% over 272 games, pairs 18–8.

### `Search/TreeSearchAgent.cs`: tree search

ISMCTS. It loses to the flat search at 48 iterations, and is kept for experiments at bigger budgets.

### `Heuristics/HeuristicAgent.cs`: the heuristic

It is the rollout policy and the fallback for decisions the search doesn't make. It:
- casts spells and uses abilities by role (`CardRoles`: Counter, Sweeper, Removal, Trick, CardFlow, Permanent, Other);
- chooses lands by the colours its hand needs; a land whose mana counts permanents (Gaea's Cradle) waits for them;
- mulligans by land count (`Mulligans.cs`);
- names cards sensibly (Cabal Therapy, Meddling Mage), and as a reanimator discards its fatty to an outlet (Putrid Imp);
- aims targets by intent (`TargetIntent`);
- attacks and blocks sensibly.

### `Evaluation/`: board evaluation

`BoardEvaluator` holds the fitted logistic weights (scale 5.5) and optional role weights. `Matchup.Role` scores a
player from +1 (beatdown, the lower curve) to −1 (control).

### Engine additions made for the bots

- `Game.Start(..., mulligans: true)` is the London mulligan, using `Game.KeepPrompt` and `Game.BottomPrompt`. It's off
  by default.
- A stall fix for casts that fall through (the Life // Death back face). Its root cause is still open: the back face
  falls through with Dark Ritual mana floating and no untapped lands.

## Experiments in flight or unfinished

**How to measure a change: the paired replay.** Run the same arena twice with one setting changed and the same
`seed=` (`a=search,SWITCH=1 b=search` against `a=search b=search`), then compare game by game: only the games where
the setting changed something differ, and their outcome changes (better or worse) take a sign test. This sees a point
where a plain arena needs thousands of games. A script for it: compare the `pair N (...)` lines of the two outputs
(won 1, drew 0.5, lost 0; z = (|better − n/2| − 0.5)/√(n/4)). Results go in `BOT-ROADMAP.md`'s results log.

At the end of the 2026-12-04 session, queued on `/tmp` builds (outputs `/tmp/prem-NAME.txt`):
- a sweep of the rollout policy's randomness for the search, every run on seed 581 against the control `prem-rbase`:
  `instants=0.05` and `0.5` (`prem-rinst05`, `prem-rinst50`), `abilities=0.02` and `0.2` (`prem-rabil02`, `prem-rabil20`),
  `extra=0.02` and `0.3` (`prem-rextra02`, `prem-rextra30`). A winner needs confirming on a new seed.

Older notes (role weights, GC setting) are in the git history of this file. The GC setting is applied in every launch:
`DOTNET_GCgen0size=0x8000000` in the environment.

## Results so far

The full log is in `BOT-ROADMAP.md`. In short:

| A/B | Result | Verdict |
|---|---|---|
| Search vs heuristic (coherent decks) | 70.5% | |
| Search vs old heuristic (Premodern) | sweeps 46–1 | |
| New heuristic vs old | sweeps 102–55, 65.0% | adopted |
| Random ability chance 0.5 / 0.08 vs 0.25 | sweeps 28–69 / 62–27 | random activations cost games |
| Tree search vs flat (two configurations) | 43%, 39% | rejected at 48 iterations |
| Horizon 2 vs 1 | 42.2% at twice the time | rejected |
| Premodern-fitted weights | 50.5% | neutral |
| Always-yes, land choice, extra attackers, removal and counter thresholds, mulligan rules | each 49.7–50.7% | neutral |

Since then (2026-12-03 and 12-04, paired replays unless noted):

| Change | Result | Verdict |
|---|---|---|
| Search vs heuristic, 1,200 games (reference) | 68.5%, then 69.1% after the changes below | |
| Card naming (`names`) | 40 outcomes better, 21 worse (p 0.02) | adopted |
| Reanimator's discard outlet (`discard`) | heuristic playing Reanimator 29% → 38%; search 48–44 | adopted |
| Gaea's Cradle waits for creatures (`scaling`) | heuristic 92–77; search even | adopted |
| Mulligans (land count) vs keeping everything | 103–92 over 3,000 games | kept, worth about a point |
| Fitted evaluation weights | 48.0% | rejected |
| Rollouts past a skipped turn (`skips`) | 4–18 (scored unfairly) | rejected |
| Holding pumps for blocks (`holdtricks`) | 62–61 | no effect |
| Never halving away the fallback's choice (`keepprior`) | 96–87 | no effect |
| Pruning passes with a land in hand (`prune`) | 33–42 | rejected |
| Colours in mulligans (`mullcolors`), curve casting (`curve`) | 4 and 15 games changed; 150–152 | no effect |

The search's edge by deck (the new reference): Storm +14 (15% against 1%) and Reanimator +23 (48% against 25%) are
the weakest; Madness, Elves, Survival, The Rock and BW Control +47 to +52. Control decks score 42–56% with the
search, aggro 80–98%.

## Suggested next steps, in order

Single rules of thumb are exhausted in self-play: most fixes found by reading traces are right by the rules but move
the score by a point or less. What's left is bigger:
1. **Read more traces** (`searchtrace`), one deck at a time, for mistakes worth several games: so far naming
   (Reanimator) and the discard outlet were the finds that paid. Traces read: Reanimator, Storm, Zombie Infestation,
   Psychatog, Landstill, Survival, Madness, Elves.
2. **Storm**: its kill (Helm and Medallion, a chain of cantrips, Brain Freeze) is beyond a one-turn horizon. It needs a
   combo plan: count the spells it can chain this turn and go off when the storm count mills the library.
3. **Reading the opponent** (roadmap item 13, part 3): weight the redeals by how likely the opponent's actions were.
4. **The evaluation** sees too little: fitting weights didn't help; new terms (cards in hand by role, mana open,
   graveyard for reanimators and threshold) might.
5. **Tuning by deck profile** (the user's idea, 2026-12-04): fixes pay off deck by deck (the discard outlet and naming for
   Reanimator, Cradle for Elves and Survival), so tune settings and evaluation weights per kind of deck. To work for any deck
   the game deals, the profile comes from the cards, not the deck's name: counter, removal and sweeper density, curve,
   reanimation plus fatties, cost reducers and storm, graveyard use, mana creatures (`CardRoles`, `Matchup.Role` are a
   start; role-conditioned evaluation weights already predicted better, untried in the arena). Steps: a profile function
   checked against the 37 lists; mini-arenas per profile with the paired replay (`deck=`); tune a few settings and weights
   per profile; confirm on held-out decks (more fetched lists, random corpus decks) so it isn't four lists memorized.
   Per-deck splits in today's results are mostly a dozen games each: test a per-deck effect with its own paired arena.
   *Started 2026-12-04:* `DeckProfile.Of(cards)` (MTGEngine.Agents/Heuristics) counts what a deck's cards do and names its
   kind: Aggro, Midrange, Control, Reanimator, Combo, Ramp. `profilecheck rules.jsonl` prints it for every premodern list:
   all 14 archetypes land where a player would put them (Madness/Threshold splits Aggro/Midrange; Survival reads as Ramp
   from its mana creatures). Next: the profile as features of the learned evaluation, and per-kind settings.
6. **The fixed-opponent ladder.** *(Started 2026-12-04: `bot-ladder.json`, the `ladder` command.)*

## Published work used

- Cowling, Ward and Powley 2012: ensemble determinization in MTG. https://eprints.whiterose.ac.uk/75050/1/EnsDetMagic.pdf
- Cowling, Powley and Whitehouse 2012: ISMCTS. https://eprints.whiterose.ac.uk/75048/1/CowlingPowleyWhitehouse2012.pdf
- Zhang and Buro 2017: rollout policies for Hearthstone, which found rollout policy quality matters a lot. https://era.library.ualberta.ca/files/cv979v349b/Zhang_Shuyi_201709_MSc.pdf
- Świechowski and Tajmajer: supervised evaluation guidance. https://arxiv.org/pdf/1808.04794
- Mike Flores, "Who's the Beatdown?" (1999): the matchup-role idea behind `Matchup.Role`.

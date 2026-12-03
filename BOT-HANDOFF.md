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
    - heuristic: `instants=`, `abilities=`, `extra=`, `roles=`, `yes=`, `lands=`, `abilityroles=`, `mulligan=`, `fetch=`, `animate=`, `ramp=`, `reanimate=`.
  - **Speed:** heuristic-vs-heuristic runs about 1,000 games in 3–5 minutes. Search-vs-search runs 200 games in
    1.5–4 hours.
- **searchtrace:** `searchtrace rules.jsonl seed=5 [decks=premodern] [maxturns=40] [deck=landstill] [against=goblins] [keystops=0]` plays one search-vs-heuristic
  game and prints every searched decision with its candidates. `TRACE_ALL=1` also prints the options offered on the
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
- chooses lands by the colours its hand needs;
- mulligans by land count (`Mulligans.cs`);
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

When the session ended, every arena below was running from `/tmp` builds. Only the role-weights arena may still be
alive (`dotnet-counters ps`); its output goes to `/tmp/prem-roles.txt`. The others died and need rerunning, with
`stop=1` to save time.

1. **Role weights.** Run:
   ```
   arena a=search,eval=.dev/tuning/prem-roles.json b=search,eval=.dev/tuning/prem-plain.json pairs=150 seed=8 stop=1
   ```
   Both files come from the same 3,000 heuristic games. The role fit predicts better (log loss 0.489 against 0.499).
   Adopt the role weights only if the arena agrees. To make them the default, the role weights must be put into
   `BoardEvaluator.Default`/`EvaluationTerms` in standard units. The files are in logistic units at scale 1.
2. **Pruning and the prior.** *(Done.)* Measured alone: the prior is on by default (53.7%), pruning is off (48.0%).
3. **Rollout budget.** *(Done.)* 24, 48 and 96 rollouts play alike at horizon 1, so 24 is the default. Speed work pays
   in arena time and in play, not in strength.
4. **GC speed-up.**
   - **Measured:** `DOTNET_GCgen0size=0x8000000` as an environment variable made heuristic arenas about 1.65× faster
     (84 s against 138 s for 300 games), with peak memory 376 MB. The profile showed `PollGC` at 27% of samples.
     `ConsoleUtility.csproj` already sets `ServerGarbageCollection`.
   - **Not confirmed:** setting it in the runtime config, either as `System.GC.Gen0Size` or as a bare `GCgen0size`
     `RuntimeHostConfigurationOption`. Measurements were too noisy with other arenas running, so the csproj change was
     reverted. Measure it cleanly with nothing else running, comparing the environment variable, each config form and
     none, interleaved and repeated.
   - **Fallback:** if neither config form works, set the environment variable in the arena's launch scripts, or use
     `AppContext`/`GCSettings` alternatives. The same setting would help the test project and the shipped game.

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

The per-deck scores show the bots play aggro well (Goblins 80–90%) and control and combo badly:
- Landstill 4–24%;
- Psychatog 0–11%;
- Mono Blue Storm 0–10%;
- Reanimator about 30–40%.

## Suggested next steps, in order

1. Finish the four experiments above. Adopt the winners, update the results log in `BOT-ROADMAP.md`, commit and merge.
2. **Speed**, if the 96-rollout run wins. Lock in the GC setting, then profile:
   - `Game.LegalActions` is about 25% inclusive in heuristic games;
   - `RestrictionsOn` is about 10%;
   - `StateBasedActions` is about 7%;
   - `ToArray` and `ToList` churn adds more.
3. **Control and combo play.** Read `searchtrace` games with Landstill and Psychatog to find the systematic mistakes.
   The earlier trace showed card draw cast on its own upkeep, Standstill held for many turns, and Wrath cast too late.
   Candidate fixes:
   - archetype-aware evaluation (the role weights);
   - instant-speed timing in the prior;
   - better guesses about hidden cards (roadmap item 13).
4. **Fit the evaluation on search self-play** (roadmap item 6). `evalcheck` only plays heuristic or random agents; a
   search agent option is needed, and the games are expensive.
5. **More playable decks.** This is engine work for the other agent. The most-wanted cards are:
   - Cursed Scroll (9 decks missing only it, 18 in all);
   - Flash of Insight (5, 13);
   - Meddling Mage (5, 10);
   - Sneaky Snacker (4, 24);
   - Mox Diamond, Sylvan Library, Oath of Druids, Lorien Revealed.

   Pauper is mostly blocked by recent cards, with 5 of 134 decks playable.
6. **The tree search at larger budgets**, or with root parallelism and common random numbers, if per-decision time
   grows from speed-ups.

## Published work used

- Cowling, Ward and Powley 2012: ensemble determinization in MTG. https://eprints.whiterose.ac.uk/75050/1/EnsDetMagic.pdf
- Cowling, Powley and Whitehouse 2012: ISMCTS. https://eprints.whiterose.ac.uk/75048/1/CowlingPowleyWhitehouse2012.pdf
- Zhang and Buro 2017: rollout policies for Hearthstone, which found rollout policy quality matters a lot. https://era.library.ualberta.ca/files/cv979v349b/Zhang_Shuyi_201709_MSc.pdf
- Świechowski and Tajmajer: supervised evaluation guidance. https://arxiv.org/pdf/1808.04794
- Mike Flores, "Who's the Beatdown?" (1999): the matchup-role idea behind `Matchup.Role`.

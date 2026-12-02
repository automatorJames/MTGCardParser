# Lookahead: copying a game in progress

Step 1 of the bot work: an agent can copy the game where it stands, play each copy on with its own choices, and see
where each choice leads. The searching bot (flat Monte Carlo, then determinized MCTS) and the board evaluation that
scores where a copy ends up are built on this.

## The API

- `IGameDecisionMaker` (`MTGEngine.Core/Rules/Lookahead.cs`): an agent that's handed the `Game`, not just its
  `GameState`. `Game.Decide` hands it the game; plain `IDecisionMaker`s are unaffected.
- `game.Copy(agents, seed: null, state: null)`: only while a player is choosing an action (`ChooseAction`;
  `game.CanCopy`). The copy shares the immutable `GameState` and gets its own copy of every piece of engine
  bookkeeping. With no seed it draws the same random numbers the original would; with one it draws its own. `state`
  starts it from another state, such as a redeal of hidden cards. Its log starts empty. A copy costs about 30 µs.
- `copy.Continue(maxTurns = 100, throughTurn = null)`: plays the copy on, asking the choosing player the same decision
  again, until the game ends, reaches `maxTurns`, or (with `throughTurn`) that turn is over, leaving the game not
  ended. A copy continues once.
- `HiddenInformation.Redeal(state, viewer, rng)` (`MTGEngine.Core/Model/HiddenInformation.cs`): determinization. Each
  opponent's hand and library are shuffled together and dealt back into the same sizes, and the viewer's library is
  reordered. Cards change places, not objects: ids, zones and positions stay. Not yet modelled: cards the viewer has seen
  (revealed, scried to the top) and face-down cards keep their identities; the viewer knows each opponent's decklist.
  Redeal as the player choosing: the actions the copy offers again are that player's, on cards a redeal leaves alone.
- `GameRandom` (`MTGEngine.Core/Model/GameRandom.cs`): the game's random stream, the same numbers as
  `new Random(seed)`, so seeded games and tests are unchanged, but copyable mid-stream.

Why only at `ChooseAction`: priority is the one point where the engine is between steps of its own, with nothing
resolving or being cast. `Priority()` records where it stands (whose priority, passes in succession, the actions
offered) while the agent chooses, and a copy resumes from that record, then plays the rest of the turn's steps and the
following turns.

## What engine work has to keep

1. **Rules state lives in `GameState`, or in `Game` fields that copy.** `Game.Copy` copies fields by type, found by
   reflection, so most new fields need nothing: values, strings, immutable collections and records are shared, and
   `List`, `HashSet`, `Dictionary` and `Queue` are copied. A field of any other type stops `Copy` with its name
   (`NotSupportedException`): move the state into `GameState`, or teach `Game.CopierFor` the type. A collection holding
   mutable collections would be copied shallowly; don't add one.
2. **Nothing in a step follows its `Priority()` call** (`BeginStep`, `Cleanup`): a copy resumes inside `Priority` and
   carries on with the next step, so code after the call would be skipped in copies.
3. **All randomness goes through `game.Rng`.**

## How it's checked

- `MTGEngine.Tests/LookaheadTests.cs` runs with the engine tests, about 17 s of test time:
  - Copies made at about one action choice in six over six fixture games are replayed with the original's own later
    choices and must ask the same decisions and emit the same events for the rest of the turn and two more. One more
    game replays its copies to the end and compares final states. Since the state is the events applied, the same
    events from the same state mean the same state.
  - A copy starts with every `Game` field equal in content to the original's, and no mutable collection shared. This
    catches sharing that behaviour can miss: a shared `_pending` list was invisible to the replays, because at a
    priority point it holds only an inert event.
  - Games whose agent plays copies a turn ahead at every action choice end exactly as games without the lookahead do.
  - The random stream copies mid-stream and matches `new Random(seed)`. Copying outside an action choice throws. A copy
    stops after the turn it's told to. A redeal shuffles only hidden cards.
  - Each check was confirmed to fail when copying is broken on purpose: a fresh random stream instead of the copied one,
    and lists shared instead of copied.
- `ConsoleUtility copycheck <rules.jsonl> [games] [seed]`: the same check over random decks of every executable corpus
  card, copying at about one action choice in eight and replaying each copy through three more turns. On 2026-12-01: 200
  games and 9,888 copies, none different (8 minutes in Release); and before the horizon was added, 60 games and 1,737
  copies replayed to the end of their games, none different. `tools/verify.sh --copies N` runs it after the simulated
  games; it's opt-in because it costs about 2.5 s a game.
- `ConsoleUtility lookahead-bench <rules.jsonl> [games] [seed]`: copy cost and rollout speed.

## Speed (2026-12-01, corpus decks, random agents, Release build)

| | |
|---|---|
| Copy with a redeal | about 30 µs |
| Rollout through two more turns | mean 38 ms, median 33 ms, p90 72 ms |
| Rollouts a second, one thread | 26 |
| Rollouts a second, 32 logical processors | 167 |

Copying is negligible; playing the copies is the cost, and it's the engine's own speed: random play takes about 15 to
35 ms a turn. Rollouts scale only about 6.5 times across 32 threads, and server GC was slower. The likely cause is
contention in the shared `Characteristics` caches (`ConditionalWeakTable`) or allocation, but that isn't measured yet.
That's a budget of a few hundred two-turn rollouts a second: enough for flat Monte Carlo over a handful of candidate
actions, thin for deep search. Engine speed is the lever for stronger search.

## Next

- Step 2: the board evaluation (life, cards, mana, creature quality, extensible per resource), which scores where a
  rollout ends.
- The searching agent: at each action choice, copies per candidate action, redealt, played on a turn or two by a fast
  heuristic agent, scored, best average chosen. Decisions inside a resolution (targets, modes) stay heuristic, since a
  game can't be copied there.
- Rollout speed: profile a rollout, and the parallel scaling.

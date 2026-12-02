# The searching agent

Steps 3 and 4 of the bot work: an agent that chooses by looking ahead. It copies the game (`LOOKAHEAD.md`), plays the
copies on, and scores where they end with the board evaluation (`EVALUATION.md`).

## How it decides

`MTGEngine.Agents/Search/SearchAgent.cs` is an `IGameDecisionMaker`.

1. **Candidates.** At each `ChooseAction`, the distinct actions offered: two copies of the same card in hand, or the
   same ability on two copies of a permanent, are one candidate. There are at most `MaxCandidates` (10), keeping
   passing, a land and the costliest spells and abilities. A decision with one candidate isn't searched.
2. **Combat plans.** At the last action choice before a declaration, passing is replaced by passing with each of a
   few combat plans (`CombatPlans.cs`):
   - On its own turn, in the beginning of combat step, these are attack plans: none, all, those safe from the blockers,
     the evasive ones, and every subset of up to three attackers.
   - In the declare attackers step of an opponent's turn, these are block plans: none, blocks that survive or trade up,
     a block that kills each attacker it can, and chump blocks when the attack would be lethal.

   A game can't be copied mid-combat, so the winning plan is remembered and used when the declaration comes, cut down
   to what's legal.
3. **Rollouts.** For each candidate and rollout:
   - copy the game and deal the hidden cards again;
   - carry out the candidate (its action, then its attack or block);
   - play on through the end of the next turn (`Horizon` 1), with `RandomAgent` playing both sides;
   - score the result as a chance of winning.
4. **Budget.** `Rollouts` (48 by default) is spent by successive halving: each round gives the remaining candidates an
   equal share, then drops the worse half, until two are left and the better is chosen. Rollout `j` uses the same redeal
   and seeds for every candidate (common random numbers), so they're compared on the same luck. Rollouts run in
   parallel, and a game with a search agent replays from its seed.
5. **Everything else** (targets, modes, attacks and blocks with no plan, yes/no) goes to the fallback agent.

## Checks

`MTGEngine.Tests/SearchTests.cs`:

- With mana for one of a 4/4 and a 1/1, it casts the 4/4. The test fails when the search is inverted to pick the worst
  candidate.
- With the opponent at 4 life behind a 5/5 and three 2/2s on its side, it attacks with all three and wins. The test
  fails with combat plans off: the random agent's attacks miss the lethal one.
- A game with a search agent replays from its seed.

`ConsoleUtility arena <rules.jsonl> [pairs] [seed] [rollouts] [horizon] [combat 1|0]` plays the search agent against
`RandomAgent` over corpus deck pairs. Each pair is played twice, so each agent plays each deck once and each seat once.
The search agent's fallback is a `RandomAgent` too, so the difference is the search alone.

## Results (2026-12-01)

Fifty corpus deck pairs (100 games, seed 100), 64 rollouts a decision, horizon 1, Release build, against
`RandomAgent`:

| Search | Won | Lost | Drawn at turn 25 | Win rate of decided games (95% interval) | Time a searched decision |
|---|---|---|---|---|---|
| actions only | 34 | 29 | 37 | 54.0% (41.8% to 65.7%) | 308 ms |
| actions and combat plans | 39 | 22 | 39 | 63.9% (51.4% to 74.8%) | 385 ms |

- Choosing what to cast alone barely moves the result while attacks and blocks are random. With combat plans, the
  agent wins clearly more often than it loses.
- The two intervals still overlap, so more games are needed to measure the gap well.
- About 30 to 40 decisions a game are searched, so a game against a human would have the bot think for about 0.3 to
  0.4 s at each of those.

## What limits it now, roughly in order

1. **The rollout policy is `RandomAgent` for both sides.** Every rollout plays out with random attacks, blocks and
   targets, so the lookahead sees a noisy future, and the opponent is modelled as a random player. A fast heuristic
   rollout agent (sensible attacks and blocks, targets by the evaluation) is the biggest lever. The search agent with
   rollouts of 1 or 2 could even play rollouts for itself, at a cost.
2. **Targets, modes and X are still the fallback's.** They're decided mid-casting, where the game can't be copied. They
   could be planned like combat (choose "cast Bolt at that creature" as a candidate and carry it out when the target
   prompt comes), or scored one ply by evaluating the obvious outcome.
3. **Draws.** A third of games reach the 25-turn limit, so a third of the games say nothing. The arena should play
   longer games, or score a draw as half.
4. **Measurement.** 100 games gives intervals about ±12 points. Comparing variants well needs several hundred games
   each, which means faster rollouts (`LOOKAHEAD.md`: engine speed, parallel scaling).
5. **The evaluation's weights** are hand-set (`EVALUATION.md`). Tuning them on the search agent's own games is step 5.

## Work in progress (2026-12-01, second session)

- **Target prompts now carry their source and the target's selector** (`ChooseTargets.Source`, `ChooseTargets.Slot`;
  `Game.ChooseTargetsFor` fills them). `Heuristics/TargetIntent.cs` uses them to find the effect the target is for and
  judges whether it harms the target (damage with its amount, destroy, exile, tap, -N/-N, bounce, counter) or helps it.
- **`Heuristics/HeuristicAgent.cs`:** a fast rule-of-thumb agent.
  - Plays a land, then its costliest castable spell.
  - Aims harm at the opponent's best target (damage at a creature it kills, or at a player it kills) and help at its own.
  - Discards and sacrifices its least valuable cards.
  - Attacks safely, or all-out when that's lethal (`CombatPlans.SensibleAttack`), and blocks well, chumping only against
    lethal (`CombatPlans.Sensible`).
  - Checked by `HeuristicTests`: Bolt kills the bear rather than chipping the giant, and goes face when that's lethal;
    Terror takes the giant; Giant Growth pumps its own creature.
- **Arena:** `arena rules.jsonl a=… b=… pairs= seed= rollouts= horizon= combat= maxturns=40 coherent=1`, with agents
  `random`, `heuristic`, `search` (heuristic rollouts and fallback) and `search-random`. Draws count half in the score.
- **Coherent decks (`CorpusDecks.Coherent`):** two colors, castable spells of mana value 1 to 6, 14 creatures, 9 other
  spells and 17 lands. The old decks drew spells of any color, so most couldn't be cast, and the games measured luck:
  - With the old decks, the heuristic agent scored only 50–55% against random at every attack aggression tried.
  - With coherent decks (200 games), it won 138, lost 61 and drew 1: 69.3%, 95% interval 62.6% to 75.3%.
  - The search results above used the old decks and should be measured again.

Still to do:
- Measure `search` (heuristic rollouts) against `heuristic` and `random` on coherent decks.
- Plan targets in the search, like combat.
- Profile rollouts and their parallel scaling.

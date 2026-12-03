# The searching agent

Steps 3 and 4 of the bot work: an agent that chooses by looking ahead. It copies the game (`LOOKAHEAD.md`), plays the
copies on, and scores where they end with the board evaluation (`EVALUATION.md`).

## How it decides

`MTGEngine.Agents/Search/SearchAgent.cs` is an `IGameDecisionMaker`.

1. **Candidates.** At each `ChooseAction`, the distinct actions offered: two copies of the same card in hand, or the
   same ability on two copies of a permanent, are one candidate. There are at most `MaxCandidates` (10), keeping
   passing, a land and the costliest spells and abilities. With `Prune` (off by default: with the prior, it lost to neither, 47% over 300 games; alone, it's being measured again), mana abilities on their own aren't
   candidates (costs tap for mana as they're paid), and neither is passing while a land can be played (a land's worth
   shows only past the horizon). A decision with one candidate isn't searched.
2. **Target plans.** A spell or ability that targets becomes one candidate for each of its `TargetOptions` (3) likeliest
   targets, ranked by `HeuristicAgent.Rank`. Its target prompt is found by starting the action on a copy of the game and
   stopping there. The chosen target is carried out when the prompt comes, in rollouts and in the real game. A modal
   spell becomes one candidate per mode (up to four), each with its own likeliest targets, found the same way. X is
   still the fallback's.
3. **Combat plans.** At the last action choice before a declaration, passing is replaced by passing with each of a
   few combat plans (`CombatPlans.cs`):
   - On its own turn, in the beginning of combat step, these are attack plans: none, all, those safe from the blockers,
     the evasive ones, and every subset of up to three attackers.
   - In the declare attackers step of an opponent's turn, these are block plans: none, blocks that survive or trade up,
     a block that kills each attacker it can, and chump blocks when the attack would be lethal.

   A game can't be copied mid-combat, so the winning plan is remembered and used when the declaration comes, cut down
   to what's legal.
4. **Rollouts.** For each candidate and rollout:
   - copy the game and deal the hidden cards again;
   - carry out the candidate (its action and target, then its attack or block);
   - play on through the end of the next turn (`Horizon` 1), with the `RolloutPolicy` playing both sides;
   - score the result as a chance of winning.

   The arena's `search` uses `HeuristicAgent` as the rollout policy and as the fallback. `SearchOptions` alone defaults
   to `RandomAgent`.
5. **Budget.** `Rollouts` (24 by default: 48 and 96 played no better at horizon 1) is spent by successive halving: each round gives the remaining candidates an
   equal share, then drops the worse half, until two are left and the better is chosen. Rollout `j` uses the same redeal
   and seeds for every candidate (common random numbers), so they're compared on the same luck. Rollouts run in
   parallel, and a game with a search agent replays from its seed, on any machine (`Seeds.Combine`: `HashCode.Combine`
   is seeded at random for each process, so seeds made with it differed every run).
6. **The prior.** When the fallback's own choice scores within `PriorMargin` (0.02 by default; 0 turns it off. Alone, it beat no prior 53.7% over 272 games, pairs 18–8) of the winner, the fallback's
   choice is played. Rollouts can't tell such candidates apart, and the fallback's rules of thumb (draw at the end of
   the opponent's turn, keep removal for an attack) usually can.
7. **Everything else** (X, attacks and blocks with no plan, yes/no, costs) goes to the fallback agent.

`ConsoleUtility searchtrace rules.jsonl [decks=premodern] [seed=1] [deck=psychatog] [against=goblins] [keystops=1]`
plays one game of the search against the heuristic agent and prints every searched decision with its candidates,
rollouts and win chances, and once a turn the searcher's hand and both boards, for reading what it does. `deck=` and
`against=` choose the archetypes (any part of the name).

With `KeyStops` (on by default; `keystops=0` in the arena turns it off), the search runs only at the priority stops
where acting can matter (`SearchAgent.KeyStop`): anything on the stack; its own main phases and combat up to blockers;
an opponent's start of combat, attack and end step. The rest (upkeeps, draw steps, combat damage, end of combat, an
opponent's main phases with the stack empty, its own end step) go to the fallback. Rollouts can't tell acting there from
acting at the next stop, yet each cost a full search, and they're where the search cast card draw on its own upkeep.
Against the full search it scored 51.3% over 300 games (pairs 12–8), with a third fewer searched decisions and a
quarter less time a game.

### The tree search

`TreeSearchAgent.cs` is information-set Monte Carlo tree search (Cowling, Powley and Whitehouse 2012). Each decision
grows a tree over redealt copies: action choices, targets, attack and block plans, modes, yes-or-no questions and
numbers are its levels (the opponent's too, unless `OpponentLevels` is off). An iteration walks down by UCB, adds one
move, then rolls out with the heuristic. After the move played, the tree's line is followed through the decisions that
can't be copied. At the same budget of 48 it loses to the flat search (43% and 39% on Premodern, see
`BOT-ROADMAP.md`): it spends iterations growing deeper levels, where the flat search compares root moves on the same
luck. It stays as the arena's `tree` agent for larger budgets.

## The heuristic agent

`MTGEngine.Agents/Heuristics/HeuristicAgent.cs` plays by rules of thumb. It is fast enough to play both sides of
rollouts, and it is the search's fallback.

- **Mulligans.** With mulligans on (`Game.Start(mulligans: true)`, the arena's default), it keeps a seven with two to
  five lands and an early spell, and bottoms extra lands, then its costliest spells (`Mulligans.cs`).
- **Actions.** On its own main phase, it plays the land that adds the most colours its hand needs (a fetch land counting
  the colours it can find, and fetching the one that adds a needed colour), then casts by role
  (`CardRoles.cs`): permanents and sorcery-speed spells on its own main phase, removal there when the opponent has a
  creature or during the opponent's attack, sweepers only when behind, counterspells at an opponent's spell, tricks
  once blocks are known, instant card draw at the end of the opponent's turn.
- **Creature lands** (`Role.Animate`) are made creatures at the start of its own combat when no untapped creature of
  the opponent's could block one and kill it, and in the opponent's attack when there's an attacker one could block and
  survive or kill. From three lands in play, a creature land is played over a basic of the same colours.
- **Mana sources payment doesn't tap by itself:** those that sacrifice themselves (Lotus Petal) and those that make
  mana "for each" (Gaea's Cradle, Priest of Titania). On its own main phase, when a spell in hand isn't castable but
  could be with their mana too, the heuristic activates one, tap-only ones first (`ramp`). Pain lands' colours are
  tapped by payment itself, with their damage.
- **Nothing to return:** a spell that puts cards from graveyards onto the battlefield without targeting them (Exhume)
  isn't cast when its caster's graveyard has no card of the kind (`reanimate`). A trace showed the rollouts casting
  Lotus Petal and Exhume for nothing, which made playing a land look two cards worse than passing.
- **Abilities** get roles the same way: searches (fetch lands) at once, cycling at the end of the opponent's turn,
  removal like removal spells, pumps in combat. Other abilities are used at a 0.08 chance, at most four times a turn
  each; random use at 0.25 was costing games.
- **Yes or no:** always yes (kicker, "you may", paying for an unless).
- **Targets.** They go where the effect wants them. Target prompts carry their source and the target's selector
  (`ChooseTargets.Source`, `ChooseTargets.Slot`), and `TargetIntent` finds the effect a target is for. It judges
  whether the effect harms the target (damage with its amount, destroy, exile, tap, -N/-N, -1/-1 counters, bounce,
  counter, gain control) or helps it (+N/+N, +1/+1 counters, untap, regenerate, grant an ability).
  - Harm goes at the opponent's most valuable target: damage at a creature it kills, at the player when that's lethal,
    and at the player rather than a creature it can't kill.
  - Help goes on its own most valuable creature.
- **Losses.** It discards and sacrifices its least valuable cards.
- **Combat.** It attacks with everything when that's lethal through the blockers, and otherwise with the attackers
  that are safe (`CombatPlans.SensibleAttack`). It blocks when the block survives or trades up, and chump-blocks only
  against a lethal attack (`CombatPlans.Sensible`).

## Checks

`MTGEngine.Tests/SearchTests.cs`:

- With mana for one of a 4/4 and a 1/1, it casts the 4/4. The test fails when the search is inverted to pick the worst
  candidate.
- With the opponent at 4 life behind a 5/5 and three 2/2s on its side, it attacks with all three and wins. The test
  fails with combat plans off: the random agent's attacks miss the lethal one.
- With the opponent at 3 life behind a bear and a giant, it casts Lightning Bolt at the opponent and wins. The test
  fails with target planning off (`TargetOptions: 1`): the fallback there never gets to aim, so the search doesn't cast
  the Bolt at all.
- A game with a search agent replays from its seed.

`MTGEngine.Tests/HeuristicTests.cs`:

- What a target is for is read from the card: Bolt harms for 3, Terror harms, Giant Growth helps.
- Bolt kills the bear rather than chipping the giant, and goes at the opponent when that wins.
- Terror takes the opponent's giant, and Giant Growth goes on the agent's own creature.

The arena command is:

```
ConsoleUtility arena <rules.jsonl> [a=search] [b=random] [pairs=20] [seed=1] [rollouts=24] [horizon=1] [combat=1] [maxturns=40] [coherent=1] [parallel=4]
```

It plays agent A against agent B. The agents are `random`, `heuristic`, `search` (heuristic rollouts and fallback) and
`search-random` (random rollouts and fallback). Each deck pair is played twice, so each agent plays each deck once and
each seat once. A game still going at `maxturns` is a draw, and the score counts it as half a win. `parallel` games
are played at once; each is seeded on its own, so the results are the same as playing them one by one.

**Decks.** The decks are coherent (`CorpusDecks.Coherent`): two colors, castable spells of mana value 1 to 6,
14 creatures, 9 other spells and 17 basic lands. The first arena's decks drew spells of any color, so most couldn't be
cast and the games measured luck:
- With those decks, the heuristic agent scored only 50–55% against random at every attack aggression tried.
- With coherent decks, it scores 69%.

## Results

### 2026-12-02: coherent decks, play to turn 40

Fifty deck pairs (100 games) for each search row, and 100 pairs (200 games) for the heuristic row. All use seed 100,
48 rollouts a decision and horizon 1, on a Release build:

| A against B | Won | Lost | Drawn | Score (95% interval of decided games) | Time a searched decision |
|---|---|---|---|---|---|
| heuristic against random | 138 | 61 | 1 | 69.3% (62.6% to 75.3%) | |
| search against random | 75 | 25 | 0 | 75.0% (65.7% to 82.5%) | 363 ms |
| search against heuristic, before target plans and the speed-up | 68 | 31 | 1 | 68.5% (59.0% to 77.0%) | 1,240 ms |
| search against heuristic | 70 | 29 | 1 | 70.5% (61.1% to 78.8%) | 574 ms |

- **The search plays clearly better than the heuristic agent.** It wins about 70% against the same decks and seats.
  - Target plans add little measurable on top of that: two points, well within the interval.
- **Against random, the search scores only a little more than the heuristic agent does** (75% against 69%). Random
  decks and random draws still decide about a quarter of these games whatever the play: mana screw, or a deck that
  is weak on the day.
  - Search against heuristic is the more telling comparison: the opponent plays sensibly, so better play shows.
- **Speed.** About 70 decisions a game are searched, at 0.4 to 0.6 s each, with four games sharing the 32 threads.
  Against a human the bot would think a fraction of a second at each.

### Speed

A profile of an arena run showed `Characteristics.StaticEffects` at 35% of the work, and much of the rest waiting on the
garbage collector. Every object's characteristics rebuilt the list of static effects on the battlefield. It is now
worked out once per game state, like characteristics (`ActiveStatics` too).

The effect, measured with an arena running alongside:

| Measure | Before | After |
|---|---|---|
| Turn of a plain random game | 47.8 ms | 22.8 ms |
| Rollout through two turns | 116 ms | 44 ms |
| Rollouts a second, one thread | 9 | 23 |
| Rollouts a second, 32 threads | 54 | 128 |

The engine tests run in 19 s instead of 35 s.

What's left is spread out: listing legal actions about 7%, restrictions about 3%, triggers about 2%. Within one decision,
parallel scaling is still limited by the successive-halving rounds: the first round has about 20 rollouts, and each
round waits for its slowest rollout. The arena makes up for that by playing games side by side (`parallel`).

### 2026-12-01: first arena, any-color decks, turn 25, random rollouts

Fifty corpus deck pairs (100 games, seed 100), 64 rollouts a decision, horizon 1, against `RandomAgent`:

| Search | Won | Lost | Drawn at turn 25 | Win rate of decided games (95% interval) | Time a searched decision |
|---|---|---|---|---|---|
| actions only | 34 | 29 | 37 | 54.0% (41.8% to 65.7%) | 308 ms |
| actions and combat plans | 39 | 22 | 39 | 63.9% (51.4% to 74.8%) | 385 ms |

These games mostly measured deck luck (see Decks above), and a third of them were drawn.

## What limits it now, roughly in order

1. **Measurement.** 100 games gives intervals of about ±9 points, so small improvements, such as target plans, don't
   show. Comparing variants well needs several hundred games each; at the current speed that's about an hour per
   variant in the arena. The arena's `stop=1` ends a run once the deck pairs settle it at 99%.
2. **The evaluation's weights** are hand-set (`EVALUATION.md`). The fit on random games suggested the clock is
   underweighted about 8×. Tuning them on the search's own games is step 5, the tuning harness.
3. **Horizon and budget.** Horizon 1 sees to the end of the next turn. Longer horizons, or more rollouts, cost time
   linearly. Whether they pay is a tuning question for step 5.
4. **X and costs** are still the fallback's (modes are planned). They could be planned the same way, through a probe
   that stops at the prompt.
5. **The heuristic agent** is simple: it doesn't hold back removal for a better target, or bluff, or play around
   tricks. A better rollout policy improves the search directly.

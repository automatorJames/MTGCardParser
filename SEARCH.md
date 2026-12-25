# How the search works

The searching bot picks a move by trying each sensible option in copies of the game, playing those copies forward a
short way, and keeping the option that leaves it best placed. This page explains how it does that, the simpler
rules-of-thumb bot it leans on, how both are tested, and what has been measured.

> [!NOTE]
> **Related notes:** `LOOKAHEAD.md` covers how a game is copied, `EVALUATION.md` how a board is scored, and
> `BOT-ROADMAP.md` the plan and every arena result since the ones below.

## At a glance

These are the search's settings, with their defaults. In an arena, each can be changed per agent, as in
`a=search,rollouts=16`.

| Setting | Default | What it controls |
|---|---|---|
| `candidates` | 10 | The most options compared at one decision |
| `targets` | 3 | How many of a targeting spell's likeliest targets are tried |
| `combat` | on | Whether whole attack and block plans are compared |
| `rollouts` | 24 | Copies of the game played forward for one decision |
| `horizon` | 1 | Turns played past the current one before the board is scored |
| `prior` | 0.02 | How close the heuristic's own pick must score to be preferred |
| `keystops` | on | Whether the search runs only where acting can matter |
| `prune` | off | Whether options that are never better are left out |
| `read` | on | Whether the opponent's unseen cards are guessed (on) or known (off, a cheat) |

## How a decision is made

The search lives in `MTGEngine.Agents/Search/SearchAgent.cs`. Each time the bot may act, it works through the steps
below.

### 1. Decide whether to search at all

The search runs only at the moments where acting can matter, its **key stops**:

- whenever anything is on the stack;
- in its own main phases, and in its own combat up to the declaration of blockers;
- at the opponent's beginning of combat, declare-attackers step, and end step.

Everywhere else, the heuristic agent decides on its own. That covers upkeeps, draw steps, combat damage, the end of
combat, the opponent's main phases with an empty stack, and the bot's own end step. Rollouts can't tell acting at
those moments from acting at the next stop, yet each would cost a full search. It was at such moments that the search
used to cast card draw during its own upkeep.

A decision with only one candidate isn't searched either.

> [!TIP]
> Key stops scored 51.3% against searching everywhere (300 games), with a third fewer searched decisions and a
> quarter less time a game. `keystops=0` turns them off.

### 2. List the candidates

A **candidate** is one option the bot might take. The list starts from the actions the rules allow, with duplicates
merged: two copies of the same card in hand, or the same ability on two copies of a permanent, are one candidate.

When there are more than 10, the search keeps:

1. passing (doing nothing for now);
2. playing a land, if one can be played;
3. the most expensive spells and abilities, until there are 10.

**Pruning** (off by default) leaves out two more kinds of option: activating a mana ability on its own, since paying a
cost taps for mana anyway, and passing while a land could be played, since a land's value only shows beyond the
horizon. It measured slightly worse twice (47% alongside the prior, 48.0% on its own), so it stays off.

**What can wait for the attack** (`Lurks`, on by default; the arena's and the service's `lurks`): on the opponent's turn,
before attackers are declared, a creature that could be cast as well afterwards isn't a candidate (one with flash, or one an
instant makes). It is only left out when casting it and passing come to the same position but for the creature. An answer to
the stack, a creature given up for an edict, one tapped as it arrives or a card about to be discarded is weighed as before.

**What can wait for the blocks** (`Blocked`, on by default; `blocked`): once its own attackers are declared, a pump, an aura or
creature with flash, an ability or a creature turned up isn't a candidate before the opponent has blocked, when carrying it
out leaves every creature able to block the same attackers as before, and no life or card changes but the card itself. What
gives flying or menace, taps or removes a blocker, answers the stack or sets off something else is weighed as before. A helping
aura with flash is held before the attack too, as `HoldTricks` holds an instant, only with `HeldAuras` (off). A flash creature that does nothing for the
attack waits past it, for the opponent's turn (`Midway`).

### 3. Split targeting spells by target, and modal spells by mode

A spell or ability that targets becomes several candidates, one for each of its three likeliest targets, as ranked by
`HeuristicAgent.Rank`. To find out what it can target, the search starts casting it on a copy of the game and stops
at the target prompt. When that prompt comes up for real, in a rollout or in the actual game, the planned target is
chosen.

For what takes a permanent away, or its abilities, a target counts for what it lends the others too (`Lends`, on by default;
the arena's and the service's `lends`): their creatures as they are, less as they would be without it. A creature so moved
up is tried besides the likeliest three by body, not instead of one of them.

A modal spell becomes one candidate per mode (up to four), each with its own likeliest targets, found the same way.

The value of X is not planned yet: the heuristic agent still chooses it.

**The better of two targets** (`Better`, on by default; `better`): when the chosen play aims at one creature of the opponent's,
and the same play at another scored within the margin of the fallback's own choice (`PriorMargin`, .02, scaled) on the same deals, it goes to the other if
that one is the better beyond doubt (`BetterTargets`): at least as good in power, toughness, keywords, abilities, counters, being untapped and
able to fight, with nothing harmful attached, and better in one of them, and the effect does to it what it does to the first.
Where each is better in something, where the better one does something as it dies or has ward, or the effect isn't understood, the choice stands. A
face-down creature is judged by what it looks like. The same goes for targets chosen as something arrives or triggers (`Within`).

### 4. Compare whole combat plans

At the last choice before attackers or blockers are declared, the search replaces "pass" with "pass, then follow this
combat plan", once for each plan (`CombatPlans.cs`).

**Attack plans**, at the beginning of combat on its own turn:

- no attack;
- attack with everything;
- attack only with the creatures that are safe from the opponent's blockers;
- attack only with the evasive creatures;
- every group of up to three attackers.

**Block plans**, in the declare-attackers step of the opponent's turn:

- no blocks;
- the blocks that survive or trade up;
- a block that kills each attacker that can be killed;
- chump blocks, when the attack would otherwise be lethal.

A game can't be copied in the middle of combat, so the winning plan is remembered and carried out when the
declaration comes, trimmed to whatever is still legal by then.

### 5. Play rollouts

A **rollout** tests one candidate in one copy of the game:

1. Copy the game, and deal again the cards the bot can't see: its own library, and the opponent's hand and library.
2. Carry out the candidate: its action and target, then its attack or block plan.
3. Play on to the end of the next turn (a horizon of 1), with the heuristic agent playing both sides.
4. Score the resulting board as a chance of winning, using the board evaluation (`EVALUATION.md`).

**Dealing the opponent's unseen cards.** By default, the bot guesses which deck the opponent is playing. It weighs each
of the format's known decklists by how likely that list was to produce the cards seen so far, and deals from those.
That is fair play: a human could do the same. Setting `read=0` deals from the opponent's actual deck instead, which is
cheating, and is kept only for experiments.

### 6. Spend the rollouts where they matter

Each decision gets 24 rollouts, shared out by **successive halving**. Each round gives every remaining candidate an
equal share of rollouts, then drops the worse half. When two candidates are left, the better one wins.

Two details keep the comparison fair and repeatable:

- **Same luck for everyone.** Rollout number *j* uses the same redeal and the same random seed for every candidate, so
  candidates are compared on the same draws ("common random numbers").
- **Repeatable games.** Seeds are derived with `Seeds.Combine`, so a game replays identically from its seed on any
  machine. (.NET's `HashCode.Combine`, used before, is randomized for each process, so seeds made with it changed from
  run to run.)

Rollouts run in parallel.

> [!TIP]
> 48 and 96 rollouts played no better than 24. 12 played clearly worse (44.0%).

### 7. Prefer the heuristic's own pick in a near tie

If the heuristic agent's own choice scores within 0.02 of the winner, the bot plays the heuristic's choice instead.
Rollouts can't reliably separate options that close, and the rules of thumb often can, such as drawing cards at the
end of the opponent's turn or saving removal for an attacker.

> [!TIP]
> This **prior** scored 53.7% against no prior (272 games). Margins of 0.01 and 0.05 played no better than 0.02.
> `prior=0` turns it off.

### 8. Leave the rest to the heuristic agent

Choices the search doesn't plan go to the heuristic agent: the value of X, attacks and blocks without a plan,
yes-or-no questions, and how costs are paid.

In the arena, `search` uses the heuristic agent both for rollouts and for these choices. On its own, `SearchOptions`
defaults to the random agent for both.

With `Within` (the arena's and the service's `within=1`, off by default), what is asked while something resolves is weighed
too: a discard, a card to take, a surveil, a sacrifice, a mode, a target, yes or no, on either player's turn. A game can only
be copied where a player has priority, so the search comes to the question again: the game keeps a copy from the last such
point and every answer since (`Game.Remember`, `Game.Way`), a rollout replays them, and at the question the answers part.

- **Nothing unseen is dealt as it lies.** The cards are dealt as the player knows them at the question: what it has drawn or
  been shown on the way stays in its place, everything else changes places. `WithinTests` asks again with the unseen cards
  lying otherwise and wants the same estimates to the last digit.
- **A deal that leads elsewhere is thrown away**: every earlier answer must still fit, and all the player sees must be the same.
- **It looks through the player's own next turn**, for a card kept shows its worth when it can be used.
- At most six answers are weighed, the heuristic agent's first; it keeps a near tie, as for a play.

## Watching it think

```
ConsoleUtility searchtrace rules.jsonl [decks=premodern] [seed=1] [deck=psychatog] [against=goblins] [keystops=1]
```

This plays one game of the search against the heuristic agent and prints every searched decision: its candidates,
their rollouts, and their chances of winning. Once a turn, it also prints the searcher's hand and both boards. `deck=`
and `against=` choose the two archetypes by any part of their names.

## The tree search, an alternative

`TreeSearchAgent.cs` is an information-set Monte Carlo tree search (Cowling, Powley, and Whitehouse, 2012). For each
decision, it grows a tree over redealt copies of the game. Its levels are action choices, targets, attack and block
plans, modes, yes-or-no questions, and numbers, including the opponent's choices unless `OpponentLevels` is off. Each
iteration walks down the tree by UCB, adds one move, and then plays a rollout with the heuristic agent. After a move
is played, the tree's line is followed through the decisions that can't be copied.

At the same budget of 48, it loses to the flat search (43% and 39% on Premodern; see `BOT-ROADMAP.md`). Even with
four times the budget, 96 iterations against the flat search's 24 rollouts, it still loses: 43.2% over 234 games,
stopped early once the result was settled at 99%. It spends its iterations growing deeper levels, while the flat
search compares the moves available now on the same luck. It remains available as the arena's `tree` agent, but it is
no longer a path forward.

## The heuristic agent

`MTGEngine.Agents/Heuristics/HeuristicAgent.cs` plays by rules of thumb. It is fast enough to play both sides of every
rollout, and it makes the choices the search leaves to it.

| Situation | What it does |
|---|---|
| **Mulligans** | Keeps a seven-card hand with two to five lands and an early spell. When it mulligans, it puts extra lands on the bottom first, then its most expensive spells (`Mulligans.cs`). Mulligans are on in the arena (`Game.Start(mulligans: true)`). |
| **Lands** | On its own main phase, plays the land that adds the most colors its hand needs. A fetch land counts the colors it can find, and fetches one that adds a needed color. From three lands in play on, it prefers a creature land to a basic of the same colors. |
| **Casting spells** | Casts each card according to its role (`CardRoles.cs`): permanents and sorcery-speed spells in its own main phase; removal there when the opponent has a creature, or during the opponent's attack; sweepers only when behind on creatures; counterspells when the opponent casts a spell; combat tricks once blocks are known; and instant-speed card draw and permanents with flash at the end of the opponent's turn. With `ambush=1` (off by default, for the rollouts only) a creature is cast once the opponent's attackers are declared, when it kills one, survives its block or saves the game (`Ambush.cs`). |
| **Creature lands** | Turns them into creatures at the start of its own combat when none of the opponent's untapped creatures could block one and kill it. During the opponent's attack, it does so when one could block an attacker and survive or kill it. |
| **Extra mana** | Some mana sources aren't tapped by paying a cost automatically: those that sacrifice themselves (Lotus Petal), and those that make mana "for each" of something (Gaea's Cradle, Priest of Titania). In its own main phase, when a spell in hand could be cast only with their mana, it activates one, tap-only sources first. Pain lands are tapped by paying a cost like any land, and deal their damage then. |
| **Open mana** | Several rules ask how much mana a player could still make (`Restraint.ManaAvailable`): what is in the pool, and one for each untapped land or other permanent with a mana ability. A land manifested face down isn't counted: it is a 2/2 without abilities. Until December 25, 2026 it was, so a Forest under a manifested creature seemed to pay for an instant in hand. The correction has no switch and was never measured by a match, and it reaches the rollouts' player as well as the search, since both use the same count. |
| **Graveyard spells** | Doesn't cast a spell that returns cards from graveyards without targeting them (Exhume) when its own graveyard has nothing of the right kind. A trace showed rollouts casting Lotus Petal and Exhume for nothing, which made playing a land look two cards worse than passing. |
| **Activated abilities** | Uses them by role, as with spells: searches (fetch lands) at once, cycling at the end of the opponent's turn, removal like removal spells, and pumps in combat. Any other ability is used with a chance of 0.08, at most four times a turn each; a chance of 0.25 was costing games. |
| **Yes or no** | Always answers yes: to kicker, to "you may", and to paying for an "unless". |
| **Targets** | Aims each effect where it does the most good (see below). |
| **Losing cards** | Discards and sacrifices its least valuable cards. |
| **Naming cards** | For "choose a card name" (Cabal Therapy, Meddling Mage): at its own hand, the big creature it can't cast soon, for Reanimator to return; at an opponent's, a card it knows is there, else the card of theirs it has seen most. Over three paired tests this changed 61 outcomes, 40 for the better. |
| **Discard outlets** | A reanimator holding a reanimation spell and a creature it can't cast soon uses a discard-cost ability (Putrid Imp) on its own main phase, putting the creature in the graveyard; read as a combat trick, it was used only in combat. The heuristic playing Reanimator went from 29% to 38%; with the search, four paired tests were even (48 outcomes better, 44 worse). |
| **Lands that count** | A land whose mana counts permanents (Gaea's Cradle: one green for each creature) counts as making none while its controller has fewer than two of them, so a basic is played first. Heuristic pairs on Elves and Survival changed 169 outcomes, 92 for the better. |
| **Combat** | Attacks with everything when that is lethal through the opponent's blockers, and otherwise with the attackers that are safe (`CombatPlans.SensibleAttack`). Blocks when the blocker survives or trades up, and chump-blocks only against a lethal attack (`CombatPlans.Sensible`). |

**How it aims.** Every target prompt carries the spell or ability it comes from and the part of the card that does
the targeting (`ChooseTargets.Source`, `ChooseTargets.Slot`). From these, `TargetIntent` works out what the effect does
to its target:

- **Harm:** damage (and how much), destroy, exile, tap, -N/-N, -1/-1 counters, return to hand, counter, or gain
  control. Harm goes at the opponent's most valuable target. Damage goes at a creature it kills, at the player when
  that is lethal, and at the player rather than at a creature it can't kill.
- **Help:** +N/+N, +1/+1 counters, untap, regenerate, or grant an ability. Help goes on its own most valuable creature.

## Tests

`MTGEngine.Tests/SearchTests.cs` checks that the search:

- casts the 4/4 rather than the 1/1 when it can afford only one. This fails if the search is inverted to pick the
  worst candidate.
- attacks with all three 2/2s for the win when the opponent is at 4 life behind a 5/5. This fails with combat plans
  off: the random agent's attacks miss the lethal one.
- casts Lightning Bolt at the opponent for the win when they're at 3 life behind a bear and a giant. This fails with
  target planning off (`TargetOptions: 1`): the fallback never gets to aim, so the search doesn't cast the Bolt at all.
- replays a game identically from its seed.

`MTGEngine.Tests/HeuristicTests.cs` checks that the heuristic agent:

- reads what a target is for from the card: Bolt harms for 3, Terror harms, and Giant Growth helps;
- kills the bear with Bolt rather than chipping the giant, and aims at the opponent when that wins;
- takes the opponent's giant with Terror, and puts Giant Growth on its own creature.

## Running an arena

```
ConsoleUtility arena <rules.jsonl> [a=search] [b=random] [decks=premodern] [pairs=20] [seed=1] [stop=1] [workers=1] [parallel=cores/2] [maxturns=40]
```

An arena plays agent A against agent B. The agents are `random`, `heuristic`, `search` (with heuristic rollouts and
fallback), `search-random` (with random ones), and `tree`.

- **Fair pairings.** Each pair of decks is played twice, so each agent plays each deck once and each seat once.
- **Draws.** A game still going at turn `maxturns` is a draw, and counts as half a win.
- **Early stop.** With `stop=1`, the arena stops once the deck pairs that one side won both games of settle which agent
  is better, at 99% confidence.
- **Many machines.** With `workers=1`, this machine and every bot worker in `keys.json` share the games
  (`MTGBotWorker/README.md`). Each game is seeded on its own, so the results are the same wherever, and in whatever
  order, the games are played.

**Decks.** `decks=premodern` pairs two playable tournament decks of different archetypes. Without it, the arena builds
coherent decks from the card corpus (`CorpusDecks.Coherent`): two colors, castable spells of mana value 1 to 6, 14
creatures, 9 other spells, and 17 basic lands. The very first arena drew spells of any color, so most couldn't be cast
and the games measured luck. With those decks, the heuristic agent scored only 50–55% against random at every attack
aggression tried. With coherent decks, it scores 69%.

## Early results

Later results, on Premodern decks, are in `BOT-ROADMAP.md`.

### December 2, 2026: coherent decks, played to turn 40

Each search row is 50 deck pairs (100 games); the heuristic row is 100 pairs (200 games). All use seed 100, 48
rollouts a decision, and a horizon of 1, on a Release build.

| A against B | Won | Lost | Drawn | Score (95% interval of decided games) | Time per searched decision |
|---|---:|---:|---:|---|---:|
| heuristic against random | 138 | 61 | 1 | 69.3% (62.6% to 75.3%) | |
| search against random | 75 | 25 | 0 | 75.0% (65.7% to 82.5%) | 363 ms |
| search against heuristic, before target plans and the speed-up | 68 | 31 | 1 | 68.5% (59.0% to 77.0%) | 1,240 ms |
| search against heuristic | 70 | 29 | 1 | 70.5% (61.1% to 78.8%) | 574 ms |

- **The search plays clearly better than the heuristic agent,** winning about 70% with the same decks and seats.
  Target plans added two points on top of that, well within the margin of error.
- **Against random, the search scores only a little more than the heuristic agent** (75% against 69%). Random decks
  and draws still decide about a quarter of these games however well either side plays, through mana screw or a deck
  that's weak on the day. Search against heuristic is the more telling comparison: the opponent plays sensibly, so
  better play shows.
- **Speed.** About 70 decisions a game were searched, at 0.4 to 0.6 seconds each, with four games sharing 32 threads.
  Against a human, the bot would think for a fraction of a second at each.

### Making it faster

A profile of an arena run showed `Characteristics.StaticEffects` taking 35% of the work, and much of the rest waiting
on the garbage collector. Every object's characteristics rebuilt the list of static effects on the battlefield. That
list is now worked out once per game state, like characteristics (and `ActiveStatics` too).

| Measure, with an arena running alongside | Before | After |
|---|---:|---:|
| One turn of a plain random game | 47.8 ms | 22.8 ms |
| A rollout through two turns | 116 ms | 44 ms |
| Rollouts a second, one thread | 9 | 23 |
| Rollouts a second, 32 threads | 54 | 128 |

The engine tests now run in 19 seconds instead of 35.

What's left is spread out: listing legal actions takes about 7%, restrictions about 3%, and triggers about 2%. Within
one decision, parallel speed-up is limited by the rounds of successive halving: the first round has about 20 rollouts,
and each round waits for its slowest one. The arena makes up for that by playing many games side by side.

### December 1, 2026: the first arena

Fifty corpus deck pairs (100 games, seed 100) with any-color decks, played to turn 25, with 64 random rollouts a
decision and a horizon of 1, against the random agent:

| Search | Won | Lost | Drawn at turn 25 | Win rate of decided games (95% interval) | Time per searched decision |
|---|---:|---:|---:|---|---:|
| actions only | 34 | 29 | 37 | 54.0% (41.8% to 65.7%) | 308 ms |
| actions and combat plans | 39 | 22 | 39 | 63.9% (51.4% to 74.8%) | 385 ms |

These games mostly measured deck luck (see **Decks** above), and a third of them were drawn.

## What limits it now

1. **The board evaluation sees too little** (`EVALUATION.md`). Its weights are not the problem: weights fitted on
   1,200 of the search's own games predicted the winner barely better than the hand-set ones (71.7% against 70.9%)
   and played no better (48.0%). Gains now need new things for it to count, not new weights for the old ones.
2. **The value of X and how costs are paid** are still left to the heuristic agent. Modes are planned; these could be
   planned the same way, by stopping a copy of the game at the prompt.
3. **The heuristic agent is simple.** It doesn't hold back removal for a better target, bluff, or play around combat
   tricks. Since it plays every rollout, a better heuristic directly improves the search.

Settled since this list was first written: **measurement** (arenas now play 300 games across all the machines in
about 20 minutes, and stop early once the result is clear) and **horizon and budget** (a horizon of 1 and 24 rollouts
play as well as anything longer or larger).

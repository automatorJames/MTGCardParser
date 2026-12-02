# Board evaluation

Step 2 of the bot work: a score for how good a position is for a player. A searching agent scores the end of each
rollout with it (see `LOOKAHEAD.md` for the copies it plays), and step 5 tunes it.

## Shape

`MTGEngine.Agents/Evaluation/`:

- `BoardEvaluator`: `Score(state, player)` is positive when the player is ahead, in units of about one card in hand.
  A won game is +1000 and a lost one −1000. `WinProbability` is a logistic of score / `Scale`, where the scale 2.7 is the
  best fit over random corpus games. `Explain` gives each term's values and contribution, for reading why a position
  scores as it does. `Features` gives the raw values a tuner fits weights to.
- Score = Σ over terms of `mine × value(player) − theirs × value(opponents, averaged)`. Each term has two weights, so a
  personality can care more about one side (an aggressive wizard weighs the opponent's losses more), and the weights are
  a plain vector for tuning. `With(weights)` makes a variant and `Only(filter)` an ablation.
- Each value is zero where a player stands at the start of a game (life is measured from the starting life), so a
  side's weight scales what that side gained or lost.
- `EvaluationTerms.Standard`: a term for a new mechanic or resource is one more entry.

| Term | Value for a player |
|---|---|
| Life | 10·(1 − e^(−life/8)), less the same at the starting life: about 0.1 card a point at 20, 0.6 at 5 |
| Poison | −10·(poison/10)² |
| Hand | cards in hand, each past seven counting half |
| Library | −2 per card short of five |
| ManaSources (×0.6) | lands and permanents with mana abilities, each past six counting a quarter |
| Creatures | each 0.4 + 0.3·power + 0.2·(toughness − damage), plus keywords (evasion, double strike and lifelink scaled by power), −0.25·power for defender, and up to +1 for other abilities. A 2/2 is 1.4 cards and a 5/5 flier 3.9 |
| Planeswalkers | each 1 + 0.3·loyalty |
| OtherPermanents | noncreature, nonland permanents: each 0.5 + 0.25·mana value |
| Clock | 2 / turns its attackers would need to kill the opponent with the lowest life, if unblocked |
| Resources | energy, speed, dungeon progress, the city's blessing |

The weights are hand-set starting points, meant to be tuned rather than trusted.

## Validation

`MTGEngine.Tests/EvaluationTests.cs`: on clear-cut positions, each term points the right way:

- an even position scores zero, and the score is antisymmetric between two players;
- a life point is worth more when life is low;
- a creature on the battlefield beats the same card in hand, and bigger beats smaller;
- keywords add value, and evasion adds more on a bigger creature;
- damage marked lowers a creature's value, and a faster clock scores higher;
- a won game scores the most;
- a personality weights the two sides differently;
- the explanation and the features add up to the score.

`ConsoleUtility evalcheck <rules.jsonl> [games] [seed]` checks how well the score predicts who wins. It plays random
corpus games and, at the start of each player's first main phase, asks whether the player whose turn it is will win. On
2026-12-01, 1,000 games gave 17,267 positions from the 841 games someone won:

| Evaluator | Accuracy | Log loss (coin 0.693) | Turns 1–4 / 5–8 / 9+ |
|---|---|---|---|
| standard | 68.1% | 0.555 | 51% / 58% / 77% |
| life only | 63.9% | 0.604 | 50% / 53% / 72% |
| cards in hand only | 44.5% | 0.697 | |
| without Creatures | 59.4% | 0.638 | |
| without Life | 66.4% | 0.586 | |
| held out: standard / fitted on the other half | 68.5% / 70.5% | 0.543 / 0.518 | |

- Creatures carry the most weight, then life, mana sources and the clock. Poison, planeswalkers and resources are too
  rare in these games to show.
- Early positions are a coin toss, as expected: with random play, a turn-three board says little about the outcome.
- Fitted weights do a little better on held-out games, so there's room to tune. Scaled so that creatures weigh 1, the
  fit agrees with the hand-set weights for life (0.93 / 0.98), mana sources (0.52 / 0.39) and other permanents
  (0.75 / 0.64).
- The fit disagrees on two terms:
  - The clock comes out about eight times stronger.
  - Cards in hand come out about 0.3, and alone they predict losing, because random agents hold the cards they can't
    cast.

  Both disagreements may be artefacts of random play, so the defaults stay until the weights are fitted on the bot's own
  games (step 5). The clock is the likeliest real underweight.

## Not yet modelled

- Whose turn it is: the fitted bias is about zero at main-phase starts.
- Tapped creatures, summoning sickness, and blockers when working out the clock.
- What cards in hand could do: castability, quality.
- Graveyard value, and what auras and equipment are attached to.
- Card quality beyond mana value for noncreature permanents.

Each is a new term or a refinement of one.

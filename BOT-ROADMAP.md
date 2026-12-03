# Bot roadmap

What could make the computer opponent play better, roughly in the order worth doing. Each item says what it is, why it
should help, what it costs, and how to tell whether it did. The current design is in `SEARCH.md`, `EVALUATION.md` and
`LOOKAHEAD.md`.

## Where things stand (2026-12-02)

The bot is a flat Monte Carlo search:
- it tries each distinct action, with combat plans and likely targets;
- it plays each candidate out to the end of the next turn with a heuristic agent on both sides;
- it scores the end position with a hand-weighted board evaluation;
- it keeps the best by successive halving over 48 rollouts.

| Matchup (coherent two-color decks) | Score |
|---|---|
| heuristic against random | 69% |
| search against random | 75% |
| search against heuristic | 70.5% |
| search with weights fitted to heuristic games, against search | 58.5% over 100 games (interval 48.7–67.8%); 200 more games running |

It takes 0.4 to 0.6 s per searched decision.

## Results log

Arena runs on the Premodern net decks (`decks=premodern`, 37 playable decks in 15 archetypes) since the roadmap was
written. "Pairs" counts the deck pairs one agent won both games of.

| Change | Result | Verdict |
|---|---|---|
| Search weights fitted to Premodern heuristic games vs the current ones | 50.5% over 200 games, pairs 11–9 | neutral, current weights kept |
| Tree search (ISMCTS, both players' levels, explore 0.5) vs flat search | 43% over 100 games, pairs 2–14 | worse |
| Tree search (own levels only, explore 0.25) vs flat search | 39% over 100 games, pairs 1–10 | worse: at 48 iterations the tree spends them growing deeper levels, while the flat search compares root moves on shared seeds; kept as an option (`tree`) for bigger budgets |
| Heuristic: abilities by role, 0.08 random chance, land by colours needed vs old | 53.1% over 2,000 games, pairs 102–55 | adopted |
| Heuristic: random ability chance 0.5 / 0.08 vs 0.25 | pairs 28–69 / 62–27 | random activations cost games |
| Heuristic: always yes to yes-or-no; land choice alone; no extra attacker | 49.7%, 50.3%, 50.7% | neutral |
| Heuristic: mulligan by land count vs always keep | 49.7% over 2,000 games | neutral |
| Search horizon 2 vs 1 | 42.2% over 200 games, pairs 7–15, twice the time per decision | worse: horizon 1 kept |
| Heuristic: removal only at a worthy creature; counter only spells of mana value 2 or 3+ | 50.1–50.2% over 2,000 games each | neutral, not kept |
| Role-conditioned evaluation fit (who's the beatdown) | held-out log loss 0.489 vs 0.499; arena 47.8% over 300 games, pairs 10–17 | worse in play: plain weights kept |
| Heuristic: a fetch land counts the colours it can find (land choice, and which land it fetches) vs not | 50.2% over 2,000 games, pairs 69–69 | neutral, kept: correct play, and the search's prior defers to the heuristic's land choice |
| Heuristic: creature lands animated to attack (nothing can block and kill it) or to block (survives or kills), preferred over basics from three lands; an ability's cost paid from its own source last | 51.6% over 2,000 games, pairs 79–58; Landstill +8.8 points, UR Control +10.6 | adopted |
| Evaluation term: spare lands in hand (beyond the first) | fitted +0.06 (coherent) and +0.33 (Premodern) on top of Hand | rejected: a land in hand isn't worth less than a spell in heuristic games; Gush's cost is tempo past the horizon |
| Search with pruning (no lone mana abilities, no passing with a land to play) and the prior (heuristic's choice within 0.02) vs neither | 47.0% over 300 games, pairs 11–19 | worse: both off by default; each to be tried alone |
| Search with pruning alone vs neither (key stops on) | 37.8% over 98 games, pairs 2–14 (stopped at 99%) | worse, from a bug it exposed: payment didn't tap pain lands for their colors, so pruning lone mana abilities left those colors unusable; payment now taps them (with their damage), pruning to be measured again |
| Search with 96 rollouts vs 48 | 50.0% over 300 games, pairs 11–11, twice the time | no gain: more rollouts per second won't make the bot stronger at horizon 1; 24 against 48 next |
| Heuristic: activate a mana source payment doesn't tap (Lotus Petal, Gaea's Cradle, Priest of Titania) when that makes a spell in hand castable | 51.4% over 2,000 games, pairs 96–69; Elves +12.7 points, Survival +8.0 | adopted |
| Heuristic: no Exhume-like spell with nothing of its own to return | 50.4% over 2,000 games, pairs 85–78; Reanimator +8.0 points | kept: correct play |
| Search only at key stops (stack, own main phases and combat, opponent's combat and end step) vs every stop | 51.3% over 300 games, pairs 12–8; a third fewer searched decisions, a quarter less time a game | adopted as the default |
| Search with the prior alone (heuristic's choice within 0.02) vs none | 53.7% over 272 games, pairs 18–8 (stopped at 99%); White Weenie the only deck worse | adopted as the default |

## Phase 1: measure well

Every later item is judged by the arena, and 100 games only resolve differences of about ±9 points. Most single
improvements will be worth 2 to 5 points, so measurement comes first.

1. **Stop when the answer is clear.** *(Done: the arena's `stop=1` stops once the pairs settle it at 99%.)*
   - **What:** a sequential test (SPRT, as chess engines use) that plays games until a change is confirmed or ruled
     out at a set confidence, rather than a fixed count.
   - **Why:** clear wins stop early, and close calls get the games they need.
   - **Cost:** small.
2. **Score games in pairs.**
   - **What:** each deck pair is already played twice with decks and seats swapped. Count a pair won 2–0 as a real
     edge, and a 1–1 split as the decks deciding.
   - **Why:** this removes most of the deck luck from the comparison, which can halve the games needed.
   - **Cost:** small.
3. **A fixed gauntlet and a rating ladder.**
   - **What:** a fixed set of deck pairs, plus Elo ratings for every agent version (random, heuristic, search
     variants), updated as arenas run.
   - **Why:** progress becomes one number over time, and a change that beats the previous version but loses to an
     older one shows up.
   - **Cost:** small to medium.
4. **Cheaper games.**
   - **What:** continue the profiling that made rollouts 2.5× faster. Next are legal-action listing (about 7%),
     restriction checks (about 3%) and triggers, and allocation, since garbage collection still pauses all threads.
     Try server GC now that the arena runs games side by side.
   - **Why:** every speed-up means more games per hour for measurement, and more rollouts per decision in play.
   - **Cost:** medium, and it touches engine code.

## Phase 2: a better evaluation (step 5, under way)

5. **Settle the fitted weights.**
   - **What:** if the 200-game run confirms the gain, the weights fitted to heuristic games replace the hand-set ones.
     They roughly double life, mana sources and library size, nearly quadruple the clock, and cut other permanents and
     planeswalkers.
   - **Cost:** done once confirmed.
6. **Fit on the bot's own games.**
   - **What:** fit the weights on search-against-search games, which are closer to how the bot plays than the
     heuristic agent's. Refit after each major change, so the evaluation and the search improve together.
   - **Cost:** small; it's an `evalcheck` option and a few hours of games.
7. **Weights by stage of the game.**
   - **What:** separate early, middle and late weights.
   - **Why:** the accuracy table already shows the evaluation is near useless in turns 1–4 (about 50%) and good after
     turn 9 (74%). Cards in hand and mana matter early; life and the clock matter late.
   - **Cost:** small.
8. **New terms.**
   - **What:** each new term is one entry in `EvaluationTerms.Standard`, and the fit decides whether it earns weight.
     Candidates:
     - removal and tricks held in hand;
     - untapped mana when it's the opponent's turn (threat of instants);
     - a creature's value relative to the opponent's blockers, not alone;
     - how a race resolves (who dies first if both attack every turn);
     - card quality in hand (castable soon, or stuck).
   - **Cost:** small each.
9. **Tune for play, not prediction.**
   - **What:** a better predictor isn't always a better searcher. Tune a few weights directly by arena results (SPSA:
     nudge all weights randomly, keep the direction that wins).
   - **Why:** this tunes for what the bot is meant to do, but it needs the cheap measurement of Phase 1.
   - **Cost:** medium compute, little code.

## Phase 3: a better search

10. **Spend thinking time where it matters.**
    - **What:** skip the search when one candidate is obviously best (only land to play, or a lethal attack). Stop
      early when the leader can't be caught, and give close decisions more rollouts. Search to a time budget rather
      than a rollout count, so the bot thinks about one second regardless of hardware.
    - **Why:** the same thinking time gives better decisions.
    - **Cost:** small to medium.
11. **Tune horizon and budget.**
    - **What:** test horizon 2 against 1, and 96 rollouts against 48, in the arena.
    - **Why:** each is a simple setting, and either may be worth several points.
    - **Cost:** runs only.
12. **Plan the remaining choices.** *(Modes done: the flat search plans a modal spell's mode, and targets for each.)*
    - **What:** plan modes, X values, which costs to pay and which cards to discard the way targets are planned, with
      a probe that stops at the prompt and one candidate per likely answer. "Cast Fireball for X = 5 at the
      opponent" becomes one candidate.
    - **Cost:** medium.
13. **Better guesses about hidden cards.**
    - **What:** each rollout now redeals the opponent's hand at random from the cards unseen. Weight the guess by
      what the opponent did: a player who didn't play a land probably has none, and a player who left mana open
      probably holds an instant. Bias toward the cards the deck is known to contain (in Shandalar, the opponent's
      deck is known by colour).
    - **Cost:** medium.
14. **Instant-speed play.**
    - **What:** make sure holding a trick or removal for the opponent's turn, or for combat, is a real candidate. Test
      with scenarios: Giant Growth in response to a block, and a counterspell on the opponent's big spell.
    - **Cost:** small to check; medium if the candidate set needs work.
15. **A real tree instead of flat rollouts.** *(Tried: `TreeSearchAgent`; it loses to the flat search at 48 iterations, see the results log.)*
    - **What:** move to information-set Monte Carlo tree search (ISMCTS).
    - **Why:** the flat search chooses only the current action and plays everything after it heuristically. A tree
      reuses rollouts across the next few decisions and learns the opponent's best replies. This is the usual
      next step for card-game bots.
    - **Cost:** large. Worth it once the flat search's gains run out.

## Phase 4: a better rollout policy

The rollouts are only as good as the agent playing them, and the search's own play is much better than the heuristic
agent's.

16. **A sharper heuristic agent.**
    - **What:**
      - Hold removal for a worthy target.
      - Cast spells in curve order to use all the mana.
      - Choose lands by the colours needed.
      - Put auras and equipment on the best creature.
      - Use activated abilities by value rather than at random.
      - Don't walk into an obvious block.
    - **How to tell:** arena heuristic against heuristic; search with the new policy against search with the old.
    - **Cost:** small each.
17. **Learn the policy from the search.**
    - **What:** record the search's decisions in self-play and train a fast model to imitate them (distillation).
    - **Why:** the imitation becomes the new rollout policy, and the search improves on it again. This is the
      AlphaZero-style loop, without the deep network to start with.
    - **Cost:** medium to large. This is step 6, the learned value network, extended to the policy.

## Phase 5: product (the Shandalar-like game)

18. **Difficulty levels.**
    - **What:** set by rollout budget, horizon, and deliberate mistakes (sometimes pick the second-best candidate).
      Easy is the heuristic agent, hard is the full search.
    - **How to tell:** check with the arena that each level beats the one below by a clear margin.
    - **Cost:** small.
19. **Personalities.**
    - **What:** the evaluation already weighs each side separately, so an aggressive wizard can value the opponent's
      life more than its own, and a cautious one its own creatures. Fit a base, then offset by personality.
    - **Cost:** small.
20. **Opponent decks.**
    - **What:** a bot plays only as well as its deck allows. Opponents need coherent, themed decks by colour and
      difficulty, built from the executable cards, and later a deckbuilder that picks cards by how the bot plays them.
    - **Cost:** medium.
21. **Robustness across all executable cards.**
    - **What:** keep sweeping the arena across the whole corpus (it already reports games that throw and failed
      rollouts), so no card makes the bot crash or freeze. Every decision type needs a sensible answer from the
      heuristic agent, including ones added by new engine rounds.
    - **Cost:** ongoing, small.

## Suggested order

1. The confirmation run, then items 5, 1 and 2: adopt the fitted weights and make measurement cheap.
2. Items 11, 10 and 6: quick gains from settings and from refitting on the bot's own games.
3. Items 16, 12 and 14: fill the obvious play gaps.
4. Items 7, 8 and 9: refine the evaluation once measurement is cheap enough to see small gains.
5. Items 18 and 19 whenever the game design needs them, since they're mostly settings.
6. Items 15 and 17 when the simpler gains run out.

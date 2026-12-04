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
| Search with pruning alone vs none (prior on, pain lands fixed) | 48.0% over 300 games, pairs 10–17 | worse: off |
| Search with 24 rollouts vs 48 | 50.0% over 300 games, pairs 9–8, half the rollouts | adopted as the default: 24, 48 and 96 play alike at horizon 1 |
| Search with the prior's margin at 0.05 vs 0.02 | 48.8% over 300 games, pairs 12–16; 26 minutes on two workers alone | no gain: 0.02 kept |
| Search with the prior's margin at 0.01 vs 0.02 | 50.7% over 300 games (decided 45.0%–56.3%), pairs 15–14; 20 minutes on four workers | even either side of 0.02: 0.02 kept, and the margin is done |
| Search trying the 5 likeliest targets of a targeting spell vs 3 | 49.3% over 300 games (decided 43.7%–55.0%), pairs 15–18; 23 minutes on four workers | no gain: 3 kept |
| Search comparing at most 6 candidates vs 10 | 50.7% over 300 games (decided 45.0%–56.3%), pairs 17–15; 21 minutes on four workers | even, and no faster (312 ms a decision either way: the 24 rollouts are the cost, not the candidates): 10 kept |
| Search with 16 rollouts vs 24 | 47.5% over 300 games (decided 41.9%–53.1%), pairs 10–19; 20 minutes on the whole pool, this machine included | a little weaker, not settled: 24 stays; 16 (two-thirds of the rollouts) sits between 12 (clearly weaker) and 24 as a lever for easier levels |
| Search whose rollouts cast an unclassified instant at a 0.1 chance vs 0.25 | 51.0% over 300 games (decided 45.4%–56.6%), pairs 17–14; 12.5 minutes on the whole pool | even: 0.25 kept |
| Search whose rollouts never attack with creatures the plan leaves out (extra 0 vs 0.1) | 49.2% over 300 games (decided 43.5%–54.8%), pairs 13–15; about 15 minutes on the whole pool | even: 0.1 kept. The search's settings are tuned out: every single-setting change since 24 rollouts has played even |
| Tree search at 96 iterations vs the flat search at 24 rollouts | 43.2% (decided 36.9%–49.5%), pairs 8–23, stopped early at 99% after 234 games; 18 minutes on the whole pool | worse even with four times the budget: the tree stays an experiment, not a path forward |
| Search keeping every opening hand (no mulligans) vs the heuristic's mulligans | 50.8% over 300 games (decided 45.2%–56.5%), pairs 15–12; 11 minutes on the whole pool | too close to call, not evidence that mulligans don't matter: only the 15–20% of games with a hand worth a mulligan differ, so the expected effect is about 2 points overall, which 300 games can't see (±5.6). Kept; a paired replay (same seeds with and without, compared game by game) is the way to measure it |
| Paired replay of those 300 games with mulligans on (same seeds), compared game by game | 63 games (21%) played out differently, as A's mulligans differed; the other 237 were identical. 19 changed outcome: 9 better with mulligans, 10 without | far too few to tell; scaled up below |
| Paired mulligan run at scale: the same 1,500 deck pairs (seed 101) with A keeping every hand (49.4%) and with A's mulligans (49.7%), compared game by game | 561 of 3,000 games played out differently; 195 changed outcome: 103 better with mulligans, 92 worse (sign test p = 0.47). Net +0.4 points to the score, 95% interval about −0.5 to +1.3 | mulligans as the heuristic makes them (by land count alone) are worth at most about a point. Not that mulliganing doesn't matter: this rule only throws back hands with too few or too many lands, and keeps every hand that can't do anything with its spells. A better rule would judge the hand's plan (castable spells by turn 3, the deck's key cards), which is what real players' mulligans do; mulligans kept as they are |
| Search with evaluation weights fitted on 1,200 games of the search's own self-play (evalcheck agent=search, `.dev/tuning/prem-search.json`) vs the standard weights | 48.0% over 300 games (decided 42.3%–53.7%), pairs 9–15. The fit itself: on held-out games the fitted weights predict the winner 71.7% of the time against the standard's 70.9% (log loss 0.516 against 0.522); rescaled so creatures weigh 1, life 1.18 (standard 1.73), hand 0.49 (0.77), library 2.55 (2.75), mana sources 0.75 (1.16), other permanents −0.82 (0.36), clock 2.65 (3.68) | not adopted: reweighting the existing terms gains almost nothing in prediction and nothing in play. The earlier fit on random games (clock underweighted about 8×) doesn't carry over to the search's games. Gains from the evaluation now need new terms (what it can't see), not new weights |
| Search playing the first land instead of choosing by the colours the hand needs (lands 0) | 47.2% over 300 games (decided 41.5%–52.8%), pairs 10–19; 11 minutes on the whole pool | a little worse, as expected: choosing lands stays |
| Search using activated abilities without their roles (abilityroles 0) | 49.7% over 300 games (decided 44.0%–55.4%), pairs 10–12 | too close to call: roles stay (they're the sensible play, and any effect is below what 300 games can see) |
| Search whose rollouts use other abilities at a 0.02 chance vs 0.08 (abilities) | 49.5% over 300 games (decided 43.9%–55.1%), pairs 10–12 | too close to call: 0.08 kept |
| Search answering yes to optional choices half the time vs always (yes 0.5) | 50.5% over 300 games (decided 44.8%–56.2%), pairs 15–16 | too close to call: always yes kept |
| Search never animating creature lands except at random (animate 0) | 48.7% over 300 games (decided 43.0%–54.3%), pairs 9–13 | too close to call: animating stays |
| Search whose fetch lands don't count the colours they can find (fetch 0) | 50.8% over 300 games (decided 45.2%–56.5%), pairs 12–10 | too close to call: kept |
| Search not activating extra mana sources (Lotus Petal, Gaea's Cradle) to make a spell castable (ramp 0) | 49.3% over 300 games (decided 43.7%–55.0%), pairs 12–14 | too close to call: kept |
| Search casting Exhume-like spells with nothing of its own to return (reanimate 0) | 50.3% over 300 games (decided 44.7%–56.0%), pairs 13–12 | too close to call: kept |
| Reference: today's search vs the plain heuristic agent, Premodern (seed 91) | 70.2% over 300 games (decided 65.3%–75.7%), pairs 58–2 | the yardstick for later versions: a better search should beat the heuristic by more |
| Heuristic holding removal for a creature it would kill worth at least 1.2 / 1.6 / 2.0 by the evaluation (removalworth; a 2/2 is 1.4), against the heuristic spending it on any creature, 2,000 games each | 50.8% (48.6%–53.0%), 49.2% (47.0%–51.4%), 48.3% (46.0%–50.5%) | holding doesn't pay: the stricter, the worse. Spending removal on the first creature stays (removalworth 0); not worth a search arena |
| Heuristic casting combat tricks on defence too (a blocker gets a pump half the time) and aiming pumps at creatures in a fight (tricks 1), 2,000 games | 50.1% (47.9%–52.4%), pairs 86–85 | no effect: Premodern decks carry few pump spells. Off by default; a search arena follows to see whether rollouts that defend with tricks help the search |
| Search whose rollouts and fallback use tricks 1 (defensive tricks, pumps at creatures in a fight) vs search | 41.7% over 120 games (decided 33.2%–50.6%), pairs 0–10, stopped early at 99% | worse: rollout opponents that pump their blockers make attacks look worse than they are (the guessed hands give them tricks their deck may not hold, at a coin flip), so the search attacks less. tricks stays off |
| Reference arena by deck: the search's win rate with each deck against the heuristic's with the same deck in the same pairs (each pair is played from both sides) | the search is better with every deck. Biggest edges with creature decks (Elves +61 points, White Weenie +56, Survival +54); smallest with combo and grindy control, which any bot plays badly: Mono Blue Storm 15% against 0% (+15), Reanimator 29% against 7%, Zombie Infestation 29% against 0%, Psychatog 43% against 13%, Landstill 43% against 8% | where the most is left: combo decks need plans past a one-turn horizon (the storm count, a creature in the graveyard to return). Single heuristic rules are exhausted in self-play (every one since lands reads even) |
| Reference at four times the size: search vs heuristic, 1,200 games (seed 301), and the search's edge by deck | 68.5% (decided 66.2%–71.5%), pairs 218–3. Edge by deck, in points: Mono Blue Storm +12 (12% against 0%), Reanimator +22 (35% against 13%), White Weenie +27, Zombie Infestation +32, Landstill +34, Mono Black Aggro +34, Goblins +34, UR Control +38, BW Control +38, Psychatog +39, Madness +42, Elves +44, Survival +47, RG Aggro +48, The Rock +53 | Storm and Reanimator are clearly the weakest; Psychatog and Zombie Infestation join the other control decks at this size. Fixes for those two decks are the first to measure deck by deck |
| Card naming (names 1): "choose a card name" (Cabal Therapy, Meddling Mage) was picked at random from every name in the game. Now: at its own hand, the big creature it can't cast soon (Reanimator's plan: Therapy itself, discard the fatty, Exhume it); at an opponent's, a card it knows is there, else the commonest of theirs it has seen. Found reading a search Reanimator game that sat on two Exhumes and two Rorix until it died | heuristic self-play 50.6% (48.5%–52.9%) over 2,000 games (the heuristic only aims Therapy at the opponent); with the search, the traced Reanimator game turns from a loss to a win (Unmask on itself, Rorix Exhumed on turn 7). Paired search arena (seed 241, 600 games each way): 48.8% with naming against 47.6% without; 76 games played differently, 20 changed outcome, 14 better with naming and 6 worse (sign test p = 0.12), mostly The Rock (5–1), Landstill and Mono Black Aggro | leaning better (about +1.3 points) but not settled. Reanimator-only pair (deck=reanimator, seed 411, 300 games each way): 12 better, 9 worse; with A playing Reanimator 7 better and 3 worse (27.3% against 24.7%). Second general pair (seed 251, 600 games each way): 49.2% against 47.9%, 14 better and 6 worse again. All three: 40 outcomes better, 21 worse (sign test p = 0.02), about +1.3 points | adopted: names on by default |
| Discard outlets for a reanimator (discard 1): Putrid Imp's "discard a card" reads as a combat trick (it pumps the Imp), so it was used only in combat. Now, holding a reanimation spell and a creature it can't cast soon, it's used on its own main phase, discarding the fatty | heuristic with naming, every pair with Reanimator (deck=reanimator, seed 421, 1,000 games each): 55.1% (52.0%–58.2%) against 50.7% without; playing Reanimator, 38% against 29% | helps the heuristic. With the search, two paired Reanimator arenas (seeds 411 and 431, 300 games each way, naming on): 48.8% against 47.0% and 49.0% against 47.5%; 27 outcomes better, 16 worse (p = 0.13); with A playing Reanimator 18 better, 10 worse (about 30% against 28%). Third pair (seed 461): 48.2% against 49.5%, 10 better and 14 worse; fourth (seed 471): 48.2% against 49.2%, 11 better and 14 worse. All four: 48 outcomes better, 44 worse (p = 0.75); with A playing Reanimator 30 better, 21 worse | even with the search, a clear gain for the heuristic (which is also the rollout policy and the opponent bot): adopted, discard on by default |
| Search holding combat tricks for blocks (holdtricks 1): reading a Psychatog game, the search activated Psychatog's pump (discard a card: +1/+1 until end of turn) about fifteen times in its main phase, discarding three Counterspells and Fact or Fiction, each activation scoring a hair above passing (0.53 against 0.50 on ten rollouts: noise). A pump until end of turn is never better before combat than after blocks, so tricks aren't candidates with the stack empty outside the declare-blockers step, unless the fallback would choose one (keeping Reanimator's discard outlet). Also: searchtrace now mulligans, as the arena does | the same game: 45 Psychatog activations instead of 58, the pumps after blocks, won on turn 19 instead of 23. Paired arenas: every pair with Psychatog (seed 441, 300 games each way) 51.5% with it against 53.2% without, 23 outcomes better and 28 worse (p = 0.58), with A playing Psychatog 17 better, 16 worse; all decks (seed 451, 600 games each way) 51.2% against 50.4%, 39 better and 33 worse (p = 0.56). Together 62 better, 61 worse: the wasted pumps cost no games (the rollouts that pick them aren't the ones that decide) | no effect: left off |
| Lands whose mana counts permanents (scaling 1): reading a search Survival game, the heuristic scored Gaea's Cradle like a Forest (it makes green), so with no creatures in play it could be played first and make nothing. Now it counts as making no mana while its controller has fewer than two of the permanents it counts | the heuristic plays the Forest (unit test). Heuristic arenas, every pair with Elves (seed 491, 2,000 games each way): 50.7% against 50.4%, 52 outcomes better and 44 worse, with A playing Elves 47–37; with Survival (seed 492): 51.8% against 51.4%, 40 better and 33 worse, playing Survival 36–27. Together 92–77 (p = 0.28), playing a Cradle deck 83–64 (p = 0.14). Search pair on Elves (seed 511, 300 games each way): 50.2% both ways, only 6 games changed outcome (3–3), as the search picks its own land plays | adopted, scaling on by default: right by the rules, leaning better for the heuristic (the rollout policy and the opponent bot), no cost to the search |
| Search keeping the fallback's choice (keepprior 1): in the same game the search played Gaea's Cradle on turn one over Wooded Foothills and a Forest. All four land plays scored 0.41 (the rollouts can't see that far), and successive halving dropped the heuristic's choice, Foothills, in the first round on three rollouts' noise, so the prior margin (which weighs the fallback's choice only among the final round's) never saw it. Now the fallback's choice is never halved away and goes first among equal scores. searchtrace marks a move played as the fallback's choice | the traced game: Foothills on turn one, Forest and Wall of Blossoms on turn three, won on turn 13 instead of 15. A Mono Blue Storm trace (seed 13) shows the same failure costing more: holding an Island from turn 7, the search passed three turns running at two lands, the land play dropped in the first round on four rollouts each time. Paired arenas queued (all decks, seeds 481 and 501, 600 games each way); prune (no passing while a land can be played, no mana abilities alone), never re-measured after the pain land fix, queued too (seed 521). keepprior pairs: seed 481, 51.4% against 50.7%, 49 outcomes better and 43 worse; seed 501, 50.2% against 50.2%, 47 better and 44 worse. Together 96–87 (p = 0.55), at no extra cost (439 ms a searched decision against 458); by deck, Psychatog 16–7 and Goblins 14–7 better, BW Control 6–14 worse | no measurable effect: left off. The mistakes it fixes are real but rare, and a land play lost on noise is what prune targets more directly. prune pair (seed 521, 600 games each way): 48.2% with it against 49.9% without, 33 outcomes better and 42 worse (p = 0.36), no deck clearly better; passing with a land in hand is sometimes right (holding a land for a later Wasteland or a madness discard, or a bluff) and the candidate it frees costs little | prune stays off |
| Mulligans by colour (mullcolors 1): a seven-card hand was kept with two to five lands and any spell costing at most two (or the land count), whatever its colours: two Islands and only green spells was a keep. Now the early spell has to be one the hand's lands can pay the colours of, a fetch land counting the basic types it finds | heuristic pair (all decks, seed 531, 3,000 games each way): 49.8% against 49.9%; only 15 games changed outcome, 6 better and 9 worse: the premodern lists' colours are consistent enough that a hand of the wrong colours almost never comes. Search pair (seed 541, 600 games each way): 50.6% against 50.2%, 4 games changed outcome (3–1) | no effect: left off. A better mulligan would have to judge what the hand does, not its colours |
| Curve (curve 1): on its main phase the heuristic cast the costliest spell it could, so four lands with a three-drop and two two-drops cast the three-drop and left a mana unspent. Now it casts the costliest of the spells that together use the most mana (two two-drops), its mana counted as its untapped lands and pool, at least the costliest spell's (Roadmap 16, curve order). An Elves trace (seed 17) showed nothing broken: a flooded hand, then noise once lost | unit test (two Bears over an Ogre). Heuristic pair (all decks, seed 551, 3,000 games each way): 49.7% against 49.9%, 150 outcomes better and 152 worse (p = 0.95); search pair (seed 561, 600 games each way): 51.7% against 50.4%, 44 better and 38 worse (p = 0.58). Spending a mana more matters less than casting the best card: the costliest first is as good | no effect: left off |
| Reference again after today's changes (names, discard and scaling on, for both sides; the heuristic improved too): search vs heuristic, 1,200 games (seed 571), and again on seed 601 | 69.1% (decided 66.7%–71.9%) and 69.0% (66.5%–71.8%, pairs 227–2), against 68.5% before. Over both, 2,400 games, edge by deck: Storm +14 (15% against 1%), Reanimator +22 (46% against 24%), White Weenie +26, UR Control +27, Landstill +31, Psychatog +34, Zombie Infestation +35, Goblins +36, Mono Black Aggro +37, RG Aggro +43, The Rock +45, BW Control +47, Survival +47, Elves +50, Madness +52. Seed 571 alone: Edge by deck, in points: Mono Blue Storm +14 (15% against 1%), Reanimator +23 (48% against 25%, from 35% against 13%), White Weenie +26, UR Control +26, Landstill +31, Psychatog +33, Goblins +37, Zombie Infestation +37, Mono Black Aggro +38, RG Aggro +43, BW Control +47, The Rock +47, Survival +47, Elves +50, Madness +52 | Reanimator gained about 12 points for each side (naming and the discard outlet), so the edge holds while both play it better. Storm is still the weakest by far: its plan (Helm and Medallion, then a storm finisher) is beyond both agents |
| The rollout policy's randomness for the search (the heuristic's instants 0.25, abilities 0.08, extra 0.1; tuned before for the heuristic alone): six paired runs on seed 581, 600 games each, against one control (50.2%) | instants 0.05: 49.1%, 17 outcomes better and 22 worse; instants 0.5: 48.8%, 11–22 (p = 0.08); abilities 0.02: 49.2%, 17–22; abilities 0.2: 49.8%, 16–19; extra 0.02: 48.9%, 6–14 (p = 0.12); extra 0.3: 49.7%, 14–17. Each changes only 20–39 games: the search makes the decisions where they'd count | the defaults are at or near the best; all kept |
| Evaluation: lands in hand once four are in play (the LandsInHand term, weight 0 by default; set by a weights file, eval=): Hand counts every card alike, so a flooded hand scores like one of spells | paired runs on seed 611 against the standard evaluation (50.1%; Hand is 0.77 a card): weight −0.4, 50.5%, 34 games changed outcome, 18 better and 16 worse (p = 0.86); −0.8, 51.0%, 50 changed, 28 better and 22 worse (p = 0.48). Both weights together 46–38. Confirmation of −0.8 on seed 631: 50.9% against 49.8%, 53 changed, 30 better and 23 worse (p = 0.41); over both seeds 58–45 (p ≈ 0.24) | adopted at −0.8 (the same direction on both seeds, about a point, cheap); the ladder's Dec 3 search rungs pin the old weights (bot-ladder-eval-dec3.json) |
| Overnight progress: today's search (names, discard and scaling on) against itself with the three switched off, 1,200 games (seed 621) | 50.6% (decided 47.8%–53.5%), deck pairs 61–53 | about half a point, within noise: the fixes adopted since Dec 3 are right but small. The plateau |
| The fixed-opponent ladder, first run (bot-ladder.json, dc0b3b9d; results in bot-ladder-results.jsonl): today's search against the Dec 3 heuristic, the Dec 3 search on 12 rollouts, and the Dec 3 search, every setting pinned, 600 games each | heuristic 70.6% (67.1%–74.4%, pairs 124–2); search on 12 rollouts 51.9% (47.9%–56.0%, 38–25); search 51.7% (47.7%–55.7%, 33–22) | the baseline for every later change. With the progress check, today's search scores about 51% against the Dec 3 search over 1,800 games. The 12-rollout rung barely separates from the full search (24 against 12 scored 56% before): a weaker middle rung (6 rollouts, or the heuristic with today's fixes) would grade the ladder better |
| Learned evaluation, first model: a network (one hidden layer of 32) over the standard features, PositionFeatures and both decks' profiles, trained in 16 s on 84,322 positions of 2,400 search self-play games (who won); held-out log loss 0.459 against 0.524 for the standard features. Searching with it against today's search, paired with a cached control (against=search, seed 811, 600 games) | 50.2% against the control's 47.0%: 108 games changed, 65 better and 43 worse (p = 0.04); better with Madness/Threshold 12–3, Landstill 11–5, Goblins 6–2, Storm 5–1; worse with Elves 1–5 | the first change in days to clear p < 0.05: confirm on a new seed and the ladder before adopting. Played while two stray queues shared the pool (slower, not different) |
| Learned evaluation, first model's linear twin: logistic regression on every feature (same data), against the same cached control (seed 811) | stopped early at 99% after 479 games: 51.4% against the control's 46.9%; 83 changed, 54 better and 29 worse (p = 0.008); better with Landstill 8–3, BW Control 7–3, Survival, Goblins, The Rock 5–2; even with Elves 3–3, Reanimator 2–3 | stronger than the network's result on the same games: confirm on a new seed (both models) before adopting. The run crashed at the early stop (fixed in the next commit) and was recovered from its event log (tools/paired-from-events.py) |
| Rollouts playing past a pending skipped turn (skips 1): reading a Storm game, the search cast Meditate (draw four, skip your next turn) on turn 7 against Goblins at 0.20, the best candidate. Its rollouts end after the opponent's turn, before the skip is applied, so they saw four cards and none of the cost. Now a rollout that reaches its horizon with a skip waiting plays one more turn | in the same game Meditate drops to 0.01 and the game lasts to turn 14 instead of 11 (still lost: Storm's win needs a whole combo turn, far past a one-turn search). Only Mono Blue Storm plays Meditate, about 7% of games, too few for a general arena to see | measured with deck=storm, paired (seed 401, 300 games each way): worse. 22 outcomes changed, 4 better and 18 worse (p = 0.006); with A playing Storm, 5.7% against 10.3%. Not correct after all: a candidate that skips a turn was scored after two opponent turns and every other after one, so Meditate alone took an extra attack; and for Storm, four cards nearer the combo is usually worth the turn. Rejected: skips stays off. A fair version would score every candidate after the same number of its own turns |
| Search with 12 rollouts vs 24 | 44.0% over 224 games, pairs 5–18 (stopped at 99%); 17 minutes on two workers alone | worse: 24 is about the least that keeps full strength; fewer is a lever for easier levels (item 18) |
| Search with 20 candidates vs 10 | 48.8% over 300 games, pairs 13–16 | no gain: 10 kept |
| Search guessing the opponent's deck (net decks weighted by the cards seen) vs knowing their list | 49.7% over 300 games, pairs 9–10 | as strong, and fair: the default; knowing the list is now the cheat (`read=0`) |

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
11. **Tune horizon and budget.** *(Done: horizon 1 beats 2; 24 rollouts plays as well as 48 and 96, 12 loses; 24 is the default.)*
    - **What:** test horizon 2 against 1, and 96 rollouts against 48, in the arena.
    - **Why:** each is a simple setting, and either may be worth several points.
    - **Cost:** runs only.
12. **Plan the remaining choices.** *(Modes done: the flat search plans a modal spell's mode, and targets for each.)*
    - **What:** plan modes, X values, which costs to pay and which cards to discard the way targets are planned, with
      a probe that stops at the prompt and one candidate per likely answer. "Cast Fireball for X = 5 at the
      opponent" becomes one candidate.
    - **Cost:** medium.
13. **Reading the opponent: what they're playing and what they hold.** *(Next after the current arenas.)*
    - **Now:** each rollout shuffles the opponent's hand and library together and deals them again. So the search knows
      the opponent's exact decklist, which it shouldn't, and learns nothing from what they do. A card revealed from
      their hand is forgotten at the next redeal.
    - **What, in four parts:**
      1. **What's been seen.** *(Done: `GameObject.KnownTo`, kept in place by `HiddenInformation.Redeal`.)* Track, for each player, the hidden cards they know: revealed, looked at (Duress), bounced
         to hand, put on top by scry. A redeal keeps those where they are.
      2. **Which deck it is.** *(Done: `DeckModel`, the arena's default; it plays as well as knowing the list.)* Start from the net decks (`decks/premodern`) as a prior over archetypes. Weight each
         list by how likely it is to have produced the cards seen so far, and draw a list from that weighting for each
         rollout. Cards seen that no list has get a small allowance, so a changed list or a home brew still fits. With
         nothing seen, it's the field, weighted by how often each archetype appears. The corpus of card definitions is
         already known in full.
      3. **What they hold, from what they did.** Weight each dealt hand by how likely the opponent was to act as they
         did with it, using the heuristic agent as the model of the opponent (softened, so no hand is ruled out). A
         player who didn't play a land probably has none. A player who passed with UU open and didn't use it at the
         end of our turn probably holds a counterspell or an instant. This is importance sampling over the redeals:
         deal many hands, weight them, and draw the rollouts' hands from the weighted set.
      4. **Playing around it.** This mostly comes from the search once the guesses are right. Rollouts where the
         opponent holds Counterspell punish casting the key spell into UU. Rollouts without one reward it. The search
         weighs the two, and baiting with a lesser spell is already a candidate. The heuristic needs to counter the
         right spells for this to work, since it plays the opponent in rollouts.
    - **How to measure:** the arena can't show what the decklist cheat is worth, since both sides have it. So run the
      honest version (parts 1 and 2) against the cheating one, then inference (part 3) against the honest version. Add
      scenario tests: holding back the best spell into UU open from a deck that has shown counterspells, and not from
      one that hasn't.
    - **Published work:** determinization with inference (Cowling, Powley and Whitehouse on ISMCTS for Magic and
      Hearthstone; particle-filter belief tracking in poker and Hearthstone bots). Deck prediction from seen cards is
      a standard Hearthstone bot component.
    - **Cost:** parts 1 and 2 medium; part 3 medium to large (it costs time per decision, so it's limited to the last
      turn or two of the opponent's actions).
14. **Instant-speed play.**
    - **What:** make sure holding a trick or removal for the opponent's turn, or for combat, is a real candidate. Test
      with scenarios: Giant Growth in response to a block, and a counterspell on the opponent's big spell.
    - **Cost:** small to check; medium if the candidate set needs work.
15. **A real tree instead of flat rollouts.** *(Tried: `TreeSearchAgent`; it loses to the flat search at 48 iterations, and at 96 against the flat search's 24 rollouts (43.2%), see the results log.)*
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
      Measured so far: 12 rollouts scores 44% against 24, so the budget alone gives a step between them.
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

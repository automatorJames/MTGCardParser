# The computer opponent: a summary

*As of 2026-12-02. For the technical detail see `SEARCH.md` and `BOT-ROADMAP.md`. To continue the work, see
`BOT-HANDOFF.md`.*

## What it is

The bot decides by trying things out.
- **Imagining the possibilities.** When it's the bot's turn to act, it takes each sensible option (play this land,
  cast that spell at this target, attack with these creatures) and imagines playing it out to the end of the next turn,
  dozens of times.
- **Guessing what it can't see.** Each time it imagines, it guesses the opponent's hidden hand afresh from the cards
  they could have.
- **Choosing.** It scores how each imagined game ends up and picks the option that came out best on average. The score
  weighs life totals, creatures, cards and a "clock" (how soon each side could win).
- **The sensible player.** Inside those imagined games, both sides are played by a fast rule-of-thumb player. That
  player plays lands, casts creatures on its own turn, holds counterspells for the opponent's spells, draws cards at
  the end of the opponent's turn, and attacks and blocks sensibly.

This approach (Monte Carlo search with sampled hidden cards) is the one the published research on Magic and
Hearthstone bots found works, and we tested the main alternative ourselves (below).

## How strong it is

All measured in the arena against real tournament decks from the Premodern format (37 decks, 15 archetypes, such as
Goblins, Landstill and Psychatog). Each deck pair is played twice, with the agents swapping decks, so deck luck cancels
out.

- **The searching bot against the rule-of-thumb player:** it won both games of a deck pair 46 times and lost both just
  once.
- **The rule-of-thumb player** (also the search's model of how games go) got clearly better this session. It won 65% of
  the deck pairs one side swept against its old self.
- **Plays the bot now makes that it didn't:**
  - It no longer forgets to play lands.
  - It picks the right mode of modal spells such as Boros Charm.
  - It takes London mulligans.
  - It uses abilities when it makes sense (fetch lands right away, cycling at the end of the opponent's turn, pump
    abilities in combat) instead of at random.

## What we learned

- **Thinking further ahead hurt.** Looking two turns ahead instead of one made the bot worse (42%) and twice as slow.
  The imagined games drift too far from reality.
- **A fancier search lost at this speed.** "Tree search", the textbook next step for card-game bots, lost to the
  simpler search (about 40%) at the same thinking time. It stays available for when the bot gets faster.
- **Random habits were expensive.** Activating abilities at random was a real handicap; replacing it with sensible
  timing was the biggest single gain this session.
- **Some intuitive tweaks did nothing measurable:** smarter mulligans, holding removal for bigger targets, and choosing
  which spells to counter. At the current level of play these details are drowned out by bigger factors.
- **Aggressive decks are easy, control and combo are hard.** The bot plays Goblins and other aggressive decks well.
  It plays control (Landstill, Psychatog) and combo (Storm, Reanimator) poorly. That's the main weakness against
  skilled humans, who would pick such decks.

- **Held-back plays: no loss shown under strong play; simple players overrate casting now.** (24 December 2026) In
  21 games against a person, most of the plays that looked better than anything the bot had weighed were spells its
  own rules keep for later. Played on by the rule-of-thumb player, casting them now looked worth up to 46 points of win
  chance. Played on by the search bot on both sides, the nine costliest came to +4.7 points ± 11.0 together, with a
  median of +1.4. On the worst of them (Twist Reality, a counterspell "or manifest dread", at 9 life) the player who
  kept the card cast it in 39 of 40 games, all but two on the opponent's very next turn: about half the time as the
  counterspell, else for the creature. The rule-of-thumb player seldom does that. Two switches built to cast such cards
  sooner were taken out again. So no figure from rule-of-thumb players alone counts as a gain for a play that gives up
  a card the bot was keeping.
- **Targets are listed well; attacks aren't settled.** In the same games the legal targets the bot never weighed were
  almost never better than those it did. The same look at attacks missed 74 of its 143 combats, those where it had
  nothing to cast and could only pass, so it says nothing about them. In one of them the bot weighed attacking with
  all seven creatures or none, and leaving one at home won 47% against 28% for all seven (100 games each way).

## What's next

1. **Finish three pending tests:**
   - whether "who's the beatdown?" awareness helps, where the faster deck races and the slower deck plays the long
     game;
   - whether the land-drop fix and the tie-break help, as expected;
   - whether doubling the thinking budget helps.
2. **Speed.** A memory setting made games about 1.65× faster in testing. If more thinking helps, a faster engine
   directly means a stronger bot.
3. **Teach the bot to play control and combo decks**, by watching it play them and fixing its systematic mistakes.
4. **More decks.** About 100 more Premodern decks become playable once the engine supports a handful of cards, chiefly
   Cursed Scroll, Flash of Insight, Meddling Mage, Mox Diamond and Sylvan Library.

Personalities and deliberate mistakes, for difficulty levels in the Shandalar-like game, are planned for after the bot
is as strong as we can make it. They're easy to layer on top.

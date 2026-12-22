# Next steps: from provisional coverage to a trained opponent

The overall plan, drafted 2026-12-22 for the user's review. Every card in scope is executable (31,800 of 31,938), but
"executable" isn't "right": units 71–73 alone corrected about 45 cards that already counted as done. This file sets
the order of what follows. Each phase keeps its own manual; this one only says what comes next, why, and when it's done.

**Status:** draft. Phase 0 is agreed. The order of the rest and the questions at the end are open.

## What we have, measured on 2026-12-22

There are 814 override files with 4,828 distinct overridden lines on 4,483 cards: 7.9% of the corpus's 61,000 or so lines. Every
overridden line was run again through the grammar and lowering without its override:

| What the grammar gives alone | Lines |
|---|---|
| Closes, with the same IR as the override | 45 |
| Closes, with different IR | 490 |
| Blocked only by a card-specific literal glyph (`ICardSpecific`) | 2,662 |
| Blocked by text no glyph matches | 1,621 |
| Other (override folded into another line, open slot) | 8 |

- **Whole lines have little in common.** Only 143 lines share a wording template with another, and the 4,718 non-empty
  records have 4,472 different shapes.
- **Most lines are blocked by a single clause: 3,812 of 4,826 (79%).** The override replaces the whole line, so it also
  replaces clauses the rules already handle.
- **The blocking clauses are mostly one-offs too.** There are 4,578 templates, of which 156 are shared, covering 422 uses. Looser
  families exist: 154 four-word openings with 5 or more cards each cover 1,435 card uses. That is a ceiling on what
  new rules might reach, not a forecast.
- **The glyph half of the C# home exists.** There are about 3,150 `ICardSpecific` glyphs. They hold a clause's text and lower to an opaque node.

So the long tail is real and will mostly stay. The gain is in making each entry smaller (a clause, not a line), typed
(C#, not JSON) and checked, more than in making the entries few.

## The order, and why

| Phase | What | Done when |
|---|---|---|
| 0 | Close the agreed scope gaps | Those cards play |
| 1 | Build the IR validator, and measure how much it catches | Its catch rate on known bugs is known |
| 2 | Trim the overrides and move the rest to C# | No JSON overrides left |
| 3 | Validate the rest of the corpus | Every lowering rule and every card-specific entry is checked |
| 4 | Playtest loop, aimed at the engine | Bugs per game level off at a rate we accept |
| 5 | The learned opponent | See the phase |

**The validator comes before the trimming.** Trimming means deciding, for hundreds of lines, whether the rule's IR or the
override's is right. The 490 lines that differ are that question already. Generalizing an unchecked override would also
spread its mistake to its siblings.

**Validating everything waits until after the trimming.** One lowering rule checked once covers all its cards; checking
4,828 records that are about to be replaced is wasted work.

**The bot is last.** A model trains on whatever the engine does, bugs included, and would need retraining.

## Phase 0: agreed scope

The user agreed on 2026-12-22:
1. Tempt with Discovery, Tempt with Mayhem, Fortunate Few and Explosion of Riches count as two-player cards ("each other
   player" is the opponent).
2. Commander text that does nothing without a commander counts as covered, where the rest of the card plays as printed.
   Each of the 73 cards is judged by its own text. "Commanders you control have ward {2}" does nothing. "Unless they
   control a commander" does something: nobody ever does. Eminence still works from the battlefield.

## Phase 1: the IR validator

No single check is enough, so use several cheap independent ones and spend judgement where they disagree.

1. **Lints.** Turn this session's throwaway sweeps into one tool: a number or promise word in the text that nothing in
   the record answers; "it" or "that creature" tied to the wrong kind of thing; a binding nothing defines; a record that ignores
   "other", "instead" or "repeat". Reviewed exceptions go in a baseline file, so only new findings show.
2. **Two sources compared.** Override against grammar (the 490 lines), and lines with the same wording but different IR.
3. **Read it back.** A plain renderer writes each record out in English from the IR alone. A reviewer model compares that
   with the card's text. The reviewer never sees the author's notes, and a second pass tries to refute each finding.
4. **Play it.** Group cards by wording, and for each group check what should change *and what shouldn't*. This found the
   block-trigger bug. Running a card without a crash finds almost nothing.
5. **An outside source.** Scryfall publishes the official card rulings as a bulk file. They describe expected behaviour in the
   cases people get wrong, and nobody here wrote them. Not downloaded yet.

**Measure it first.** Git history holds the wrong record and the corrected one for the lines fixed so far. Run the validator
on the wrong versions (how many does it catch?) and the corrected ones (how many false alarms?). That says which
checks earn their cost before they run on everything.

## Phase 2: trim, then move to C#

1. Delete the 45 overrides the grammar already matches.
2. Judge the 490 that differ with the validator. If the grammar is right, delete the override. If the override is right, fix the rule and
   check the rule's other cards.
3. Work the families with the most cards as glyph and lowering changes, until a new rule retires too few entries to be
   worth its risk.
4. Move what remains into C#:
   - The card-specific glyph covers **one clause**, and the rules lower the rest of the line.
   - The glyph class stays in `MTGGlyphs`. Its IR is a typed lowering rule in `MTGRulesIR`, because `MTGRulesIR`
     references `MTGGlyphs` and not the other way round. One file per card.
   - A generator writes the C# from the JSON. The gate is identical IR over the whole corpus. Lines that can't be split
     cleanly keep a whole-line glyph.
   - **The risk is references across clauses.** "It" in one clause can name something from another, and a whole-line override hides
     that. Try 50 varied lines before generating thousands.
5. A test fails when a card-specific entry has become redundant, so the pile can't silently grow back.

## Phase 3: validate the rest

- Card-specific entries: every one, since nothing else vouches for them.
- Lines made by rules: check each *rule* on a varied sample of its cards, weighted towards rules with many cards and rules that have
  been wrong before.
- Order by use: cards in the deck library first.

## Phase 4: playtesting

The loop (`PLAYTEST-LOOP.md`) finds three kinds of thing, which need different games and shouldn't share a queue:

| Queue | Best found by | Priority |
|---|---|---|
| Engine and IR bugs | Decks chosen for cards and mechanics not yet played; players who try odd lines | First |
| Bot mistakes | Real decks, played well | Collected as positions for phase 5; fixed only when they spoil games |
| Duel screen | People playing | Whenever convenient |

Track which cards and IR node kinds have been *resolved in a game*, and pick decks to fill the gaps.

## Phase 5: the learned opponent

`BOT-MODEL.md` has the technical plan. What this adds:

**One shared model that is told its deck, not one per archetype to begin with.** Most of the game (combat, mana, tempo, card
value) is the same for every deck, and separate models would each learn it from a fraction of the data. Strategy is what
differs, so the model gets the decklist as an input. Then specialize: fine-tune the shared model per archetype, or per deck, and keep a
specialist only where it beats the shared model with the same deck.

**Not the whole corpus at first.** Start with a small closed set of decks and widen it. Reading cards through their IR lets the model
*attempt* a card it hasn't seen; it won't make it good with one.

**Combos need their own work.** Self-play rarely stumbles on a line that pays off only when finished. In rough order of cost:
- give the search a deck's known combos as goals (which cards, which zones, what it does);
- start training games one step from the win, then two, then further back;
- measure combo decks separately, by how often and how fast they finish. An average win rate hides them.

Storm already needs this: its kill is beyond the search's one-turn horizon.

**Steps, each with a gate:**
1. Measure how many games an hour the engine can play. This decides what is feasible.
2. Copy the search bot on a few decks. Gate: about as strong, far less computation.
3. Put the network inside the search. Gate: beats the search bot at equal time.
4. Self-play against a league of older versions. Gate: keeps gaining, with no deck collapsing.
5. Specialists and combo training, then more decks.

**Tuning the opponent:** strength from search time and how often it picks a lesser move; style from the specialist. It never
sees hidden cards.

**Hardware:** this machine has an RTX 4080 with 16 GB, which suits the 5–20M-parameter model in `BOT-MODEL.md`.

## Open questions

1. Is the order right, in particular the validator before the trimming?
2. Is clause-level C# the right home, with whole-line glyphs only where a line won't split?
3. May the Scryfall rulings file be downloaded for phase 1?
4. For phase 5, which decks first: the DSK decks, or Premodern (37 decks in 15 archetypes, with arena history)?

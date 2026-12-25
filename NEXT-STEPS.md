# Next steps: from provisional coverage to a trained opponent

The overall plan, drafted 2026-12-22 for the user's review. Every card in scope is executable (31,877 of 31,938), but
"executable" isn't "right": units 71–73 alone corrected about 45 cards that already counted as done. This file sets
the order of what follows. Each phase keeps its own manual; this one only says what comes next, why, and when it's done.

**Status:** the order is agreed (2026-12-22). Phases 0 to 2 are done (2026-12-23): no override is left in JSON. Of the 4,848 lines that had one, about 2,660 are read by the grammar and its rules, and 2,189 are held by their cards' own classes. Phase 3 is next, the cards of the deck library first.

## What we had, measured on 2026-12-22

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

Counting repeated wording says little about whether a line can be read, though. A glyph grammar composes small patterns,
so what matters is whether a line's *pieces* are familiar. That was tried:

### Trial: can the grammar read these lines after all?

- **A random sample of 40 blocked lines, sorted by hand:** about 25 lack one small piece (a word, a slot, a condition), about 10
  need a moderate new pattern, and about 5 are truly odd (Total War, Coalition Flag, Goblin Artisans). This is a judgement, not a measurement.
- **Seven small extensions, aimed at 7 of those lines, made 6 of them lower.** Five records equal the hand-written ones. The
  sixth (Edgar's Awakening) is better: "when you do" becomes `WhenDone`, where the override had a plain condition.
- **Most of the pieces were already there.** "Reduced by {4}", "7 minus the number of", "that creature's controller" and the leading "for each"
  frame all have glyphs. What was missing was one more alternative in some slot. The noun phrases (`Permanents`,
  `IndefinitePermanent`, `SpecificTarget`, `CountedTargets`) each keep their own list of what may follow the noun, so "that attacked this turn"
  worked in three of them and not in the fourth.
- **The seven extensions closed 12 lines before the literals were moved out of the way.** At that rate, one phrase at a time is slow.
  Making the slots consistent everywhere should pay better, and so should ranking the gaps by how many lines each one blocks.
- **Lines fail whole.** A 16-word clause with one unknown word gives nothing. Smoke Spirits' Aid shows the other failure: "for each of up to X
  target creatures, draw a card" reads, and so does its token on its own, but the two together don't. The cause isn't known yet.

So most of the tail looks readable. How much is worth reading is a question of yield per change, to be measured as phase 2 goes.

### What stood in the way: glyph order (settled 2026-12-23)

- Unmarked top-level glyphs were tried longest regex first. A new alternative lengthened every glyph that contains it, which could
  reorder glyphs that had nothing to do with it. The seven extensions together changed five other cards and broke three
  (Hornet Cannon, Rekindling Phoenix, Kaito, Dancing Shadow); the parts tried on their own didn't break the two cards retested.
- Now the glyphs say it: named places (`[WholeLine]`, `[Fallback]`, `[LastResort]`) and `[YieldsTo(typeof(Other))]` where two conflict, with
  no numbers and no lengths. `ConsoleUtility ordercheck` fails if a line's meaning hangs on anything else. See `GLYPH-ORDER-TODO.md`.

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

## Phase 0: agreed scope (done, coverage unit 75)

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
   cases people get wrong, and nobody here wrote them.

**Measure it first.** Git history holds the wrong record and the corrected one for the lines fixed so far. Run the validator
on the wrong versions (how many does it catch?) and the corrected ones (how many false alarms?). That says which
checks earn their cost before they run on everything.

**So far (2026-12-22).**

- `tools/validate/lints.py` (check 1): 247 leads on 36,864 different lines in 7 seconds. It catches 21 of 351 records that history shows were wrong, and
  gives 13 findings on the corrected ones. Cheap, but a small net.
- `tools/validate/twins.py` (check 2, same wording): 399 of 3,806 shared wordings are lowered in more than one way, mostly harmless.
- Override against grammar (check 2) finds the most. Read as families, the differences showed general faults, now fixed as lowering rules
  (`WhatWasMade`, `TheyPut`, `WheneverThisTurn`, `WhatItAttacks`, `ReferenceKinds`, `ReductionLimits`, `QuotedSteps` and `AskedLater`). They made 216 overrides unnecessary (4,678 lines still have one) and corrected cards that had none
  and counted as playable. The overrides are the answer key: write a rule, lower the overridden lines without their overrides, and
  see whether each comes nearer. No line that matched its override may stop matching.
- Before an override is retired, compare each reference's wording and antecedent too, not only its binding: the engine reads both, and Slab Hammer
  stopped working over a stale antecedent.
- The blind read-back works and keeps finding faults: `tools/validate/readback.py` writes batches of records without their
  texts, a reader puts each into a sentence before opening the key, and suspects are played before they count. Three readers
  caught 56%, 55% and 63% of the records known to be wrong (leaving out one family the first had learned) and rarely
  accused a good one. About 1,630 of 24,759 shapes read so far gave 132 wrong cards. The known-wrong records are used up, so
  a later reader can't be scored the same way without new ones. Use a fresh reader each round, skip
  the shapes read before (`--skip`), and search the corpus for the pattern behind each fault, since siblings are wrong too.
- Still to do: the rest of the override differences, more read-back rounds, group play-outs and the rulings.

A wrong record that came from the lowering, or that has siblings, gets a lowering rule. An override is the last resort.

## Phase 2: trim, then move to C#

The aim is that the grammar reads as much as it reasonably can. Hand-written IR is the last resort.

1. **Make order safe first.** Done: the glyph source alone decides the order (`GLYPH-ORDER-TODO.md`). The frozen order file that was planned as
   a stop-gap was never made, and isn't needed. `ordercheck` lists every pair of glyphs that read a line with different IR and have no
   mark between them; each is settled in the glyphs themselves (a tighter pattern, or `[YieldsTo]`).
2. **Build a gap finder.** For a line that doesn't match, report how far the best glyph got and what it wanted next. Rank the
   gaps by how many lines each one blocks.
3. **Make the noun phrases consistent,** so whatever can follow one kind of noun phrase can follow all of them.
4. **Work the ranked gaps in batches.** `tools/coverage/trim-batch-1.patch` holds the trial's seven. The gate for each batch: no other card's
   record changes unless meant to, and a retired override's IR is equal to the grammar's or judged worse than it.
5. **Compare records by meaning.** Many of the 490 lines that "differ" only write the same thing another way (a condition stated twice, "its"
   for "itself", a default left out). The comparison should ignore those. The validator judges the rest, and either side can be
   wrong: on Rebuild the City the grammar loses "vigilance and menace" from the copies.
6. **Stop** when batches retire too few lines to be worth their risk. Then move what remains to C#.

**What a card-specific entry looks like.** The glyph's class says what its clause means, in one of two ways (`ICardSpecific`). The mechanism
and a pilot of 60 glyphs were brought forward and landed on 2026-12-22:

```csharp
// A: other words that the grammar reads; the line is read with these in the clause's place
public string Reads => "whenever this enchantment or another legendary creature you control enters, create a food token";

// B: the IR in C# (Ir. is MTGRulesIR.Model; IrWords has the short names)
public Ir.IrNode Means => new Ir.Destroy(
    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType", true)])));
```

- Prefer A. There is no IR to write, and it gains from every later fix to the lowering.
- The entry covers its own clause and no more. The rest of the line is read by the rules, and every card with the clause gets the entry. A line
  override still wins over it, for a line where the rules get the *rest* wrong (Chandra, Heart of Fire).
- `ConsoleUtility irsource` writes B from an override's IR, and the override's note goes above it as a comment.
- `CardSpecificTests` checks every entry: complete, in the vocabularies, and still needed. An entry whose clause the grammar has come to read
  the same way fails the test, so the pile can't silently grow back.
- *What the pilot measured:* 20 of A, 20 whole-line B, 20 part-line B; 75 lines, of which 74 needed their override no longer. Of the 2,492 lines
  blocked by a single card-specific glyph, 1,662 can be cut to that glyph's piece by a script; 830 can't, as around that clause
  too the override and the rules' reading differ. Those have to be settled line by line.
- *The cost of B:* a change to a glyph class means building the grammar again (70 to 95 seconds) before anything can be compared, where a
  change to the lowering rules or a JSON override takes 3. So JSON overrides stay the way to work while a meaning is being worked out;
  settled ones are moved into the glyph classes in large batches, a stage at a time.

## Phase 3: validate the rest

- Card-specific entries: every one, since nothing else vouches for them.
- Lines made by rules: check each *rule* on a varied sample of its cards, weighted towards rules with many cards and rules that have
  been wrong before.
- Order by use: cards in the deck library first.

**Measured (23 December 2026):** 210 cards drawn at random from all 31,932, each judged from its text before its record was read and then played: 11 were wrong, 5% (95% interval 3% to 9%), 7 of them (3%) in ordinary play. Every fault was in the engine, none in a record. So the hand-written lines the deck library plays are done (9% to 14% of those had been wrong), and the next rounds go through the words of the records and ask of each whether the engine acts on it (`RandomSampleTests1` and `2`, `EngineWordsTests1` and `2`). A second sample of 210, after about 40 general causes had been mended, had 10 wrong: no measurable fall (21 of 420 together, 5%; 13 in ordinary play, 3%). The faults are a long tail of small gaps, each shared by a handful of cards, so the whole pool is not swept further for its own sake: the sets and decks that are played come first, whole. Duskmourn is first (`DuskmournDecksTests`, `DuskmournSetTests1` and `2`). All its 276 cards are played: 34 were wrong (12%, more than the pool because of Rooms and its other new mechanics), all mended. Next: its cards in combination, and what the Search bot plays badly with them.

## Phase 4: playtesting

The loop (`PLAYTEST-LOOP.md`) finds three kinds of thing, which need different games and shouldn't share a queue:

| Queue | Best found by | Priority |
|---|---|---|
| Engine and IR bugs | Decks chosen for cards and mechanics not yet played; players who try odd lines | First |
| Bot mistakes | Real decks, played well | Collected as positions for phase 5; fixed only when they spoil games |
| Duel screen | People playing | Whenever convenient |

Track which cards and IR node kinds have been *resolved in a game*, and pick decks to fill the gaps.

## Phase 5: the learned opponent

**Under way since 24 December 2026** on the ten "DSK Curated" decks (`decks/dsk`), which the user knows well and plays against the bot: steps 2 and 3 below at once. State and results: `BOT-MODEL.md`, "Training under way". What follows is the plan as agreed.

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

**Good games are the scarce thing, not games.** No public collection of human constructed games has every decision (the notes at the end of
`BOT-MODEL.md` say what there is). So the teacher is search: a move found by thinking longer is better than the player's first idea, the
model learns it, and a better model makes the search better. Human draft data (17Lands) helps with what a winning board looks like, with
mulligans, attacks and blocks, and with guessing a hand; it is a head start and a check, not the teacher.

**Guess the kind of card in the opponent's hand, not the card:** cheap removal, a counterspell, a trick, a sweeper, nothing, from their
colors, the mana they leave open and what they've shown. The IR says which card is which kind. Exact cards matter against combo decks and
known lists.

**Steps, each with a gate:**
1. Measure how many games an hour the engine can play, and whether the search bot with ten times the thinking time clearly beats itself at
   the usual speed. If it doesn't, there is no teacher yet and the search comes first. No GPU needed.
2. Copy the search bot on a few decks. Gate: about as strong, far less computation.
3. Put the network inside the search. Gate: beats the search bot at equal time.
4. Self-play against a league of older versions. Gate: keeps gaining, with no deck collapsing.
5. Specialists and combo training, then more decks.

**Tuning the opponent:** strength from search time and how often it picks a lesser move; style from the specialist. It never
sees hidden cards.

**Hardware:** three machines. One GPU is enough to train a 5–20M-parameter model; playing the games is CPU work and there are 40 cores in
all, so games are the likely limit. That speaks for one base and few specialists: each model trained from nothing would need its own games.

| Machine | GPU | CPU cores |
|---|---|---|
| This one | RTX 4080, 16 GB | 24 |
| OMEN | RTX 3090 | 8 |
| FROST | RTX 5090 | 8 |

(SURFACE and BAMBU play games too, without a GPU of use. Training runs on OMEN for now, through `tools/model/remote.py`, at the user's wish.)

**Open:** which decks to start with (proposed: 8 to 12 varied ones, two of them combo), and how many models. The user leans to whatever
plays best, specialists or LoRA-like layers for archetypes, combos or decks included; the goal is better than most skilled humans. The
first test: a specialist for one combo deck and one aggressive deck against the base playing the same decks.

### Where it stands: stopped on 25 December 2026, 15:10, at the user's word

Model training is on hold (the user's wish). In its place Opus agents play to win against the bot, a second agent reviews the games, and what holds up under strong play is mended; the user's own F8 reports come first. Live is a0ed8e633. To pick up, in this order:

1. **Close choices played out** won their match (57.2%; `BOT-MODEL.md`) and are to be switched on in the service.
2. **`hasty`** in its new form is measured harmless in 60 fresh games: on by default again (`SearchOptions`, the arena and `BotFactory`).
3. **The user's report on Vengeful Possession** (`20261225-202501-31d171021d-g1-t17`, open) has two halves. The better of two targets that score level: finished on the local branch `h2-targets` (d024e7158, switch `better`), not merged; it takes the right creature in 12 of 12 replays of the report and changed nothing in 18 fresh games, so nothing is known of its worth (`bash C:/tmp/ag/h2/cmpt.sh 160 5250000` goes on counting). And the borrowed creature stayed at home, where attacking with it as well is worth 17 points (±9) in strong play, 64 deals, while the rollouts call it 11 points worse (126 against 172 wins of 400), for a reason not found yet. One fault seen on the way: `CombatPlans.SwingBack` counts a borrowed creature among the player's blockers, though it will be the opponent's by then.
4. **The match of `kills` and `ambush`** (seed 1160000000, 1,000 pairs, `C:/tmp/ag/h2/match-g`): read once with `python C:/tmp/ag/m1/pairs.py 1000 1160000000` when all 2,000 games are in; the rule is in `BOT-MODEL.md`.
5. **A third round of agents** (20 games) with all of that in.
6. **Checks broken off:** `blocked` over 64 deals, 4 of 5 games in and no harm seen (`bash /c/tmp/ag/h1/queue5.sh "B/G Delirium"` plays the last); how often `lurks`, which is live, and `ambush` act in fresh games, not begun (`bash /c/tmp/ag/h1/lurks.sh`, after merging master into `h1-removal`). The report 154433 needs `lends` and `kills` both. Also whether four more deals should settle a double check with a small lead, and how often `partial=1` finds an attack that was never weighed (the report 151326): `C:/tmp/ag/m3/over/plan.txt` says how to go on, and the verdicts on the attack reports are on the local branch `m3-attacks` (fa2665df3, documentation only).

## Decisions

- 2026-12-22: the order above is agreed. The Scryfall rulings file may be used; it is at `%LocalAppData%/MTGDuel/assets/bulk/rulings.jsonl.gz`,
  keyed by `oracle_id`. Premodern is the likely first deck set for phase 5, the details left for later.
- 2026-12-22: the glyph source must decide the order by itself (done 2026-12-23, without the frozen order file first thought of as a stop-gap). Card-specific IR is
  written in the glyph class, as a rewording or as typed C#. The overrides are worked gap by gap in a loop, after phases 0 and 1.
- 2026-12-23: before anything else, one last round of general rules, then all remaining overrides into the glyph classes, then the glyph order
  settled for good. Bulk games between bots matter less than agents that look for doubtful readings and play them; a few are enough to
  check that. What the user most wants after that is phase 5.

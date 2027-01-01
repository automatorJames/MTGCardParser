# Every card proved in play

The user's goal (31 December 2026): every card of the corpus is validated in a duel by an agent, and every *distinct* ability has a test. An ability that another card has too needs no second test.

**What is distinct.** `tools/validate/parcels.py` gives each ability a shape: its record without numbers, colors, subtypes and names. The corpus has 24,407 shapes on the 31,879 cards in scope. On the first day 11,056 of them stood on a card that some test names; the 13,351 others stand on 11,084 cards, cut into 90 parcels.

**Stages.**
1. The parcels: an agent plays every line of its cards, mends the faults it finds, and leaves plays and a ledger.
2. The shapes that count only because a test names a card (`parcels.py --strict` doesn't count them): the existing tests may be about another ability of the card. What the older tests do show is in `tools/validate/old-tests.tsv`, which `--strict` counts: of 9,788 shapes left after stage 1 it proves 6,827. The other 2,961, on 2,407 cards, are cut into 20 parcels like those of stage 1.
3. The cards that have no play of their own because their abilities are all proved on others: `castcheck` and `abilitycheck` cast and use each, and a random sample is played by hand to measure what is still wrong. The sample (parcels 091-094, 400 cards, 1 January 2027) had 16 wrong: 11 of the 124 cards with an ability that no other card has, 5 of the 276 others, none of the 59 with less than 60 characters of text. So the cards with an ability of their own (4,263 once stage 2 is done) are played by agents too, the longest texts first, and the other 13,776 are left to the two checks.

**Where things are.**
- `MTGEngine.CardTests`: the plays, small and quick to build, apart from `MTGEngine.Tests`. `CardPlay.cs` has the helpers, `Parcels/ParcelNNNTests.cs` an agent's plays. Any card can be named while `CARD_CORPUS` is set to the lowered corpus; `tools/validate/fixture.py` writes `Cards/cards.jsonl` when a wave is merged, and again after a change to the lowering.
- `tools/validate/ledger/NNN.tsv`: card, verdict (ok, fixed, open, skipped), tests, note. `tools/validate/check_ledger.py` checks it against the parcel and the tests.
- `C:/tmp/val`: the brief (`BRIEF.md`), the scripts, the parcels, a worktree `wNNN` and a folder `aNNN` for each agent.
- `tools/validate/old-tests.tsv`: the abilities a test of `MTGEngine.Tests` notices the loss of, one row a shape. `tools/validate/mute_old.py <rules.jsonl> <work folder>` writes it (some ten minutes; `--again` after the tests have changed): it blanks each ability whose shape no ledger proves, and each step of it, and sees which tests fail. Tests of the computer's play and tests that read a card's record don't count. A row is void once its card no longer has the shape, so run it again after larger changes of the lowering. Its work folder keeps `noticed.json`: what each test said, and the steps no test noticed.
- Where it stands: `parcels.py <rules.jsonl>`, and with `--strict`.

**A parcel from start to end** (scripts in `C:/tmp/val`; each says at its top what it does).
1. `setup.sh NNN`, then an agent told to do the brief for that number. Themes sit side by side, so a wave takes every ninth parcel (001 010 019 …, then 002 011 020 …), and a finished agent's slot goes to the next in line. About ten agents at once suit this machine; `heavy.sh` makes their long test runs wait for one another.
2. Agents write each fault they are about to mend in `mending.md`, and look there first: in the first wave several mended the same one.
3. `review.sh NNN` shows what changed outside the plays. Read it before merging: a mend for one card often holds for many.
4. `merge.sh NNN…` puts the commits on master, lowers the corpus again if the lowering changed, runs every card test, the ledger check and `mute.py` (it blanks one line of each card at a time, to see that a test notices: where the ledger gives one test to several cards, by a row that names the card; "doubtful" is a line that only some other row of it noticed), renews the fixture and pushes. It commits no fixture and pushes nothing if anything failed. `clean.sh NNN…` then takes the worktree away, unless it holds something master hasn't.
5. What was found and not mended goes in `open.md`.

**A release, every five to ten parcels.** The services read their card rules from `C:/Users/James/source/forge-study/lower-r15/rules.jsonl`: publishing the code alone leaves the mends of the lowering out. `release.sh check` runs both suites and a speed comparison on master; `release.sh publish` takes only the commit that passed, keeps the old rules file beside the new one, and publishes the duel service and then the overworld. Merge nothing in between, and look first that no match is in progress.

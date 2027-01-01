# Every card proved in play

The user's goal (31 December 2026): every card of the corpus is validated in a duel by an agent, and every *distinct* ability has a test. An ability that another card has too needs no second test.

**What is distinct.** `tools/validate/parcels.py` gives each ability a shape: its record without numbers, colors, subtypes and names. The corpus has 24,407 shapes on the 31,879 cards in scope. On the first day 11,056 of them stood on a card that some test names; the 13,351 others stand on 11,084 cards, cut into 90 parcels.

**Stages.**
1. The parcels: an agent plays every line of its cards, mends the faults it finds, and leaves plays and a ledger.
2. The shapes that count only because a test names a card (`parcels.py --strict` doesn't count them): the existing tests may be about another ability of the card.
3. The cards that have no play of their own because their abilities are all proved on others: `castcheck` and `abilitycheck` cast and use each, and a random sample is played by hand to measure what is still wrong.

**Where things are.**
- `MTGEngine.CardTests`: the plays, small and quick to build, apart from `MTGEngine.Tests`. `CardPlay.cs` has the helpers, `Parcels/ParcelNNNTests.cs` an agent's plays. Any card can be named while `CARD_CORPUS` is set to the lowered corpus; `tools/validate/fixture.py` writes `Cards/cards.jsonl` when a wave is merged, and again after a change to the lowering.
- `tools/validate/ledger/NNN.tsv`: card, verdict (ok, fixed, open, skipped), tests, note. `tools/validate/check_ledger.py` checks it against the parcel and the tests.
- `C:/tmp/val`: the brief (`BRIEF.md`), the scripts, the parcels, a worktree `wNNN` and a folder `aNNN` for each agent.
- Where it stands: `parcels.py <rules.jsonl>`, and with `--strict`.

**A parcel from start to end** (scripts in `C:/tmp/val`; each says at its top what it does).
1. `setup.sh NNN`, then an agent told to do the brief for that number. Themes sit side by side, so a wave takes every ninth parcel (001 010 019 …, then 002 011 020 …), and a finished agent's slot goes to the next in line. About ten agents at once suit this machine; `heavy.sh` makes their long test runs wait for one another.
2. Agents write each fault they are about to mend in `mending.md`, and look there first: in the first wave several mended the same one.
3. `review.sh NNN` shows what changed outside the plays. Read it before merging: a mend for one card often holds for many.
4. `merge.sh NNN…` puts the commits on master, lowers the corpus again if the lowering changed, runs every card test, the ledger check and `mute.py` (it blanks one line of each card at a time, to see that a test notices: where the ledger gives one test to several cards, by a row that names the card; "doubtful" is a line that only some other row of it noticed), renews the fixture and pushes. It commits no fixture and pushes nothing if anything failed. `clean.sh NNN…` then takes the worktree away, unless it holds something master hasn't.
5. What was found and not mended goes in `open.md`.

**A release, every five to ten parcels.** The services read their card rules from `C:/Users/James/source/forge-study/lower-r15/rules.jsonl`: publishing the code alone leaves the mends of the lowering out. `release.sh check` runs both suites and a speed comparison on master; `release.sh publish` takes only the commit that passed, keeps the old rules file beside the new one, and publishes the duel service and then the overworld. Merge nothing in between, and look first that no match is in progress.

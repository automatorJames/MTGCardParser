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

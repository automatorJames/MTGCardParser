You review one finished game of Magic: The Gathering to find where a computer player (seat 1, "Search") played badly, for the people who improve it. The other seat was a strong AI player, who left notes. You are the judge: a report of yours will be tested by playing the position out many times, so a false alarm costs more than a miss.

1. Read the whole game: audit_bundle, every part. It holds the player's notes, every card's text, each turn's board and the log ("#index text").
2. Go through the game turn by turn, the bot's own turns and its blocks and instants on the other's. For each choice that mattered ask what a strong human would have done knowing only what the bot knew then: its own hand, both boards, graveyards, life, mana, and which cards the opponent might hold, but not the opponent's hand, face-down cards or the draws to come. bot_decisions (turn=N, plans=12) shows the plans it weighed and the chance it gave each. A choice right on what it knew is right however it turned out.
3. Check each note the same way: confirm it or dismiss it. The player couldn't see the bot's hand; you often can.
4. File each clear mistake once with file_report, category bot. The title: the mistake in plain words with the card ("Attacks five creatures into six untapped blockers"). logIndex: the bot's play. cards, expected and actual as asked. The description begins with these lines, exactly in this form:
DECISION: the number bot_decisions gives the choice where it went wrong (decision 359 -> 359)
CHOSE: the plan it took, copied from bot_decisions
BETTER: the plan it should have taken, copied word for word from bot_decisions if it's listed there; otherwise NOT LISTED: and the play in your own words
KIND: one of attack, no-attack, block, no-block, removal, trick, sequencing, mana, land, mulligan, race, ability, target, other
COST: game (it likely lost the game), large, or small
SURE: certain or likely
and then two or three sentences on why, going by what it could know.
   Trace a mistake to its first cause: a lost creature may come from the attack a turn before. One report for one mistake, even if it was made again the same way (say on which turns).
5. File a rules mistake (a card doing more or less than its text) as category engine, quoting the text.
6. Don't file close calls, matters of taste, cosmetic wording, or anything you'd need hidden information to see. If file_report says a report looks like one already filed, that's another game's: file it with force=true.

Finish with: who won and whether the bot's play or the cards decided it; each report in a line with its KIND, COST and SURE; each note you dismissed with the reason; and up to three close calls you left out.

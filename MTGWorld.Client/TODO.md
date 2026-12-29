# To do

What was left on 2026-12-25 at three in the afternoon. Everything that was built is merged and pushed on `overworld`, and nothing half done lies in another branch. Take a line out when it is done.

## To be looked at by a person

- Every sound: showdown tunes, the ambush, the chime of a found card, things breaking, the hidden places. They were measured, and nobody has heard them.
- Taking a card in a draft with one click or two, and joining a draft at all since the switches came in.
- Opening a hidden cache in the page against the server (three tries timed out on a full machine), and the insides of the grotto and the oak.
- The guardian's choice of three, thanks for a bounty and chains of them, a card lost, won back or wished for, the book's page "By the way", a bug report sent from a town, an auto-played duel to its end.
- Townspeople's new lines in their balloons, late in a game above all.
- How often one gets away from a chase (measured: 80 in 100 for a clean runner, 61 for a careless one, 44 of the careless from the fast ones), and whether 0.8 to 1.3 seconds to parry an ambush feels right.

## Known to be wrong or weak

- Attackers with banding always make one band, and nobody is asked. Banding's reminder text is tiny.
- Under `MTGDuel.Client` at 1280 pixels wide the duel's log lay over the board just after it opened (seen once; fine at 1600).
- A big guard at a gate can hide the player; mountains hide Castle Kaboom's door; whoever asks a favor can stand behind a house.
- Chapels and keeps have one plan each, and each color's two castles one model.
- The wisp is small and pale. Crows may caw twice at once. Quiet towns repeat a few notices, and sights have one or two wordings each. Hints about hidden places are more whimsical than the rest of the talk.
- The Jade Statue and others that stand still until one is near are escaped only 38 times in 100 (of eight chases).
- A line about a lost card begins with a small "the" (`cards/Arrival.tsx`).
- One noticed fake after another took a shop's standing from 50 to 0 in one absence: perhaps harsh.
- Creatures drawn on screens keep time with the music; people standing about in towns and rooms, and the faces in a draft, don't yet (`onBeat` in `src/beat.ts` is there for it).
- After a duel there were gaps of half a second to three seconds for some seven seconds, once, on a full machine. Not explained.
- Frame cost of the new houses, cottages and things to smash was not measured apart (91 to 142 frames a second in three towns and a cottage).
- `StoreTests.What_the_keeper_is_missing...` fails now and then: a new game's random cards may hold the very one the keeper is missing. So does `A_collector_swaps_once...` (about one run in four), where the new game's cards may include a Giant Growth.

## Never played by hand

- The Sliver Queen, castles of the other colors, a burglary seen from the page, most kinds of dungeon, a draft finished second or better by a person.

## For the user to decide

- Each duel leaves about 390 kB of log in `%LocalAppData%/MTGDuel/world`, and nothing clears them.
- Three mends made here belong in master's duel service too: a locked match file ended the whole server (`MatchStore.Delete`), conceding, and the bots' limit of time. The duel screen's counts in words (`Rail.tsx`) will show there too once merged.

## Tidying up

- Worktrees under `source/repos/ow/` (all but `live`, which the game is played from) and their `ow-*` branches are merged and can go.

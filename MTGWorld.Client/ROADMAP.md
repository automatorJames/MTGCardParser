# Roadmap: collect them all

Third draft, 2026-12-25, after the user's own account of what the game is and their notes on cards as things, the night, the living map and a shop of one's own; agreed ("go with what feels right"). It replaces the first, whose story of a world losing its music was mine and is dropped: music and rhythm are a small hook, not the theme. `README.md` says what the game is now and holds the decisions already made; this file says what comes next, in units that agents can build side by side.

## The loop

1. **Start weak**, with a plain deck of Alpha and Beta cards.
2. **Beat ever more exotic creatures** and take their cards.
3. **Build better decks** from them.
4. **Beat the guardian of a passage** with such a deck. Guardians have better decks and cheat a little.
5. **Go where that leads:** new lands, towns to trade in, dungeons with good loot, drafts, bounties.
6. **A new set comes out**, in the order the real ones did, with new cards in the shops, new creatures on the roads and new decks to build and to face. Back to 2.

Over all of it lie the books: every card of every set, every creature, and how one has fared against each.

## Where it stands

By a quarter to three in the afternoon of 2026-12-25 waves 0 to 5 are built and merged, and so is what playing it brought up; the plan below is left as it was agreed.

| | Units |
|---|---|
| **Built** | F1 to F6; G1 to G7; D1 to D4; P1 to P3; E1 to E4; M1 to M3, M5 to M9; S1 to S5; N1 to N13; P4 and M4; the Sliver Queen's dungeon |
| **Built after playing** | Towns, stores, halls, inns and cottages all unlike; hidden places with caches, things to smash, those who pass by; talk and bounties that answer to this very world, in plain words; showdown music and quick changes; undo, auto-play, bug reports, paying to walk away; endings that tell all in one place; chases one can get away from |
| **Known to be weak** | Chapels and keeps have one plan each; attackers with banding always make one band, unasked; the wisp is pale; quiet towns repeat a few notices |
| **Not known** | How any of it feels to a person: the sounds are measured and unheard, and only bots have played the duels by which it is balanced |

Three facts from before the building, which the plan went by:

- **The cards are there.** The engine plays nearly every card of each early set (286 of Alpha's, 75 of Arabian Nights', 307 of Legends', 335 of Mirage's), so sets can come out and be drafted whole. Rarity by printing is in the card file already on this machine.
- **No creature's deck keeps to its own time.** Of 1,470 nonbasic cards in the sixty decks, 765 were first printed after the creature's own set. Through the ante they would give away sets that aren't out.
- **A starter deck beats the weakest creatures three times in four and the strongest hardly ever** (77, 67, 41, 26 and 6 percent by strength, a rough first look with simple bots on both sides). That is about the climb the loop wants, so long as better cards do close the gap, which has yet to be measured.

## What every unit holds to

1. **Better decks are how the player grows.** No levels. What friends in the towns lend one is a little life, never enough to make cards matter less.
2. **Everything ends in cards**, or in the coins to buy them, and everything won goes in a book.
3. **Whimsical and cute, with character.**
4. **Nothing gets in the way of the walk.**
5. **Mouse only.** The right button does what there is to do; new screens are buttons in the bar.
6. **Cheating is open.** A guardian may begin ahead, and says so. No opponent ever looks at the player's hand or library.

Settled, and not to be reopened: steering by the cursor (not compass, joystick or keys); no dash; no hint of what to press in an ambush; no blades in town; hits match what is seen; movement is in the limbs, never a skewed sprite; no text for the oof; no music during a duel; the duel's own card frames with pixel art; an ante drawn at random from both decks in every duel; all art and sound made in code.

## Wave 0: ground to build on

F1 to F3 touch the same files, and are done one after another by one agent; the rest go beside them.

| Unit | What | Done when |
|---|---|---|
| **F1 The world remembers** | Place, hour, beaten guards, opened chests, dungeon progress, ground seen. New table `WorldState`; `Sim` gives and takes a plain snapshot. | Closing the page anywhere, a dungeon included, and opening the game again comes back to the same spot. |
| **F2 Room to work** | `sim.ts` (1,570 lines), `diorama.ts`, `App.tsx`, `WorldGame.cs` and `WorldStore.cs` split by subject, with places to register a new kind of site, room, thing, screen, table and endpoint. Nothing behaves differently. | All tests pass untouched, and a dummy place with a room and a screen needs no edit to a shared file. |
| **F3 The ledger** | Every deed written down by the server: each duel with whom, with which deck, won or lost, in how many turns; each card got, how and from which set; places, drafts, bounties. Table `WorldDeed`. | Statistics, bounties and rewards all read from it, and it gives the right win rate for a scripted game. |
| **F4 The calendar** | Which cards each set has, at what rarity, and what a pack of it holds, from the card file. A game knows which sets are out. | Any query for cards can be held to "out by now", and a test holds the first thirty sets to their real order and size. |
| **F5 The scales** | Any deck against any creature or guardian in about a minute, with the bots the game really uses; also a deck grown over twenty, fifty and a hundred won duels. | It prints the climb as a table with its uncertainty. Everything below is balanced on it. |
| **F6 The bench** | One shared Chrome (each new one costs the Windows account a wrong password), two pages at a time with a queue, addresses that open any scene, test games that are marked and swept up. | Two agents can look at two scenes at once without touching the user's saves. |

## Wave 1: the loop closes

| Unit | What the player gets | Notes | Needs |
|---|---|---|---|
| **G1 Sets come out** | The game starts with Alpha and Beta. A beaten guardian brings the next set: a crier in every town, posters in shop windows, new stock, new creatures on the roads. Shops, finds, chests and starting extras hold to what is out. | A set comes out once there has been enough of a stir since the last: creatures, cards, drafts, dungeons and bounties all count, and a guardian is half of it (at first each guardian brought one). Games already begun keep what they have. | F1, F4 |
| **G2 Passages** | Lands are shut off by cliffs and thickets, with eight passes, each held by a guardian. The starting land is open from the first, and what lies beyond can be seen from the gate. | The player can wade and climb, so only what is truly solid will do. A test walks thirty worlds: nothing is reached early, nothing is cut off, and every order of gates can be finished. Loops open up as shortcuts. | F1, F2 |
| **G3 Guardians** | Fourteen with names, a large sprite, a temper, and words before and after: eight at the passes and six in the keeps, which can now be entered. Each has a strong deck of its time and an open cheat: a land ahead, an extra card, a creature already in play, more life. | Beaten for good, and never bought off. Decks are by three agents, tuned on F5 so that a deck of that stage wins about 4 in 10. The engine needs a small addition to begin a duel with something in play. | F4, F5, G2 |
| **G4 Decks of their day** | All sixty decks rebuilt from cards out by their creature's own set, as exotic as that allows. | Seven agents, one file each, as they were made. Themes loosen where a tribe didn't exist yet. Weighed again on F5. | F4 |
| **G5 Pay** | Coins for each duel won, by strength; for the first of a kind, a choice of one card in three from its deck. The ante screen tells how strong a foe is and how one has fared against it. | Balanced so that a player who wins half the time still gets on. | F3, F5 |
| **G6 Bounties** | A board in every town: kill this creature here, fetch this thing from there, bring so many of this card. A mark on the map, a reward named beforehand, three at a time. | The hunted have names, better decks and something to know them by. Things to fetch lie in dungeons, houses and on couriers. At least sixty, made from patterns and from what is out. | F2, F3 |
| **G7 The books** | **Cards:** a page for each set with an empty pocket for each card not yet found, and a prize for finishing a page and a set. **Creatures:** a picture, met, won, lost, win rate, cards taken, and its deck as far as it has been seen. **Records:** duels, streaks, best win, coins, drafts, bounties, distance walked, by set and by deck. | Grows out of the binder. Creatures not yet met are shadows. | F3, F4 |

**After this wave the loop can be played round, start to finish.** That is the time for the user to try it.

## Wave 2: towns and depths

| Unit | What the player gets | Notes | Needs |
|---|---|---|---|
| **D1 Packs** | Booster packs of every set that is out, in the shops and as prizes, torn open one card at a time. | A pack costs a little more than it is worth on average, which a test holds. | F4 |
| **D2 The draft** | Eight at the table, three packs each, passed left, right, left, with fifteen cards a pack. Seven townsfolk who draft two colors sensibly, each with a leaning of their own, and build a deck of forty. | All on the server, and kept if the page is closed. Small sets are drafted together with their neighbors. Measured by whether their decks beat decks picked at random. | F4 |
| **D3 At the table** | The pack fanned out, picks laid in a pool sorted by color and cost, the others at the table with their piles, then the deck builder with only that pool and free lands. | The duel client's builder, given the pool. | D2 |
| **D4 The tournament** | Three rounds, best of three with sideboards, standings on the wall. Entry in coins; the drafted cards are the player's to keep; packs and gold by placing. | No ante, the one exception, as everyone plays with what they just drafted. The other tables are played by bots in the background. Held in towns by the calendar, more often in the bigger ones. | D1, D3, F3 |
| **P1 Dungeons that differ** | Laid out from rooms by chance, the same for one world, deeper and harder further out. Creatures stand in the way, loot is worth the trip, and what lies at the end is told at the door. The dragon keeps her own. | Rooms are text plans, as now. | F1, F2 |
| **P2 Six kinds of dungeon** | One for each home land, with its own trick, light, and two or three things to strike, light, jump or tiptoe past. | Six agents, files of their own. | P1 |
| **P3 Interesting places** | Three sights to each land worth a walk, seen from afar, each with something to do or find; and rooms behind the doors in town: an inn, a smith, a chapel, homes rich and poor. | Five agents. | F2 |
| **P4 Trade** | Prices that differ from town to town, a shopkeeper who pays well for what they are missing, and one card in the glass cabinet that is for sale at last. | Buying low and selling high is a living, but a thin one: a test plays the best route. | F4 |

## Wave 3: more sets

A set is a pack recipe, five creatures with sprites and decks of its day, and a poster. The pattern exists: the last six sets were drawn by six agents side by side in 5 to 8 minutes each.

| Unit | What |
|---|---|
| **E1 To Exodus** | Homelands, Alliances, Mirage, Visions, Weatherlight, Tempest, Stronghold, Exodus: forty creatures, for a hundred in all. These come with the fourteen guardians. |
| **E2 Onward** | Urza's Saga, Legacy and Destiny, then Masques, Invasion, Odyssey and Onslaught blocks: fifteen sets, seventy-five creatures. As far as time allows, always in order, and only as fast as each can be looked at and weighed. |
| **E3 Their own faces** | Guards, ambushers and couriers as particular as the roamers are. |
| **E4 Keeping up** | Creatures met long after their set was new have learned from later ones: a second, stronger deck, and a mark that shows it. |

## Wave 4: little things

Small, each by one agent in files of its own, next to something that is already there. All can be left out.

| Unit | What | Beside |
|---|---|---|
| **M1 Shiny ones** | Once in a long while a creature comes in the wrong colors and glitters. It carries a foil, which shimmers in the binder and in the duel. | The slash's rainbow |
| **M2 The one that got away** | Whoever won the player's card can be hunted down for it, and is on the bounty board at once. | The ante |
| **M3 Fishing** | The right button at the water's edge. Mostly boots; now and then a card in a bottle. | Water |
| **M4 Swaps** | Townsfolk who collect too: this for two of those. A good home for the fourth copy. | Townsfolk |
| **M5 Torn maps** | A scrap of a painting that shows where to dig. | The map, card art |
| **M6 Double or nothing** | After a win, a creature with spirit offers it: both cards again. | The ante |
| **M7 By night** | Some sleep and can be tiptoed past, others only come out then, with better cards. | Day and night, the dragon's tiptoe |
| **M8 Echo stones** | The rings of stones play a few notes to repeat, for a card. The one place where rhythm is asked for, and nobody has to. | The slash's notes |
| **M9 Cats** | Every cat can be petted. There is a page for it. | The cottage cat |

## Wave 5: a thing to hand to a friend

| Unit | What |
|---|---|
| **S1 The first five minutes** | Walking, striking, a duel, a shop and a deck, learned by what happens and not by reading. Can be skipped. |
| **S2 A title** | A title screen, names for saved games, and a new map for those who want one. |
| **S3 Light on its feet** | The memory that grows with every reload (240 to 870 MB in seven) found and freed; first load and frame time measured and cut. |
| **S4 One thing to run** | The built game served by `MTGWorld.Server` and published as a service beside the duel service, with its data kept through an update. Playing from outside the house is for the user to decide. |
| **S5 The table** | The foe itself across the table in pixels, pleased or sulking as it goes, and thinking times held short. |

## Wave 6: the larger game

What the user added on 2026-12-25. The first two are laid down with the groundwork, as they can't be added later without building again.

| Unit | What the player gets | Notes |
|---|---|---|
| **N1 Cards are things** | Each copy is its own: which set, what wear, whom it was won from, how many duels it has seen. Wear is slow and lowers its price; past half it can't be played without sleeves, which are cheap. Salty foes, known by their temper beforehand, may crease a card. | Every loss can be prevented or made good. |
| **N2 The living map** | Eighteen territories: six hearts, which never change, and twelve patches of allied colors with small castles, which do. Overhunted ground first goes quiet, then a stronger faction moves in. Changes come at dawn, with new banners and people on the road who tell of it. | The ground's shape stays; look, folk and creatures change. |
| **N3 Links** | A town one has stood up for lends a point of life in road duels (8 to 13). A town in trouble sends word; leave it be, and the link goes. | |
| **N4 Short duels on the road** | Two basic lands in play for both, 8 to 13 life against 6 to 14. Guardians and tournaments keep to 20 and an empty table. | Halving life alone took only a quarter off the length: about 20 turns to 15, simple bots on both sides. |
| **N5 The night** | Another game: robbers who want cards and coins, not a duel. One fights them, with hearts on both sides, and what they snatch can be run down and taken back. Only what is carried is at risk. Better finds, a night market. An inn skips it. | One small night first, for the user to try. |
| **N6 Counterfeits** | Cheap cards with something wrong in the painting, for those who look. Played against someone with a good eye, they bring down the Universal Judge, who gives the duel to the other. They can be made, by a steady hand. | |
| **N7 A game store in every land** | A guild hall, a half-flooded one with boats, a pawnshop in a cellar, tables round a forge, a treehouse, one great vending machine; each looks its own and does something the others don't: tournaments, auctions, damaged and doubtful cards, gambling for packs, swaps only, grading. | |
| **N8 A shop of one's own** | Bought in a town one has a link with, stocked from the binder, priced, decorated with trophies. Customers come while one is out, creatures too. It runs itself badly and rewards attention; new sets move prices, fakes hurt its name, robbers come at night. | |
| **N9 Swag** | Sleeves, playmats, deck boxes and dice, won or bought, and seen in every duel. | |
| **N10 Company** | A small copy of a beaten creature trots along behind. A kind beaten often enough lends its one talent: a spider's climbing, a merfolk's swimming, a balloon's drifting, a juggernaut's way with trees. | |
| **N11 The Daily Mulligan** | The towns' newspaper reports the player's real duels, badly. | Reads the ledger. |
| **N12 Equipment** | Two slots, and eighty things to put in them after real artifacts, each with an effect in duels or in the world. Bought from an outfitter, found and won. | In place of the hats, which the user didn't like. How strong the pieces are is still to be measured. |
| **N13 Paintings** | A few frames in the world can be jumped into: a small place made from one card's painting, where its rule holds. | Five, by hand. |

## In what order

```
F1 > F2 > F3 ──┬─ G2 > G3 ─┐
F4 ─┬──────────┼─ G1 G5 G6 G7 ┴─ the loop closes ─┬─ P1 > P2, P3, P4
    ├─ G4      │                                   ├─ M1 ... M9
    ├─ D1, D2 > D3 > D4 ───────────────────────────┤
    └─ E1 > E2: whenever an agent is free          └─ S1 ... S5
F5, F6 beside F1
```

If time runs short: **wave 0, wave 1, the draft (D1 to D4), P1 and E1** are the game the user described. The rest makes it fuller.

## How the team works

- **One conductor, up to six agents at once.** The conductor writes each brief, merges, builds, looks at it in the browser and pushes. Agents don't commit to `overworld`, start servers or browsers of their own, or start agents.
- **A brief** names the unit, the files that are its own, what to read first, what "done" means here, and the standing rules (this file's and `AGENTS.md`'s). Work that adds files shares a worktree; work that changes shared files gets one of its own.
- **Builds and suites wait their turn.** One `dotnet` build at a time, and one MTGWorld.Server only: a second would take up the first one's duels.
- **Nothing is merged untested or unseen.** Rules get a test. Anything drawn is looked at by whoever drew it and by the conductor. Anything heard is measured, and said to be unheard.
- **Every wave ends playable**, merged with master, pushed and served, with a short note of what to try.
- **What is a matter of taste** is built in its smallest form and listed for the user, and not polished further until they have tried it.
- **Between waves**, two agents who built none of it play the game and write down what is dull, unclear, broken or badly balanced. The worst of it is mended before the next wave starts.

## For the user to decide

Work goes ahead on the default unless told otherwise.

| Question | Default |
|---|---|
| May creatures' decks hold cards from sets that aren't out? | No: all sixty are rebuilt (G4), or a set coming out would mean little. |
| What brings the next set? | Each of the fourteen guardians, then deeds. |
| Best of three in drafts? | Yes, with a choice of single games when signing up. |
| Ante against guardians and in dungeons? | Yes, as in every duel. Only drafts have none. |
| Does the map begin blank, and fill in as it is walked? | Yes, with a Developer setting that shows it all. |

## Not now

Playing by keyboard or gamepad, duels and drafts between friends, Commander, a second continent.

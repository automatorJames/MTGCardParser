# Roadmap: from a world to walk in to a game to finish

Drafted 2026-12-24 for the user's review. `README.md` says what the game is now, and holds the decisions already made; this file says what comes next, cut into units that agents can build side by side.

## Where it stands

There is a large world with a feel of its own, sixty creatures with decks, shops, a deck builder, and real duels for ante. What it lacks is a reason to go anywhere:

- **Nothing leads on.** Keeps can't be entered. The rings of stones have a guard and nothing else. No one asks for anything, and nothing ends.
- **The world forgets.** Cards, coins, decks, shops and duels are kept; where the player stood, which guards are beaten, what is lit in a dungeon and what hour it is are not.
- **The player never grows but by cards.** The five starter decks against all sixty creatures at their usual life, a simple bot playing both sides (a first look: 17 to 48 games a row, so each figure is rough):

| Strength of the creature | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| A starter deck wins | 77% | 67% | 41% | 26% | 6% |

In the game the creatures of strength 3 to 5 play better than that bot, and so does a person. An even ante means whoever wins less than half the time gets poorer, so the early game has to be kinder and the late game has to be earned.

## What every unit holds to

1. **Cards are the reward.** Whatever the player does well ends in a card, or in a choice of cards.
2. **Whimsical and cute, with character.** No unit is done while its people and creatures are merely there.
3. **Music is something one plays.** Where a system can keep to the beat, it does, and it never punishes a player who can't.
4. **The walk comes first.** Nothing interrupts it that the player didn't walk into, and nothing slows it.
5. **Mouse only.** The right button does what there is to do. No new keys; new screens are buttons in the bar.

Settled, and not to be reopened: steering by the cursor (not compass, joystick or keys); no dash; no hint of what to press in an ambush; no blades in town; hits match what is seen; movement is in the limbs, never a skewed sprite; no text for the oof; no music during a duel; the duel's own card frames with pixel art; the ante drawn at random from both decks; all art and sound made in code.

## The spine (a proposal)

**The Quiet Engine has stopped, and the world is slowly losing its music.** Each of the five colors' keeps has a Keeper who holds that land's song. Win it, and it plays in full wherever the player goes in that land; until then the land plays it with a voice missing. With all five, the doors of the Quiet Engine in the middle of the map open, and the player duels what is inside to start it again.

It uses what is there already: five keeps, five songs made of separate voices, and a keep called the Quiet Engine that nobody can enter. The order is the player's own. A Keeper receives only someone with three **seals** of that land, and each land has three ways to earn one, which gives every kind of place a purpose:

| Seal | From | Tests |
|---|---|---|
| Of the Stones | the land's ring of stones | rhythm (P3) |
| Of the Deep | its dungeon | duels in a row, and wits (P1, P2) |
| Of the Hearth | the thanks of its towns | errands (L4) |

## Wave 0: ground to build on

Everything else leans on these, so they come first. F1, F2 and F3 touch the same files and are done one after another by one agent; F4 and F5 go beside them.

| Unit | What | Done when |
|---|---|---|
| **F1 The world remembers** | Where the player stands, the hour, beaten guards, opened chests, dungeon progress and the part of the map seen, in a new table `WorldState`, saved as they change and at every door. `Sim` gives and takes a plain snapshot. | Closing the page anywhere, a house or a dungeon included, and opening the game again comes back to the same spot. |
| **F2 Room to work** | `sim.ts` (1,570 lines), `diorama.ts`, `App.tsx`, `WorldGame.cs` and `WorldStore.cs` split by subject, with places to register a new kind of site, room, thing, screen, table and endpoint. Nothing behaves differently. | All tests pass untouched, and a dummy site with a room and a screen can be added without editing a shared file. |
| **F3 Deeds** | A ledger on the server of what has happened: who was beaten and with what, places found, cards won and lost, songs, errands. Table `WorldDeed`. Rewards are decided by the server from deeds. | Any later unit can ask "how often" and "for the first time" without a table of its own. |
| **F4 The scales** | The measurement above as a tool in `tools/world`: any deck and life against any creature, played by the bots the game really uses, in about a minute. | It prints the table above with 95% ranges, and a second one for a deck grown over twenty won duels. |
| **F5 The bench** | One Chrome kept open and shared, two pages at a time, with a queue (each new Chrome costs the Windows account a wrong password). Addresses that open any scene: a land, an hour, a room, a duel's end. A one-command set of screenshots. Test games marked as such, and swept up. | Two agents can look at two scenes at once without starting a browser or touching the user's saves. |

## Wave 1: a reason to go

| Unit | What the player gets | Notes | Needs |
|---|---|---|---|
| **L1 Growing** | Starts at 20 life. Each song adds 3 and each seal 1, so a finished game stands at 50 against the giants' 40. | The server adds it up from deeds; `SeatSetup.Life` is there. Check against F4 and move the numbers, not the idea. | F3, F4 |
| **L2 Worth the fight** | A won duel also pays coins by the creature's strength, and beating one of a kind for the first time gives a choice of one card in three from its deck. The ante screen says how strong it is, and offers to buy the player off for coins. | Answers the poorer-by-losing trap without touching the ante. Creatures of strength 1 can be bought off cheaply, a dragon hardly. | F3, F4 |
| **L3 The one that got away** | Whoever won the player's card keeps it and can be found again: seen now and then on the map as a rumor, wearing something to know it by, and playing that card. After a while the card turns up in a shop instead. | The strongest feeling the ante has to offer. At most five at once. | F1, F3 |
| **L4 Errands** | The notice boards and the townsfolk ask for things: bring a parcel without being caught, find a card, beat someone by name, catch a courier alive, walk a lost sheep home. Three thanks from a land's towns earn its seal. | Kinds of errand are code, errands are data; at least 8 kinds and 60 errands. Never more than three at once. | F2, F3 |
| **L5 The journal** | The map fills in as it is walked. A book in the bar holds the seals, songs, errands, creatures met with their decks as far as seen, and cards lost. | One screen with pages, drawn like the binder. | F1, F3 |
| **L6 The Keepers** | Six keeps with a hall each in the stone of its land, a Keeper with a sprite of twice the usual detail, a deck of their own, something to say before and after, and a rule of the house that holds in the duel. | Best of three, no ante; the prize is the song and a rare of choice. The rule of the house needs T2. | L1, P1's rooms |
| **L7 The Engine starts** | The last keep: three duels in one visit, life carried over, then the music comes back all at once, and an ending with a tally of the journey. The world stays open afterwards. | Built last, after everything it draws on. | L6, C3 |
| **L8 A rival** | One mage of the player's age who turns up in towns and on roads, collects as the player does, and gets better as they do. | Their deck is made from what the player beats and sells. Never an ambush; always a choice. | F3, L2 |

## Wave 2: places

| Unit | What the player gets | Notes | Needs |
|---|---|---|---|
| **P1 Dungeons that differ** | Laid out from rooms by chance, the same for one world. Creatures stand in the way; life is carried from duel to duel, there is no ante, and what lies at the end is told at the door. The dragon keeps her own. | A room is a text plan, as now. Leaving early keeps the treasure closed until tomorrow. | F1, F2, L1 |
| **P2 Six kinds of dungeon** | One for each home land, with its own trick, light and two or three new things to strike, light, jump or tiptoe past. | Six agents, one land each, data and art files of their own. | P1 |
| **P3 Rings that sing** | Beat the guard, and the stones play four bars of the land's tune. Play them back: a jump or a slash by each stone, to the beat. It listens for order more than for time, and a second try is slower. | `clock.ts`, `slash.ts` and the scores have all it needs. The seal of the stones. | F2, F3 |
| **P4 Indoors** | Doors lead to different rooms: an inn (sleep till morning or evening, hear a rumor for a coin), a smith, a healer, a baker, a chapel, homes rich and poor. | Four agents, two rooms each, after the pattern of `cottage.ts`. | F2 |
| **P5 Packs** | Booster packs in the shops, by set, torn open on the counter one card at a time. | Only cards with a price. A pack costs a little less than it is worth on average, which a test holds. | F2 |
| **P6 Card night** | Every so many days a shop holds a tournament: eight at the tables, three rounds, an entry fee, no ante, packs for prizes. In the better shops a sealed one: six packs, build a deck, play. | Other tables are settled by F4's figures. The rival enters too. | P5, L8 |
| **P7 Folk on the road** | A peddler, a minstrel who teaches a flourish, pilgrims, someone stuck in a pit. A market by night on the heath. | They are met, not menus. Two agents. | F2 |
| **P8 Night matters** | Some creatures sleep and can be tiptoed past, others come out only then and carry better cards. Lamps, fireflies, shuttered shops, an open inn. | Sleep gives the player a way round a creature that is too strong. | F1, P4 |
| **P9 Weather** | Rain on the islands, fog in the swamp, embers, pollen, snow on the heath: light, sound and a puddle or two. | Looks and sound only. Has a setting, and must cost under a millisecond a frame. | F2 |

## Wave 3: more of everything

All of it is data and art in files of its own, so these can run at any time once F2 is in, as many at once as there are agents.

| Unit | What | Agents |
|---|---|---|
| **C1 Creatures** | The five best known of Homelands, Alliances, Mirage, Visions, Weatherlight and Tempest, as the last six sets were done. | 6 |
| **C2 Their own faces** | Guards, ambushers and couriers of each land as particular as the roamers are, with names. | 3 |
| **C3 Songs** | A dungeon track for each home land, the inn, the Keepers' halls, card night, the Engine and the ending; and each land's song with and without its missing voice. | 3 |
| **C4 Talk** | Townsfolk who know the hour, the weather, the player's deeds and one another. Six hundred lines, thirty trades. | 3 |
| **C5 Landmarks** | Three sights to each land that are seen from afar and found on purpose, each with something small to do there. | 5 |
| **C6 Beginnings** | A second starter deck for each color, and all ten weighed until they are within ten points of each other. The first look has the islands ahead (67%, the rest 41 to 46%, on 31 to 39 games each). | 1 |

## Wave 4: the table

The duel screen is shared with the duel service: here it is only given things from outside, and what the engine needs is added without changing any other game.

| Unit | What | Needs |
|---|---|---|
| **T1 Someone across the table** | The creature itself at its end of the table in pixels, pleased, worried and sulking as the game goes, with a few words now and then; each land's own table to play on. | F2 |
| **T2 Rules of the house** | A duel can begin with a permanent or an emblem in play ("creatures with flying get +1/+0"), shown and explained at the ante. For Keepers and dungeons. | Engine: `Game.Start` puts things into play before the opening hands. Nothing does yet. |
| **T3 Trinkets** | Small charms, one worn at a time: one more look at the opening hand, a Treasure to begin with, seeing the ante before deciding. Found, never sold. | T2 |
| **T4 Opponents weighed** | How strong each strength really plays, measured; the thinking time held under three seconds; early creatures that make a beginner's mistakes on purpose, and not at random. | F4 |

## Wave 5: a thing to hand to a friend

| Unit | What |
|---|---|
| **S1 The first five minutes** | A beginning that teaches walking, jumping, striking, a duel and a shop by what happens and who is met, with no page of text. Can be skipped. |
| **S2 A title** | A title screen with the world going by behind it, names for saved games, and the "New world" choice of a map of one's own. |
| **S3 Light on its feet** | The memory that grows with every reload (240 to 870 MB in seven) found and freed, the first load measured and cut, and the frame time held on a weaker machine. |
| **S4 One thing to run** | The built game served by `MTGWorld.Server` itself and published as a service beside the duel service, with its data kept through an update. Playing from outside the house is for the user to decide. |

## In what order

```
F1 > F2 > F3 ─┬─ L1 L2 L3 L4 L5 ─┬─ L6 ─┬─ L7
F4, F5 ───────┤  T2 > T3         │      └─ S1 S2 S3 S4
              ├─ P1 > P2 ────────┤
              ├─ P3 P4 P5 P7 ────┴─ P6 P8 L8 P9
              └─ C1 ... C6, T1, T4: whenever an agent is free
```

If time runs short, **F1 to F5, L1, L2, L4, L5, L6, P1, P3 and L7** make a game with a beginning, a middle and an end. The rest makes it a fuller one.

## How the team works

- **One conductor, five or six agents at once.** The conductor writes each brief, merges, builds, looks at it in the browser and pushes. Agents don't commit to `overworld`, start servers or browsers of their own, or start agents.
- **A brief** names the unit, the files that are its own, what to read first, what "done" means here, and the standing rules (this file's and `AGENTS.md`'s). Work that adds files shares a worktree; work that changes shared files gets one of its own.
- **Builds and suites wait their turn.** One `dotnet` build at a time, and one MTGWorld.Server only: a second would take up the first one's duels.
- **Nothing is merged untested or unseen.** Rules get a test in node or in MTGWorld.Tests. Anything drawn is looked at in a screenshot by whoever drew it and by the conductor. Anything heard is measured, and said to be unheard.
- **Every wave ends playable**, merged with master, pushed and served, with a short note of what to try.
- **What is a matter of taste** is built in its smallest form, with a switch in the Developer settings where it might be unwelcome, and listed for the user and not polished further until they have tried it.
- **Between waves**, two agents who built none of it play the game through the bench and write down what is dull, unclear or broken. The worst of it is mended before the next wave starts.

## For the user to decide

Work goes ahead on the default unless told otherwise.

| Question | Default |
|---|---|
| Is the Quiet Engine the story? | Yes. Without it, the Keepers and seals still work, and only L7 and the missing voices change. |
| Is there a clock, as in Shandalar, where the enemy takes towns while one dawdles? | No. It is a world to wander in. |
| Can a lost card be won back? | Yes (L3). |
| Does the map begin blank, and fill in as it is walked (L5)? | Yes, but for the land one starts in. A Developer setting shows it all. |
| May the player buy their way out of a duel? | Yes, for creatures; never from a Keeper or an ambush. |
| Do dungeons and Keepers leave out the ante? | Yes, as life or the way in is at stake there. Everything on the open road keeps it. |

## Not now

Playing by keyboard or gamepad, duels between friends, Commander, a second continent, and duels for coins alone.

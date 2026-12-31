# Overworld

A Shandalar-style RPG with real Magic duels. One begins weak, beats ever stranger creatures for the cards in their decks, builds better decks of them, and with those beats the guardians who hold the passes between the lands. Each guardian that falls brings the next set out, in the order they were printed from Alpha on, and with it new creatures, packs, drafts and pages of the album to fill. In between there are towns with a card shop each, unlike any other, dungeons, bounties, eight-player drafts, a map that changes hands, nights with robbers in them, and a good many things that are there only because they are nice. What comes next is in `ROADMAP.md`.

It is drawn as an HD-2D diorama: pixel-art sprites standing in a lit 3D scene (three.js). Two other styles were tried, a 2D pixel isometric and a low-poly isometric; they are in git at `9c966b87`.

## Run

```
cd MTGWorld.Client
npm install
npm run dev      # http://localhost:5391
npm test

cd ..
dotnet run --project MTGWorld.Server      # http://localhost:5392, for the cards and the duels
```

The world can be walked without its server, but then there are no cards in it and no duels: whoever catches the player just goes. The deck builder and the duel's screen are the duel client's, read from `../MTGDuel.Client/src`. `?play&color=0..4&seed=N` skips the menu (colors are in the order white, blue, black, red, green), and `?game=N` goes straight into the saved game of that number: a test or a script opens its own games so, and never by their place in the list, which changes as others play.

The game is played with the mouse. Walking by keyboard or gamepad was taken out on purpose, to get the mouse right first; it is to come back.

| | |
|---|---|
| Walk | Hold the left button to lead the player by the cursor: slower near it, and not at all under it. Or click a spot to walk there, jumping what lies in the way; a click on a place or a guard enters or challenges it |
| Attack; enter or challenge what one stands before | Right button (or Shift). A mob within reach is struck first. For as long as the blow lasts, 0.4 seconds, the cursor turns the slash and not the walk: the player runs on as they were and can strike to any side, behind included (`SLASH` in `sim.ts`) |
| In town: talk, look, open | Right button, which holds out a hand there, as no blades are drawn in town. It does what there is to do with whoever or whatever is in front of the player; a click with the left button goes to them and does it |
| Jump | Space, or the mouse's forward button. It also calls off a walk to a clicked spot: the player comes down where the jump takes them and stays |

F only strikes and E only enters. The wheel zooms, V changes the camera, M opens the map, H hides the help and Esc goes to the menu. There was a dash, at `9d080b00`; it was one thing too many to keep up with.

## The title and the first minutes

- **Menu** (`src/ui/menu`): `Menu.tsx` is the page, `Title.tsx` the picture behind it. The five pictures (`public/title/<color>.jpg`, 1920 by 1080, the color's castle with nobody in view) cross-fade with the color; a small canvas over them draws the hero, a creature and what drifts in the air (`SCENES`), so the world needn't run. With games to go on with, those are the box at the left and a new game that at the right; without any there is only the new game, at the left. The music is that of the picked color's land (`sound/title.ts`, fetched after the page stands, one `Player` for each color picked, fading over). A browser lets nothing be heard before the first click or key. If the castles come to look different, take the pictures again.
- **What the player looks like**: one of four for each color, a noble calling and a base one, each as a man and as a woman (`src/art/heroes/`, a file to a color): Paladin and Inquisitor, Archmage and Mesmer, Gravewarden and Vampire, Dragonguard and Reaver, Warden and Hexer. `Figure` is 0 noble man, 1 noble woman, 2 base man, 3 base woman; old games keep 0 and 1. It is kept with the game (`WorldPlayer.Figure`, `POST /players/{id}/figure`) and is the `variant` of `sim.player`; whoever paints the hero passes it on, `paintArm` included. It is chosen on the menu and on the Company screen by the same row of four (`ui/small/Looks.tsx`), and changes nothing but looks. Each has a weapon of its own.
- **Saved games** have a name, a place, how many sets are out and the time played (`MTGWorld.Server/Saves/SavesModule.cs`, table `WorldSave`): `GET /api/world/games`, `POST /api/world/players/{id}/save` with `{ name?, place?, more? }`. The widget `timekeeper` sends place and seconds every half minute while there is a hand on the mouse. Reading the list changes no game, not even one from before cards were things of their own.
- **Maps**: `src/world/map/seeds.ts` has the known map (7) and `anotherMap(chance, not)`, which chooses among 1 to 290 without those that fail `tests/worlds.ts`. When the making of the map changes, run `tools/seeds.ts` again and mend `SPOILT`. `?seed=` still works.
- **The first minutes** (`src/world/systems/first.ts`): a new game begins of an evening in the house of the player's parents. The father comes in from work, and on the screen `family` (`ui/first/Family.tsx`, words in `world/first/family.ts`) both tell of the craze and of the creatures outside, and hand over the deck, the loose cards and the piece of equipment the player begins with, a family heirloom. There are no coins. In the morning, still of the first day (that evening doesn't count, or the lands would be in trouble before the player is out), Fennel, a child of the first town and of a rich family, is stuck in brambles by the house. Cut free, Fennel promises 200 coins for beating a pompous cousin, Peregrine, and leads the way there. Nobody gets out of that duel: whoever takes too long, strays, or goes in anywhere is caught up with. Then Fennel pays, says where the card shop is and what brings the next set, and is in that shop from then on (door 0 of the first town, screen `swap`).
- `firstOf(sim)` has `stage` (`home`, `stuck`, `free`, `way`, `duel`, `after`, `over`, or null in a game without it), `fennel`, `cousin`, `brambles`, `heard(sim)` for when the parents have had their say, `went({ won })` for how the duel went, which the widget `hearsay` passes on from `parts.first`, and `end(sim)` to be through with it all.
- **What is said can be clicked away**: anywhere on the screen during a talk (`System.talking` and `hear`; the bubble has a small arrow then), and else on the bubble itself, upon which somebody in town who has more to say goes on. Nobody has to wait for a line, and those who don't click have it go on by itself.
- **The house** stands in every game, old ones too: `raiseHome` (`world/map/home.ts`) puts it 16 to 40 tiles from the first town, off the roads, after everything else has its place, and it is always on the map. Within (`world/rooms/home.ts`, looks in `art/pieces/hovel.ts`) the mother is always there, the father from six in the evening until five. The player's own bed there costs nothing (screen `ownbed`).
- A game has them only if it was begun with `FRESH` (cast.ts) as its saved world, which `App.tsx` does; older games and `?play` have none of it. Roaming creatures within 26 tiles are held back until it is over.
- **The cousin's** deck and what is paid are in `MTGWorld.Server/First/Cousin.cs` (`POST /players/{id}/cousin/duel`, `parts.first`): 200 coins for winning and 100 for anything else, in the same work as the duel is settled, and only once. Between bots the starters win 72% of their games against it, from 62% to 80% by color (200 games).

## Cards

A new game begins with a set deck of forty Alpha and Beta cards in the player's color, no coins, and fourteen cards by chance: eight common, four uncommon and two rare. What a player has is kept by `MTGWorld.Server`, in the tables of the Magic database whose names begin with `World`, which it makes when they are missing. It is a server of its own because a second duel server would take up the matches of the first.

**What a card is worth** is worked out by `tools/world/card_values.py --write` (table `WorldCardValue`). The measure is play: how large a share of the decks in the deck library had the card in its best years, format by format. A card with too little play to go by is judged by what it says, from what cards like it came to. The price climbs steeply with strength: the middle common costs 8, a rare 19, Serra Angel 40, Lightning Bolt 260, Black Lotus 1,950. Rarity is the lowest a card was ordinarily printed at. Run it again when the library has grown much.

**Shops.** Every town's first door is a card shop, of one of three grades (`shopGrades` in `src/world/shop.ts`, `Grades` in `MTGWorld.Server/Market.cs`). What each looks like and does besides selling cards is under Stores. Near where the player begins they are corner shops, with fifteen cards and hardly a rare. The best are far off, and keep their case shut until the player's own cards are worth 1,500. A shop gives half of what it asks, and changes its stock after twenty minutes. Basic lands are free.

**Finding cards.** A caught courier drops one, one house in each town has one in its chest, and a dragon's hoard has a mythic. A chest is good once in a game.

**On screen** (`src/cards`): `PixelCard` is the duel's own card, border, text and all, as one sees it in one's hand there (`Card` and `card.css` in `MTGDuel.Client/src/duel/components`), but with its art from `assets/pixel`; `ShopScreen` is the counter; `Decks` is the duel client's deck builder with the player's cards in it ("Only my cards" can be unticked, to plan). Settings has a button for 500 coins, for trying things out.

**Ante.** Every duel is for a card out of each deck, drawn at random by the server when the two meet (`WorldGame.Stakes`): each copy is as likely as the next, but basic lands are left out, as they are free. It is written down in `WorldAnte`, and `WorldStore.Settle` gives the loser's card to the winner, once.

**Duels.** Whoever catches the player, or is challenged, lays down the ante and plays (`Ante` in `Finds.tsx`, then `Table.tsx`, which is the duel client's `DuelView`). `Duels.cs` runs them on the duel server's own matches and hub, inside this server. The mob plays the deck of its name, starts at the life `Balance.cs` gives it, and plays as well as it is strong: strengths 1 and 2 go by rule of thumb, 3 to 5 think ahead, each further than the last. They don't see the player's hand or deck, but guess among the decks of this world.

- The card changes hands as the match ends, on the server, whatever the player's screen does. Conceding loses. A draw is played again once; if nobody wins that either, both keep their cards.
- A mob that loses is no more. One that wins makes off with the card, and a guard stays at its door. The player is let be for a moment either way.
- A deck that has lost a card is made up to forty with its commonest basic land until the player sees to it (at the ante, or as the ending proposes: The deck and the ante, below), so there is always something to play with (`WorldGame.Carried`). Without any deck there is no duel.
- A duel is never lost by closing the page or by the server going down: it is kept, and opening that game from the menu goes back to the table, or to the ante if the player hadn't sat down yet.
- Its matches and logs are in `%LOCALAPPDATA%/MTGDuel/world`. Never point this server at the duel server's own folders: a server takes up every match it finds there.
- During a duel the world isn't drawn and there is no music; it comes back as the player gets up.
- The screen is the duel client's own (`@duel`), settings and all, so what changes there shows here with the next publish. What a new button asks of the duel hub has to be offered to visitors in `SeatGuard` too, which a test holds it to.

**Who asks for a duel** is named by its key (`Challenge.Key`), and a module says who is behind one (`IWorldModule.Meet`), what they stake and what the player risks (`Stake`, `Risk`) and with how much life the player sits down (`Carried`). `IWorldModule.Over` is called as a match ends, before anything is settled, whichever way the player leaves.

**Duels that begin otherwise.** `Game.Start` takes for each player a `HeadStart` (basic lands of their own library in play, one of each type first; cards more in hand, after a mulligan too; permanents that aren't from the deck) and `HouseRule`s for both. All of it was there before the game began: nothing triggers and no creature has just come, though what enters with counters has them. A rule of the house is an emblem named as its card, which nothing removes: one for both, or one each where the card says "you" (Castle). By name they are `SeatSetup.Ahead` (`SeatAhead`) and `MatchSetup.House`; they are in the log's header, so games replay and go on after a restart, and hold for every game of a best of three.

**The numbers of a duel** are all in `MTGWorld.Server/Balance.cs`: on the road the player has 8 life and one more for each link with a town (`Duels.Links`, at most 5), a creature 4 and a quarter of its body's, and both have two lands in play. `Challenge.Kind` is `road`, `guardian` (20 life, no lands, and whatever `More` life, `Ahead` and `House` are given it) or `night`. `DuelView.You`, `.Them` (life, lands, cards, inPlay) and `.house` tell the ante screen.

**The scales** (`tools/world/scales`, not in the solution) play the starters, or a deck given as text, against every creature by those rules and tell how often they win and how long it takes: `dotnet run -c Release --project tools/world/scales -- --threads 12`. Name creatures to weigh their decks against all; `--try 8,4,4,2` tries other numbers; `--real` uses the bots of the game; `--think` measures how long they think. `--castle` weighs a whole castle and `--gear` each piece of equipment. The head of `Program.cs` has it all.

**The calendar** (`MTGWorld.Server/Calendar`) is the thirty sets with their cards by the rarity they had in each, from `sets.json`, which `tools/world/sets.py` writes from the bulk file. Alpha stands for Beta and Unlimited too; basic lands are in no set and always out. `Calendar` is the game's `ICalendar`.

**Packs** are 11 commons, 3 uncommons, 1 rare; those of Arabian Nights, Antiquities, The Dark and Fallen Empires are eights, 6 commons and 2 from the uncommon sheet, of which three in ten are rares. One card in 40 is a foil. Cards from 400 coins on turn up one sixth as often as their neighbors, as in the shops. What a pack costs is under What things pay.

**The draft** (`MTGWorld.Server/Draft`): eight at the table, three packs of fifteen, left, right, left; small sets are drafted after their big one (Tempest, Tempest, Stronghold), the eights filled up from Alpha or Legends. The seven are townsfolk with a color and a temper. They judge cards by what is printed on them (`Ratings`), not by the market, but nobody passes a Black Lotus. Then a deck of forty, three rounds of single elimination in which everyone plays on for a place, twenty life, no ante. The others' games are played out by rule of thumb on three low-priority threads. The whole draft is one json row (`WorldDraft`), saved after every pick. What it costs is under What things pay.

### Packs and drafts

- **Packs** (`src/ui/packs`, `src/draft`, server `Calendar/Pack.cs` and `Draft/`): screen `packs` holds those one has, unopened (its button is there while there are any); `packrack` with `{ shop }` is the rack in a card shop. A store of another kind puts `<PackShelf packs={some of hall.packs().offers} onPacks onLoose noise />` in its own screen, and `<Opening>` tears one open. Whoever gives a pack as a reward calls `DraftStore.AddPacks(w, player, set, count, source)`; the player opens it when they like. The wrappers are drawn in `src/draft/wrapper.ts`, a line of `PACKS` for each set: a new set needs one.
- **Drafts** (`src/ui/draft`, server `Draft/`): the poster by the door of a town's card shop (`src/world/systems/drafting.ts`) opens screen `draft` with `{ town, id, day }`; without them it is the draft one is in. The server keeps everything at every pick, and a game left in the middle of a draft opens at its table (`atOnce` in `ui/screens/screen.ts`, which any screen may use). Two ways: buy the packs (all cards kept, and prizes of packs only, shared out 8-4 or 4-3-2-2 as one picks: `Prize.Splits`) or play with the shop's (60 to 120 coins; three cards kept, free up to a worth that goes by place, the rest paid). `DraftHallTests` and `DraftTests` hold that neither can be done for the money without winning: run them after touching fees, prizes or card values.
- The seven are drawn from 22 townsfolk in `src/draft/cast.ts`, with what they say as cards come round, before a match and after it. The names are the server's (`Draft/Drafts.cs`), and a test holds the two lists together.
- `game.noise(name, force)` makes a noise of the page's own out of `sound/noises`.

### Cards as things

- **Wear.** `PixelCard` takes `copy=` (anything with `id, wear, sleeve?, flaw?`) and draws over the card its wear, the marks others left on it, what is wrong with its picture, and its sleeve (`cards/copies/`: `Worn.tsx`, `wear.ts`, `flaws.ts`). Pass it wherever a certain copy is shown. **Every duel wears every card of the deck it was played with**, by a point without a sleeve and seldom in one (.2, .05 or .01 of the time, by kind), so that a mint card is lightly played after fifteen duels and can't be shuffled unsleeved after fifty. Worth by grade is in `Condition.cs`: 1, .86, .66, .46, .29, .16 of the price, and a dear card falls faster.
- **Swag.** Painted in `art/swag`, priced in `Things/Swag.cs`; a test holds the two to each other. `Things.Give(w, player, key)` gives a piece and `Things.Prize(w, player, from)` one by chance from "guardian", "draft", "set", "night" or "bounty"; the page shows by itself that it came. A deed of kind `guardian` with the guardian's key as its subject gives what `Swag.Theirs` has for them. `<Stall shop onSays onTraded onClose/>` is the shelf by any shop's till. The Table screen (`ui/swag/Swag.tsx`) lays the player's side.
- **The duel screen** is dressed by `pictures.dress` and `pictures.over` (MTGDuel.Client `duel/cards.ts`), which `ui/swag/seated.ts` sets while a duel is on. Left unset, the ordinary duel page is as it was.
- **Tempers.** `Things/Tempers.cs` lists the salty and the sharp-eyed by their deck. A drop or an eye hangs over them in the world and stands on the ante (`<Temper of={deck} said/>`). A salty one may mark an unsleeved card after a duel; a sleeve takes it instead. It is meant to be rare (the user's wish, 2026-12-30): fourteen creatures, one lost duel in five and one won in twenty.
- **Fakes.** `new NewCopy(..., Fake: true, Flaw: Fakes.Make(chance, craft))`, with craft 0 to 2, and `Fakes.Asks(price, flaw)` for what a cellar asks. The page is only told the flaw (`Copy.flaw`), never that it is a fake. Only the sharp-eyed notice (.2, .1, .04 a duel, by craft), and only once a card of that name has been seen on the table; then the Judge (`ui/judge/`) comes, the duel and the card are lost and there is a fine.
- **The smithy** is behind a town's fifth door (`world/rooms/smithy.ts`), with a bench where cards are pressed flat or made (`ui/swag/Bench.tsx`).
- **Swag** (`src/art/swag/`): 20 playmats, 16 card backs, 14 sleeves, 10 deck boxes and 12 dice, all painted in code. `SWAG[kind]` lists them with key, name, price, where they're got (`from`) and a blurb; `paintSwag(kind, key)` gives the picture as `Pixels` (then `.canvas()`), painted once and kept. Sizes are in `SIZES`. A sleeve is painted as it looks from behind; `openSleeve(p)` cuts the window for its front, eight pixels in on every side, for a card of a back's size. The middle of a mat stays quiet, which `tests/swag.test.ts` measures at six places for a card.

### The book

- **The book** (`src/ui/book`, screen `book`; server `MTGWorld.Server/Books`) is what the player keeps cards and memories in. `sim.wants.push({ kind: 'open', screen: 'book', with: { part: 'cards' | 'creatures' | 'records', to } })` opens it, `to` being a set's key or a creature's name. A stand (`bookstand` in `src/art/pieces`) opens it in every shop.
- **The album**: which cards a set has, in what order and on which pages, and what there is for them, is said by the server alone (`Album.cs`: page = 4, 10 or 30 coins a card by rarity; all commons, uncommons or rares = packs and a foil; a set = 5 coins a card and a foil of its dearest). A pocket is filled only by a copy of that very set. `POST .../books/prize {key}` pays a prize once (table WorldPrize, `parts.books.prizes`, deed `prize`, copies with how `prize`). A fake lies in its pocket like any card, but the prize is refused.
- **The field guide**: when a duel ends, what was seen of the foe's deck is read from the match's last view and log into WorldSeen (`BooksModule.Seen`); not for a duel nobody won. A creature counts as met when the foe's name has its name in it; someone else playing its deck only adds to what was seen of the deck.
- **The records** come from the deeds (`duel`, `draft`, `bounty`, `prize`) and from WorldTrade for coins: whoever pays or takes coins must call `w.Note(player, kind, null, null, 0, coins)`, or they aren't counted. Distance (a tile is a yard), jumps, falls and towns are counted by the system `travels` (`travelsOf(sim).count`), saved with the world.
- **The naturalist's notes** (`src/books/notes.ts`, `NOTES` by a creature's name) and **the Daily Mulligan** (`src/world/mulligan/pages.ts`) are only words. A story has the happening it is for (`when`), the least its numbers must be (`needs`), and for a guardian's whether it is told of one at a pass or in a keep (`home`). `BLANKS` says which blanks each happening must fill; `{player}` and `{town}` may stand anywhere in the paper. The letters and the chess corner follow on from week to week and are printed in order; so do some of the small ads. A new creature needs a note, and a new happening four stories: `tests/mulligan.test.ts` asks for both, and for lengths.

### Collecting

- **How many of it one has.** `PixelCard` takes `offered` (the set the card is from, or true if nobody says), and then `cards/Owned.tsx` puts a box beside the one with the card's condition: the number the player has. With none it is a green "0", green too if they have it only from another set, and with a gold star if it is the one wished for. Whoever puts a card up for the taking anywhere says `offered`. `but` is a copy that has only just come and isn't counted, `had` the player as they were before. What is missing is decided in `cards/lacks.ts` (`need`, `owned`), which has no page in it.
- **How full a set is** the server counts (`Collecting/Collected.cs`, in `player.parts.books.sets`): its different cards and those one has by rarity, and how near one is to four of each. `src/books/complete.ts` reads it. The widget `ui/widgets/collecting.tsx` shows the latest set over the map, with a bar for each rarity and one for the way to the next set; it opens the album there. The album has percentages in its contents and on each set's title page, there also a tile for every card (full in its rarity's color, or empty), a faint print of the picture in an empty pocket, and "what is missing" by rarity and by set.
- **A card that was missing is cheered** (`cards/Cheer.tsx`): scraps of paper, more of them for a rare, and how much fuller its set is now, with a word at each quarter. It is there when a card is found (`Arrival`), won (`Ending`) and turned over out of a pack (`Opening`).
- **The newest chest goes first.** Cards that come to the player wait for one another, but what was in a chest takes the place at once of what is still to be shown of the chests before it (`aside` in `cards/arriving.ts`). All the cards of one chest are shown.
- **What turns up by chance leans to what is missing** (`Collecting/Strays.cs`), as nobody plays bad cards and so nobody stakes them. Half of what is in chests, couriers' bags, broken barrels, the water, the dark and rings of stones is a card with an empty pocket, three fifths of those of the latest set, and of four such the one that the fewest creatures' decks have. None is worth more than `Dearest` for its rarity, so that finds are worth no more than they were; a test measures it. A chest of the best sort is not touched by this, and neither is what a creature stakes. Besides, one in five beaten on the road has such a card in its pocket (`PocketModule`, shown at the end of the duel).
- **One wish.** `MTGWorld.Server/Books/Wish.cs`: `POST /wish {name, set, day}` pins a missing card, no name takes the pin out, and any copy of that set that comes takes it out by itself (deed `wished`). From the next day on one town in four has it on the shelf for its usual price, three days at a time (the precious a sixth as often); one shiny creature and one torn map in three have it. `world/systems/wish.ts` holds what is talked about: the crier, the paper's small ads, a keeper's gossip.
- **Going round again.** `Album.Rounds`: once a page's first prize is had it may be filled with clean, won or shining copies (keys `clean/alpha/3`, `won/…`, `foil/…`, and `/all` for a whole set after `set/alpha`). A new round is a line there, a word in `Counts`, and in the client a line in `does` (books/album.ts) and `AGAIN` (ui/book/Cards.tsx).
- **Pressing.** `POST /books/press {name, set}`: eight real copies of one set become one mint foil. A foil is worth two, so nobody does it for money.
- **The next set comes out once there has been enough of a stir** (`Collecting/Stir.cs`): 100, counted since the latest came out. A guardian beaten is 50, a draft of the latest set won 40 (of an older one 20), a whole set collected 30, a castle or dungeon 12, a new creature of the latest set 8 (of an older one 3), a tenth of the latest set's cards 6, a bounty 5, a full page of an older set 2. Each has a most for one set, so that no one thing but guardians is enough by itself. Up to 30 of what is too much goes over to the next. Each set that comes out brings a pack of it. The album's contents say what has counted and what would.
- **The records** begin with the collection; `Guide.Hoard` counts cards by the way they came (deed `card`, `how`). A new `how` wants a word in `came` (cards/Copies.tsx) and in `WAYS` (ui/book/Records.tsx).
- **The doubtful tray** shows the very copy: its flaw is drawn when it is laid out. Dearer than 120 nothing lies there, so a good eye is no living.
- **The right button** does what the prompt says unless something is after the player (`pressed`, sim/blow.ts), and creatures that only stroll keep off toys, sights, stones and signs (`giveRoom`, sim/pursuit.ts).
- **Nothing that has to be struck is only looked at by that button** (the user's wish, 2026-12-30: whoever has both on one button would be stuck). A thing on which only a blow is any use strikes itself in its `act`, and its prompt says so ("Strike the brazier", "Knock on the door"). `tests/deep.test.ts` tries every thing in every dungeon and keep: what a blow changes, the button has to change as well. The sleeping doors of the green cellars are told apart by their wood: a yawner is a birch, one to be knocked up is dark with a brass knocker, and one that listens is red with ears.

### Who sits across (`src/foe`)

- `DuelView` (MTGDuel.Client) has an optional `beside`, drawn inside the duel's own context after everything else; the duel service doesn't use it. `Table.tsx` puts `<Across name life yours />` there, `life` and `yours` being what each began with. Where the table's own component is made to take other duels (drafts, open tables), pass the opponent's name as the duel shows it.
- `Across` looks at the cards' places and stands only where there is room: on the opponent's half, under every card, untouchable; smaller where it is crowded, gone where there is none. Words want room too, or aren't said.
- `mood.ts` turns the seat's view into a `Glimpse`: life, permanents, attackers, the stack, whose turn, who is waited for. Nothing else reaches the figure, and `tests/across.test.ts` holds it to that: with another hand it looks the same.
- `act.ts` is what it does when, on a clock of its own. A tick is a few hundredths of a millisecond, sixteen a second, and none while the page is hidden.
- A new look needs a temper in `KINDS` (`words.ts`), and may have words of its own in `OWN` (up to 40 characters). Guardians are mute here: their words are said before and after.
- Its face is that of whoever the player last met (`across()` in the systems, first in the list). A duel with someone who isn't met in the world says who it is with first: `seat({ name, look, region, variant })` from `foe/sitters.ts`. Otherwise it goes by the name: a guardian, a creature, one by the way, or else some villager.

### By the way (guards, ambushers, couriers)

- `src/world/waylayers.ts` names them, one guard and one ambusher to a land; pictures in `art/beasts/waylayers.ts`, words in `foe/words.ts`, decks in `MTGWorld.Server/Waylayers.cs` by the same names, which a test holds together.
- A deck is forty cards of Alpha and a list of swaps, each from a set on: `(Tempest, "3 Mogg Fanatic for 3 Mons's Goblin Raiders")`. `At(released)` is the deck of the day; a test checks every stage for its size, and that every card is out and has a price.
- `Duels.Begin` knows them by the challenge's `Rival`, and gives them their name and deck whatever the page says. `own`, its third parameter, is for anyone else with a deck of their own (guardians, bosses).
- One courier in sixteen (`SORE`) asks for a game once it is caught: `foe/rematch.ts`, and the screen `rematch`.
- `MatchSetup.Among` (MTGDuel.Server) says among which format's decks a bot looks for its opponent's when its own is pasted. `Duels.Begin` always passes the world's.

### How long they think

- `["seconds"]` of a searching bot (`SearchOptions.Seconds`): so much in one turn, all decisions together, each at most half of what is left. A rollout that runs on past that is given up, and with nothing left it plays by its rules of thumb. 0, the usual, changes nothing for the duel service or for matches between bots. The world's have 1.5 (`Duels.Player`).
- `tools/world/scales -- --think` runs at normal priority, tells the longest turns and how often the creature beats a simple player; `--quick 0` is without the limit, `--quick 1` with another. `--waylayers 0` weighs those by the way with the decks of that many sets past Alpha, and `--real --each 4` gives each bot four threads.
- Measured (a simple player, 8 threads, one game at a time), without the limit and then with 1.5 s: strength 3 wins 62% and 62%, 4 wins 74% and 73%, 5 wins 76% and 75%. Its own turns over two seconds: 70 of 2572, the longest 26 s; then none of 4206, the longest 1.8 s.

### The duel's screen in the game

- **What the duel client says** (both for the ordinary service and the game): `Prompts.PriorityText`/`Moment` say where the turn has got to in plain words, never a step's name. An X that is paid in mana begins at the most there is mana for (`Prompts.MostMana`) and has a Cancel (`ChooseNumber.Cancelable`, `PromptView.Cancelable`); Enter and the right button take the number shown. "No attack" and "No blocks" aren't lit.
- **Refused blocks**: `PromptView.Refusals` (`BlockRefusal(Blocker, Attacker?, Why)`, made by `BlockWording`) says for each block that isn't offered why it can't be. The client shows it when such a creature is clicked (`ui.refused`). A new rule about blocking needs a line in `BlockWording.Why`; without one the card that says so is named.
- **The end of a duel in the game**: `DuelView` has a prop `ending?: (look) => ReactNode` in place of its own panel; the game gives `cards/Ending.tsx` (words in `cards/ending.ts`). It settles the duel as it opens (`POST duels/{id}/leave`, which answers the same when asked again), and the rest of the game hears of it only when the player gets up, so that widgets don't tell their news behind the table. `Table`'s `onOver(told)` says whether the ante has been told of; what a sore one did is told there and then not again (`told` in ui/widgets/things.tsx). Drafts keep the duel client's own panel. A guardian who wins says one of `lines.win` there.
- **The table is of wood** in the game (`cards.css`, `.at-table .duel .battlefield`), under the same brightness setting as everything on it; mats (`pictures.dress`) lie on it.
- **Cards**: the text ends short of the power and toughness (`.over-pt`); on a tapped card those and the damage stand upright (`.card-slot.tapped`). The mark of a copy's condition lies at the foot of its picture, by the card's width, so nothing needs to place it any more. `wear.ts` rubs the edges softly from the corners inwards.
- **Bots**: `Restraint` judges any filter that names permanents (subtypes, lists of kinds, enchant anything) before a harmful spell is cast, and doesn't count what has protection from it.
- **Engine** (`MTGEngine.Core`), all of it additive: `ChooseNumber.Cancelable` and `Game.AskForX` (backing out of an X, by the way there already was for targets), and `Game.AffordableCount` (a spell that costs more for each target beyond the first, alone with its one kind of target, offers no more of them than can be paid for).

### Paying to walk away, chests, and what a duel brought

- **Buying off a duel** (`MTGWorld.Server/PayOff.cs`, `POST /players/{id}/duels/{duel}/payoff`, `Duel.payOff` in the client, the second button of `Ante`). Whoever is met on the road can be paid instead of played: no duel, both keep their cards, the match is thrown away, a deed `payoff`. It costs 16, 24, 36, 50 or 72 coins by strength, and half of that more for each one bought off in the last ten minutes (a day of the game's, by the server's clock), so two in a day cost more than two won duels pay. Not for guardians, a dungeon's creatures, anyone with a key (bounties, the hall, shiny ones, double or nothing) or the little ones. The price goes by when the duel was asked for, so it is what the player was told.
- **Chests** open once and stay open, whichever kind. The card rises, flies to the player (`FLIGHT` in `sim/places.ts`), and only then is told of. From then on the chest says it is empty. If the server doesn't answer, the chest is shut again with the card still in it (`unopen`). `foundCard` in `cards/found.ts` has the words. A chest without a card says "There is no card in this chest, only ...": a new one must too.
- **The end of a duel** (`cards/Ending.tsx`) tells everything that came of it: the one card that changed hands, large, the coins, a bounty that is done, and the pick of three for a first win, which has to be made there and then: until it is, there is no button to leave by. Only a pick that couldn't be made (the page was closed, or the server didn't answer) opens over the world by itself, before anything else (`picksOf`, `due` in `ui/Play.tsx`), and there is no way round it either. Double or nothing waits as a button at the edge. The world is back in the same moment, as the outcome is known already (`Told` in `Table.tsx`).
- **One of three** is `ui/bounties/Three.tsx`, for creatures and guardians: a click chooses, a second click or the button takes, and the server is asked behind it (`takePick`). It has no way to put the pick off.
- **Signs over creatures** (`art/tempers.ts`) always have their word beside them; the first of each a player comes near is explained by a note at the edge (`ui/widgets/tempers.tsx`), and before every duel. In the duel, the counts beside a player's name are words (Library, Hand, Graveyard, Exile) with a sentence on hover (`Rail.tsx` in MTGDuel.Client).

### Helps at the table

**Helps at the table** (`MatchSetup.PartOf`, `Match.cs`; `MTGWorld.Server/Aids.cs`; `src/ui/aids/`). A match that is part of a larger game offers what a duel on its own doesn't, and the duel service is as it was. The page reads it from `MatchStatus.aids`, and all of it hangs on that.

- **Undo** (Ctrl+Z, or ↶ under the log) takes back the player's last step and whatever was done in answer. One step: after it there is none until the player has done something new (`PromptView.undo`). It works like the duel screen's own: the same seed is played again and the answers given again, so a card that was drawn is drawn again, and what the player has seen they keep in mind. Tapping a land and untapping it is no step.
- **Auto-play**, a bar of its own over the duel's footer (`duel/components/AutoPlay.tsx` in MTGDuel.Client), has a bot of the opponent's sort sit in the player's seat until it is clicked again. It is shown what the player is shown, never the other hand or a library. It gets up when the player leaves the table or loads the page again. Its slider says how long each move of either side is shown (`duel/autospeed.ts`, kept by the browser; `Match.SetAutoplayPause`), from 3 seconds down to none. At the right end nothing is waited for but the bots' own thinking: a duel of twelve turns with a creature of strength 4 took 5 seconds, against 28 with the usual 0.7 seconds a move. The bots play as well at any speed.
- **Reports.** The bug button at the table (F8, Ctrl+B), "Report a bug" in the bar at the top of the world and in towns, and in the menu. Each is a new file in `%LocalAppData%/MTGDuel/reports` with `"game": "overworld"`: from a duel with its log, and always with place, coordinates, seed, day, who is near and the page's last 20 errors (`ui/aids/where.ts`, `errors.ts`). There is a fourth kind, "The world". Set `Duel__ReportsFolder` to keep a test's reports apart.
- **Debug mode** (one switch in the Settings, kept by each browser, for everyone who plays): it brings the buttons below with it, offers no mobs, going anywhere by a click on the map, any set as the latest, 500 coins and a time of day that stands still, and lets the duel's ⚙ menu reveal all hidden cards. Switched off, it takes all of that away again. "Win and Lose buttons in duels" end the game as a concession does, so ante, pay and the world's answer follow. "Skip button for duels", on the ante screen and at the table, throws the match away: nothing won, lost or written down. Whoever roamed is gone, and whoever blocks the way in a dungeon; guards, guardians and bosses stay where they stood. A system that has to know implements `skipped`.

### The deck and the ante, and any set by hand

- **The latest set, by hand** (debug mode, `src/ui/aids/Latest.tsx`, `POST /players/{id}/released {set}`, `Work.Turn`, `turn` in `ui/guardian/Herald.tsx`, `Sim.putAt`). A list in the Settings puts the calendar at any set, forward or back, without a reload. It is no release: it gives nothing, and it writes the deed `turned` (`from`, `set`), not `release`. The way to the next set begins anew. Everybody who roams is rolled again, as if the set had been out for a week. Nobody of a set that isn't out is left among them, and forward there is one banner. Cards the player has stay theirs. A module that stores something made of what is out clears it on `turned` in its `With` (bounty boards, collectors, traders, the night market, a store's glass case, dungeon prizes, the wish, the own shop's rush). A system that remembers `sim.released` has to stand its going down (`voices`, `bounties`).
- **The deck at the ante.** When the deck is short of forty, "Edit deck" on the ante opens the deck builder over it (`cards/EditDeck.tsx`). On the way back `POST /players/{id}/duels/{duel}/refit` (`Duels.Refit`) makes the match anew from its own `MatchSetup` with the deck as it is now: foe, stakes, life, gear, rolls and the number of the ante stay, `Duel.match` is another. It can be done until the player sits down, which `SeatGuard` writes down as `Staked.Sat` on the first `JoinSeat`.
- The card staked can't leave the deck. `WorldStore.Stays` refuses a save, a carry or a deletion that would take the last one out of the deck carried; the deck builder keeps it by `BuilderGame.fixed` and `hold` (`MTGDuel.Client/src/decks/deck.ts`), marks it "Ante", and says why. A deck that never had the card (a dare's risk) isn't held to it.
- `DuelView.Waiting` (deck, strength, life) says whom the duel is with for as long as the player hasn't sat down. With it a page that is loaded anew comes back to the ante.
- **A stand-in for a lost ante** (`MTGWorld.Server/StandIn`, `GET` and `POST /players/{id}/duels/{duel}/standin`, `Ending.tsx`). After a loss the ending shows a card of the player's going into the deck for the lost one, says why that one, and offers to put it in or to edit the deck. The order is in `StandIns.For`: the same card; same type, colors and cost; same type and colors; same colors; same type in the deck's colors; anything the deck can play; a basic land. For a land it is a land. Only free copies count. It is swapped once (`Staked.StandIn`), and a proposal that no longer holds is refused.
- In a game the deck builder reads the open deck again as it opens (`DeckBuilder.tsx`): a draft with no unsaved changes, or of a deck that has changed on the server since, gives way to it.

## Mobs

What a mob is like is data, in `src/world/mobs.ts`; `src/world/sim.ts` reads it and acts. Every mob has a strength (its deck and how well it plays it), a life total, a size that follows from its life (`sizeOf`), a pace, a poise and a behavior:

| Behavior | What it does |
|---|---|
| `roam` | Wanders, and gives chase. Most kinds are a little faster than the player, a few far slower. |
| `hunt` | Lives in a dungeon, a castle, a stronghold or the dragon's den (the user's wish). Sees whoever comes into its room, or near with nothing between them, and goes for them, always faster than the player walks (`HUNT`, `hunting` in `mobs.ts`). It neither stumbles nor tires, takes no notice of borders or of how far it is from home, and however often it is hit it comes on again once it is no longer stunned. It is shaken off only where there is no way to go after the player; then it stays where it is until it sees them again. |
| `guard` | Never leaves its post before a keep, a dungeon or a ring of stones. It fights when challenged. |
| `ambush` | Lies hidden beside a road, in a plant or stone that stirs a little when the player is near; then it springs, too fast to outrun. Attacking between its leap and its landing, 0.8 to 1.3 seconds, parries it, whichever way one aims, and kills it. |
| `flee` | Rare. Carries loot and runs from the player, always a little faster, and more so the better the loot (`LOOT`). But it stops to look back and quake, and it trips. After 16 to 28 seconds of being chased it bolts, far too fast to follow, and is gone for good. Cornered, it forces its way through trees and rocks, where no one can follow (`squeeze` in `sim.ts`), wriggling and shaking them as it goes. |

**Who they are.** The roamers are 175 creatures of the old sets: thirty of Alpha and Beta, five to a color and five of none, and the five best known of each set after, through Scourge. Only those of sets that are out roam, and no deck holds a card younger than its creature. Each is named for its card, drawn after its painting and playing a deck of forty built about it. All of a land's own are met there, but the nearer one's strength is to what the place calls for, the likelier it is: a dragon near the start is rare. One of several colors roams the lands of all of them. The lands between the colors have strays from everywhere, and the works mostly machines. Alpha and Beta have only four creatures among their artifacts; the fifth is the Jade Statue, which becomes one.

**Sets come and go on the roads** (`src/world/season.ts`). As a set comes out, a fifth of those who roam are of it, and after six days (`FULL`) about half; those of the set before go from half to an eighth, and all the older ones have the rest between them. No set ever goes for good, so there are ever more kinds to meet. A set of which the player has four of each card has a quarter of its share. Those of the latest set visit other lands too. Each night some of the roamers out of sight are replaced (`world/systems/seasons.ts`): three in ten while a set is new, fewer later. `rollMob` picks the set first and then who, by strength, so a place stays about as hard as it was.

A set has a file of each kind: `src/art/beasts` for the pictures (`tools.ts` has what they share), `src/world/rivals` for the numbers, and `MTGWorld.Server/Rivals` for the decks, by the same names. To add a set, write the three, and name them in `bestiary.ts`, `mobs.ts` (`SETS`) and `Rivals.cs`.

**What it is called.** The cursor over a mob shows its name and, for one that is a card, the set that card first came in; also while walking or being chased. What lies in ambush isn't given away.

A strength is from 1 to 5. It began with a round of all the decks against each other, played by the simple bot (870 games of the first thirty, and 1,312 of the newer ones against all sixty), and allows for the life the creature has and for decks that bot is no good with (Lord of the Pit, Juzám Djinn). Some have ways of their own: the Juggernaut can hardly turn (`grip`), the Jade Statue stands like a stone until it sees someone (`still`), the Clockwork Beast is fast and soon runs down (`wind`), and what flies hovers and leaps whatever is in its way. What a blow has to touch is each one's own width and height (`girth`).

Guards and ambushers keep their own looks, and have decks of their own (see Who sits across).

**Pace** is the mob's own pace multiplied by every rule in `PACE_RULES`: the footing, being tired, being off its own color of land. What else chase speed should depend on isn't decided; a new cause is a new rule there, and whatever it needs to know goes into `PaceContext`.

**A pursuit** is never even: a roamer presses on, surges, flags and surges again (`GAITS` and `nextGait` in `mobs.ts`), which shows in how it leans, in dust and in sweat; `!!` over it means it is gaining just now. It goes round what lies in the way (`pursue` in `sim.ts`) and doesn't turn for home while it is close behind. How often one gets away is under Being chased.

**Roads** are no quicker than the ground beside them. They were for a while, but are hard to keep to.

**A rise in the ground** has to be jumped by the player, with a long jump (below, "The long jump"); going down needs nothing. Mobs hop up by themselves.

**What a blow strikes** is what the slash is seen to touch, for as long as it sweeps (`slashed` in `sim.ts`): the slash is drawn from the same numbers (`SLASH`), and the camera's slope is taken into account.

**A blow** throws back and stuns by as much as the mob lacks poise, and never harms. A second one lands as well as the first, stunned or not. After one, two or three of them, which varies (`GRIT`), a mob in pursuit has had enough: it gives up, and leaves the player alone for 25 seconds (`SULK`).

A courier is the exception: a blow does nothing to it but send it off like a ball, two or three tiles away from the slash and running (`bounce`), so that striking at one only helps it (the user's wish, 2026-12-30). They are caught by running and jumping.

**Home** is where a mob was put down, and it is loath to go far from it (`TETHER` in `mobs.ts`). From 18 tiles off it runs ever slower, and at 30 it gives up. It is warier still of leaving the land it lives in: it slows with every step over the border, and turns back after four and a half tiles.

**Low things**, knee-high stones, stumps, bushes and graves (`Hurdle.Low`), can be jumped, though nothing says so; the big rocks are plainly too big. In a jump over one, or over a barrier, the hero kicks their heels up behind or clicks them together (`trick` in `sim.ts`, the poses in `characters.ts`). A walk to a clicked spot goes round them. Jumping square at something that looks as though it might be jumped and can't be (`TOO_BIG`: the big rocks, bones, cogs, pillars, a well, a stall) ends in an oof: the hero is thrown back, sits there dazed for a moment, and gets up. Trees and glancing touches don't count, and a walk to a clicked spot never does it. In a plain jump the legs do no more than stride, and on landing the knees give for a moment; the sprite itself is hardly stretched.

**Water** can be waded by the player, and by no one else: waist-deep, at half speed (`WADE` in `sim.ts`), in with a splash, and out by jumping up the bank; a jump begun in water carries no faster than wading. Nothing on the bank can take hold of someone in the water. A walk sent by a click goes through water where that is quicker than going round.

**After a meeting** the player blinks for 2.5 seconds (`SHIELD`), and nothing can touch them or goes after them; couriers still run. If they haven't stirred by the time it is over, there may be no one there: everyone keeps three tiles off until they do.

**A mob that can't get at the player**, who stands still where it can't go, soon gives up trying and fumes: it glares, hops, stamps, huffs and turns its back, in no set order (`ANTICS`). As soon as the player moves it gives chase again.

**Barriers** (`Hurdle` in `area.ts`) lie across roads: walls, logs and fences, which can be stood on, and pits and missing bridge planks, which can't. Falling into a pit sets one back where one jumped from; through a bridge, the player is only in the water. Most mobs can't cross them; goblins, elves, wolves and ambushers can.

### Being chased, ambushed, and losing a courier

**An ambush** (`SPRING`, `sim/pursuit.ts`): on sight it breaks cover, gathers itself for a quarter of a second, goes up a little over a tile and is 0.7 s in the air, and having come down needs a tenth of a second to get hold of the player. It can be parried all that while, 0.8 to 1.3 s (it was half a second), whichever way one aims. There is still no hint of what to press, and no more rustling beforehand. A blow struck just before it shows itself parries nothing, but there is now time for another. An actor may fall slower than others by its own `heft`.

**Its sound** (`ambush` in `sound/effects.ts`, a happening of its own; `pop` is only for robbers now) is the same for every ambusher and at any distance: a step up to two notes that rub, tongued twice. Measured, not heard: about 3 dB over what it was at the source.

**A pursuit** can be got away from about four times in five by running well alone. A roamer may stumble just as it has the player, the surer the longer it has run (`STUMBLE`, the happening `stumble`); one with six tenths of its breath gone and the player ahead loses heart (`HEART`); and one faster than the player keeps that up for the first 1.8 s only (`BURST` in `mobs.ts`). It surges a little less than it did. `node --experimental-strip-types tools/chases.ts [how many to a world] [good|careless|runner]` measures it with the players of `tests/evader.ts` on six real worlds, by strength, pace, land and sort; `tests/chases.test.ts` holds it. Creatures of the day sleep at night, so there is no chase by night to measure.

| Got away, in 100 | Before | After | from the fast ones (pace over 1.08), before and after |
|---|---|---|---|
| runs well, never strikes | 45 | 80 | 30, 72 |
| runs well and strikes 4 chances in 5 | 89 | 96 | 80, 91 |
| careless: 0.6 s late, runs into things, strikes half the time | 35 | 61 | 23, 44 |

(284 chases each before, 342 after.) The chases are still close: in 43 of 100 the pursuer comes within 1.6 tiles of the one who only runs (69 before).

**A courier** that has noticed the player (`fled`) is caught or gone, and never goes back to its business: left behind by 13 tiles it bolts and is gone once out of sight, and it is gone when the player goes in somewhere or comes out of a meeting with somebody else (`slipAway`). At the latest it is gone 14 s after its nerve is. Another turns up in the same land after five minutes for one that got away, not for one that was caught (`comeback.ts`).

## Guardians and sets

Eight guardians hold the passes and six lords the keeps (`src/world/guardians/`: `passes.ts` and `keeps.ts` for who they are, `index.ts` for who holds what: `holders(world)`, `lordOf(region)`). A colored gate has the guardian of its two colors; the three gates to the middle are shared out by color among Lintel, Ottoline and Gormagog. All of it goes on in the system `guardians` (`src/world/systems/guardians.ts`): `guardiansOf(sim).beaten(sim, key)`, `.fall` while one falls, and `FALL`, the seconds of its moments. A guardian is an actor with the post `guardian/<key>`, and stands in `sim.beaten` under it once beaten.

- The fall: `dismiss(true)` → the hook `fell` → `sim.scene` (the player watches and can do nothing; `render/diorama.ts` looks where it says) → happenings `felled`, `rumble`, `gate`, `unveil` → the asks `proclaim` (the world is told of the set, the banner goes up) and `spoils` (the choice of a card).
- `System.fell(sim, foe)`: someone was beaten; true if they are to stay in the world. `sim.scene = { x, y, up, near }`: anything else the player is made to watch. A want of kind `ante` may have `by`, the player's address on the server where that duel is begun, and `says`, their words as it begins.
- Each lord sits at the end of a keep, which is a dungeon of its own (see The keeps). The champion at the door must be beaten first (`held`).
- The server (`MTGWorld.Server/Guardians/`): `Guardians.cs` has who plays what at which time (early while fewer than four sets have followed Alpha, middle to eight, late from Mirage on), and puts stand-ins for cards that aren't out yet; only the cheat is exempt. `GuardianModule.cs` has the addresses `/players/{id}/guardians/{key}` (GET), `/duel`, `/choose`, the table `WorldGuardian`, the deeds `guardian` (subject the key; foe, place, home, coins), and the player's `parts.guardians`: `{ beaten: [{key, at, set, coins, offer, chosen}], news: {set, key, name, cards}, goal: {have, of, left, next, ways} | null }`.
- Beating one is half the way to the next set (`Collecting/Stir.cs`, under Collecting), and there are coins, a pack of the latest set and one card of three. `WorldGuardian.Set` is the set that came out with it, if that was what it still took.
- Any set that comes out, for whatever reason (`WorldGame.Release`), is told to the world and gets its banner from `ui/guardian/Herald.tsx`; nobody else need call `sim.release`. (The calendar put by hand in debug mode goes by `turn` and `Sim.putAt` instead.)
- The crier and the poster are in `world/guardians/crier.ts`, with two lines for each of the thirty sets.
- To weigh them: `curl localhost:5400/api/world/guardians?released=0 > g0.json`, then the scales with `--guardians g0.json`.

## Bounties

The notice board in every town has three, one of each kind and fresh each day of the game's: somebody to beat (hunt), something lost (fetch), cards that are sought (collect). Three can be held, and any town's board pays.

**A bounty has a cause in the player's own world, and says it.** `draftsFor` in `src/world/bounties/causes.ts` works out what a town could hang up: a patch emptied, moved into, gathered at or taken, a duel lost or won there, a robber of last night, a set just out, a gate opened, a town with somebody before it; and on quiet days a creature that is about on the road, the sights, dungeons and shrines round about, and those one has in other towns. The words are in `reasons.ts`, what people lose in `things.ts`. For a new cause write a line in `draftsFor`, its words, and, if it can end, its case in `holds`. All that a notice says has to be so in that game: `holds` takes down what isn't any more, and `sinceThen` tells whoever has taken it, who is paid all the same.

Whoever hangs one up lives there and can be met (`talk/who.ts`), and nobody who serves, as they are not spoken to but bought from. The page sends its drafts as it reads a board, and the server (`BountyBoards.Hang`) hangs up the first of each kind that will do, says how strong a creature is and what it all pays, and picks the card that is asked for out of a deck. News (`strong`) takes the place of what is none within the day. One person of a town has a paper over their head and speaks of theirs when spoken to; whoever was helped says thanks when next met, somebody of theirs elsewhere has heard, and a paid one may lead to the next, three to a chain (`matter` in `systems/bounties.ts`, by way of `talk/matters.ts`). What happened to the player and which words were read lately is remembered there too.

The older ones are written in `src/world/bounties/written.ts`; now and then one hangs on a quiet board, from somebody whose trade it fits (`FITS`), and they and the made-up ones (`making.ts`) are what there is if the page has nothing to say. The server reads both from `MTGWorld.Server/Bounties/bounties.json`: **run `npm run bounties` after any change to them, or to the strength or life of a creature** (a test says so if it was forgotten).

Where a hunted creature roams or a lost thing lies is for `whereLies` in `src/world/bounties/where.ts` alone to say. It goes by what the bounty says (`at`: `dungeon/21`, `house/12/6`, `near/124`, `patch/7`, `way/12/14`), its key and its town, so it is always the same spot. For a new sort of dungeon or a wreck one can go into, give back its way (`Sim.where`, as in `dungeon/21`) as `inside`; the thing finds itself a corner in there (`cornerOf`). A hunted creature has the look `atog+gold`: its own, with a mark painted on it (`src/art/looks/bounties.ts`, where crowns, bows, spectacles and scars are fitted to each head).

What is hunted is dueled by the key `bounty/<number>`, and what it is, how strong and with how much life, the server knows. Other modules can do as much: `IWorldModule.Meet` says who is behind a key, `Challenge.Key` comes back in the duel's deed, and `IWorldModule.With` has a part in a deed's own work. Bounties that are paid write the deed `bounty`, with the town.

**Pay** is settled in `Pay.cs` (see What things pay). The first win over a kind also brings a pick of one of three cards of its deck, which waits until it is made. Guardians don't pay by it. Every payment is a deed `paid`.

A system can mark the map with rings (`System.marks`).

### What things pay

- **Drafts.** Two of the seven others are always dealers, who take what sells, and everyone has some eye for a price (`Drafters`, `Temper.Eye`). The fee is the packs' price and two fifths as much again (`Mix.Fee`). The cards are handed over once the first match is played (`Draft.Given`, `Played`, `Earned`); whoever leaves a bought draft before that keeps those of the first pack, and of a lent one nothing. `DraftTests.Nobody_gets_rich_by_drafting_the_dearest_cards` holds it for all thirty sets.
- **Bounties for cards** pay `BountyBoards.Share` (80) hundredths of what the cards given are worth, more than any store gives (`Terms.Best`, 65) and less than any asks (`Terms.Least`, 90), and the written coins on top (`BountyPrize.For`). Those made up day after day pay few coins on top and no card.
- **Sleeves** on a counter are only those for sale (`Swag.Shop`), as small pictures (`ui/shop/Sleeves.tsx`).
- **The deck builder**, while it keeps to the player's own cards, offers only the types, rarities and sets among them (`FilterPanel` `own`, `BuilderGame.sets`).
- **The sharpest trader** (`TradeRouteTests.Playing_pays_better_than_the_sharpest_trader_lives`) goes to every counter, block, tray, board and stall for forty days and must stay below what three won duels a day pay in coins. Whoever adds a way to come by coins or cards adds it there.

**The climb** is measured by `tools/world/scales` (`--grow`, `--climb`), and what it says is in `tools/world/scales/CLIMB.md`.

**Creatures that keep up.** A creature of the first seven sets (all sixty) has learned once the sixth set after its own is out (`Learned.After` on the server, `AFTER` in `src/world/learned.ts`): it plays its second deck, written as swaps in `MTGWorld.Server/Rivals/Learned.cs` and called after the first with ", Revised", counts as one stronger (5 at most) and wears a blue rosette (`art/looks/rosette.ts`; the look is the creature's with `+rosette`, `MOVED` shifts it by hand). `Rivals.At(name, released)` gives the deck it plays now, `Rivals.Of(name)` its first. The ante screen says so (`Duel.learned`). From eleven sets on no creature of strength 1 is left.

**Towns and guardians.** With one town for a friend the player has a card more in hand against guardians, with three another, with all five a land out too (`Balance.SecondCardLinks`, `LandLinks`); the map says so. A guard whose deck is better or worse than the others' has a `life` of its own in `world/waylayers.ts`.

**Burn.** No deck met on the road (creatures, their second decks, waylayers, the little ones) has quick burn for the whole life of a newcomer: `Balance.QuickBurn`, at most 7 damage in the deck, held by `RivalTests`. Guardians and tables have twenty life and are free to burn.

**Pay.** A won duel pays 18, 28, 40, 56 or 80 coins by strength, the first win over a kind 8 + 4 x strength more; a guardian 150 for the first to 400 for the last. One of the three cards to pick from is of the deck's four best (`PayModule.Best`).

**Packs** cost nine tenths of what their cards come to (`Pack.Share`). It can't be less: at 0.85 filling the shelves of one's own shop out of packs was a living (`OwnShopTests`), and `PackTests` carries every card to whichever of twelve towns gives most.

**No ante.** The duel with Fennel's cousin is just for fun (`Balance.Fun`, `Duel.fun`): the stakes are two basic lands that are free anyway, nobody wins or loses a card, and neither the sheet before it nor the one after it speaks of any.

## Towns

Each town has twelve people, the same ones every visit (`townsfolk` in `src/world/people.ts`): a name, a trade, and a few lines to say, some of the trade's, some of the land's. The trade settles what they wear and carry, and chance the rest: skin, hair and its cut, beard, hat, cloth and its pattern (`villager` in `src/art/characters.ts`). A new trade or line is one more entry in the data.

**How a town is laid out** is told land by land in `src/world/towns/plans.ts` (`Pen` in `pen.ts`; every other town is the mirror image), and `makeTown` puts up what is drawn. Each has a centerpiece of its own on the square, of the 27 in `towns/boasts.ts` (looks in `art/towns/boasts.ts`, moved by `render/shows/towns.ts`); the houses are in `art/houses`. Whatever a system adds to a square asks `spotsNear` for room and never counts on a tile. `tests/towns.test.ts` walks to every door.

What can be looked at in a town is in `THINGS`, in the same file: the well, the stalls and the notice board. While the player stands still, whoever or whatever is under the cursor is lit up and named; out in the world too, for places and guards.

### What people say

**What people say** (`src/world/talk`). Nobody has lines of their own. As somebody of a town is spoken to, `factsFor` (`talk/facts.ts`) works out everything they could say that is so in this very game, and `systems/voices.ts` picks the most pressing thing they haven't said yet: a threat at the gate before a duel, a duel before a sight, a sight before the well.

- **Who lives where** is `talk/who.ts`: every soul of every town, worked out from the world alone (`soulsIn`, `soulOf`), with an id like `12/street/3`, which an actor carries as `Actor.soul`. `tiesOf` says who is kin, rival, debtor, old partner or teacher to whom in other towns, the same from both ends.
- **Lines** are data in `talk/lines.ts`, by topic. Whoever hears only this one line, on their first evening, must know who is spoken of, what is meant and what they can do about it: the plain thing first, by its name, and a joke only on the side. A line with a blank that isn’t known is never said. `{ by: 'Hunter,Watch', say }` is for those trades. Two sentences, 178 letters at most (a test). `{foe}` comes with its article, `{way}` is "a short walk north of here". What is made up is about the speaker, never about the world.
- **The first days** (before the fourth, with no set out yet) have the topics `tip…`: one piece of advice from each, and none that the player has plainly found out already.
- **To have people speak of something new:** in the world's own state, an `add(...)` in `facts.ts` and a topic in `lines.ts`; from outside, one line in `SOURCES` (`talk/sources.ts`: a key, a few ways to say it, where it is). What one person has to say before anything else goes into `MATTERS` (`talk/matters.ts`).
- **Weights:** 90 and more for a gate under threat, a guardian just fallen or a word brought from kin; 60 to 80 for what the player did or what changed hands; 50 for odd things near by; 40 for people elsewhere; 20 to 35 for what is always so. A deed loses some ten a day and is dropped after twelve.
- **Nobody repeats themselves** until they have said all they have, those of one town share out the news, and the same wording comes back only when it is the one not heard for longest.
- **What the player did** (`Deed`, `talk/deeds.ts`) is seen by the system itself, and the page (`ui/widgets/voices.tsx`) hands it the server's news on coming into a town, for the cards, sales and drafts. What an earlier sitting left is undated, and counts for half.
- **A duel's story grows** from town to town, and is laid at the door of whoever told it there. **A word** given by one end of a tie is answered by the other, and that is heard at home. Neither is written down anywhere for the player.
- **Whoever stands behind a counter** speaks through `overCounter`. A store's keeper also has the lines of `shops/keepers.ts`, where `{same}` and `{cross}` are keepers of other towns. **Guardians** speak of each other from `talk/guardians.ts`, of whoever fell last before anybody else.
- To hear a town: `voicesOf(game.sim).sayable(sim, soul)` is all somebody could say, the most pressing first.

### How a line is written

Somebody reads only this line, on their first evening. They must know who or what it speaks of, what is meant, and what they can do about it.

1. Name the one spoken of before any "he", "she", "they" or "it": the shopkeeper, my deck, the guardian at the gate.
2. Say one true and useful thing first (what this place does, what the speaker wants, what comes next). The joke comes after it, or not at all.
3. A joke must hold by itself: a comparison compares two of a kind, a surprise needs what it surprises from in the same line.
4. No line that needs knowledge the reader can't have (what is in somebody's deck, last week's story, a word of the code).
5. Rules and choices in the plainest words there are, with the numbers: who stakes what, what it costs, what one keeps, what is lost.
6. A refusal says why, and what to do instead. A miss says "Too soon!" or "Too late!" before it is funny.
7. What happens to a thing is told with the thing as its subject: "The rock tips", not "It tips".
8. What is claimed is true in the game as it is now. If a shop pays more for walls, that is worth saying; if it doesn't, don't.
9. Two short sentences, as a rule; a balloon holds about 130 letters. American spelling, curly quotes.
10. The nearer to the first town, the plainer. Good dry wit that is clear stays as it is (the paper, the naturalist's notes, the guardians).

Before and after:
- Collector: "I'm told they're bad. They're not bad. They're trusting." -> "People say Auras are bad cards, because you lose two cards when the creature dies. I feel sorry for them. Have you any to swap?"
- Hall player: "They only want to play! Put a card down and they'll fetch it." -> "My deck is all big animals. Bears, spiders, a wurm. Would you like to duel them?"
- Before a hall duel: "One card from each of you lies on the table, as on any road." -> "You and Brannoc each stake a card, drawn at random from your decks. The winner keeps both."

#### One word for each thing

- **ante** the card each side puts up; **to stake** it. Not "a card on the table", "for keeps", "as on any road".
- **coins**, never gold.
- **duel**, not "a game" or "a go" (a game is one of a best of three, or the saved game).
- **your book** (Cards, Creatures, Records); **your album**, its card pages, where every card goes. Not "binder".
- **your deck**; the rest is **spare**.
- **set**, which "comes out" once there has been enough of a stir. In talk to the player: "the next set is nearly here", "that brings the next set nearer".
- **guardian** at a **gate** or in a **keep**; the lord of a castle; whoever is at the end of a dungeon by name.
- a town is **your friend**; not "link", which is a word of the code.
- **foil** for a card; **shiny** only for the rare glittering creature. **fake**, **worn**, **sleeve**, **bounty**, **notice board**, **inn**, **robber** (night only), **courier**, **Duelists' Hall**, **card shop**, **Night Market**.

#### For whoever edits after this

The lines of the paper (`world/mulligan/pages.ts`), the notes on creatures, the robbers and the guardians were read and left nearly as they were: they are clear as comedy, and one knows what one is reading. `C:/tmp/ow/plain/ex.py <regex>` prints every line of the client's files whose path fits, for the next reading.

#### Speech and instructions apart

What a person says stands in a `blockquote` with their name in a `<b>` above it and quotation marks around it (`.ante blockquote` in cards.css); what the game tells the player (stakes, prices, what a button does) stands outside it as a plain `<p>` with no quotation marks. Never two like paragraphs, one of each.

### How people are painted

- **People are painted from joints** (`src/art/people/`): `build.ts` says what somebody is like and wears, `stance.ts` where every joint is for a view and a step, `parts.ts` paints each part over that, with `face.ts`, `hair.ts` and `held.ts`. `characters.ts` is only who there is. A person's pixels are half as large as a creature's (`FINE`); `frameOf`, `widthOf` and `heightOf` know it.
- **Nothing that is held crosses a face or comes within two pixels of an eye**, in any look, view, step or pose: `tests/sprites.test.ts` paints them all and looks (`watched`).
- **Man or woman** is in the hundred-thousands of a villager's `variant` (100000 a man, 200000 a woman, `sexOf` in `world/people.ts`), so that names and faces agree; the trade is still in the thousands (`tradeOf`), and whoever reckons with a variant takes it `% 100000`.
- **To look at the art without the game**: `node --experimental-strip-types --no-warnings tools/people.ts out.png line` in MTGWorld.Client; the head of the file has the other sheets.
- A picture of a person takes five to nine times as long to paint as before: about 0.16 ms on a quiet machine (0.03 before) and 0.4 under load (0.05). Each is painted once. The longest frame in the first seconds in a town with fourteen about was 10 ms.

## Houses

The houses of a town are all different, and in the manner of their land. They are drawn like doll's houses, open at the front. The chest opens and closes, and stays as it was left; in one house of each town there is a card in it. Leaving puts the player back in the street as it was.

- **A land's store** is two layouts in `world/shops/layouts.ts` (furniture, lamps, seats, where the keeper stands), its keepers in `world/shops/keepers.ts` (ten lines or more each, first names for every town), its art in `art/stores/<land>.ts` and what moves in `render/insides/stores.ts`. `storeOf(world, town)` says which layout, color and name a town has. The heath, the flats and the works have a building of their own like the others, but trade by the book: only lands for which `ownWays` holds have a stall of their own. A land with few towns can have its second layout as a mirror of its first with something else in the middle (`mirrored`).
- **Places kept for others** are the four `SLOTS` in `world/shops/slots.ts`: `album`, `packs`, `draft` and `swag` stand in every store. Give one an `act(sim, site)` and, if "Look at the ..." won't do, a `prompt`; the rooms need no change.
- **A stall** (auction, tray, dice, grade, mystery) is a `Way` in `world/shops/uses.ts` and a bench in `ui/shop/StallScreen.tsx`; the server's side is `MTGWorld.Server/Shops`. `Terms.Of(seed, shop, land)` has a town's prices and what its keeper is after. Whatever a store sells must cost more than any other store gives for it: `StoreTests` checks it.
- **An inn**: `takeRoom(sim)` (`world/rooms/inn.ts`) opens the screen `inn`, which pays by `POST players/{id}/inn` (five coins, or the hay for nothing; the deed `slept`, and the stores stock up) and calls `sleepTillMorning(sim)`. That only moves `sim.time` on to 7:12; the next step calls every system's `dawn`.
- **What stands in the middle** of a land's Duelists' Hall is in `art/stores/rings.ts`, of its inn in `art/stores/lounge.ts`; what its smith is in the middle of, and what its elder keeps by the desk, in `art/stores/callings.ts`; and what is said of it in `world/rooms` (`homes.ts`, `inn.ts`, `hobbies.ts`, `callings.ts`). So there is a plan for each land (`smithy 3`, `inn 0`), named by a function beside it. Each is a `still` model and `parts` that move by the clock alone (`art/towns/kit.ts`); `setUp` and `going` (`render/parts.ts`) put parts up and keep them going, here and on the squares.
- **A cottage** goes by who lives in it: `DWELLINGS` (`world/rooms/dwellings.ts`) has fifteen, each with its size, furniture, lamps and what they say, and `art/stores/dwellings.ts` has, by the same number, its walls and floor (`WALLS`; the cook's, the last, has those of its land) and its pieces (`THINGS`, called `home <name>` in the plan). A town has two that differ, and a land has each kind once. The cat, the hen and the armchair are in `art/stores/homely.ts`. A chest stands at a whole number of tiles (`CHEST(9, 7)`), or the place in front of it is inside it.
- **A house** is a line in `world/rooms/homes.ts`: `home(name, size, furniture, lamps, who)`. `FIRE(x)`, `CAT(x, y)` and `CHEST(x, y)` come from `rooms/cottage.ts`. Every house behind doors 1 to 7 needs a chest, as any of them may hold the town's card. `homeShell` (`art/stores/homes.ts`) builds the walls in the manner of the land.
- Where one stands to use a thing (`from`) must be 0.3 or more from any blocked tile, or the walk there never quite arrives. `tests/stores.test.ts` walks up to everything.

### Trade

**What a card is worth here and now.** `Market.Here(Place at, name, set, wear, foil)`, or `Market.Here(at, copy)` (`Shops/Prices.cs`), is the one function to ask. A `Place` is the seed, the town, its land, the day and how many sets are out. It takes the card's worth everywhere and leans it to between 82 and 128 per cent: a land has plenty of its own color and is short of the ones it fights, each town is after one set and tired of another for eight days, and the season (six days: creatures, instants and sorceries, artifacts, enchantments) helps one type. Lands 5 to 7 go by the book. A store then asks its own 90 to 120 per cent of that and gives half to two thirds. `Market.Lean` says why, which is the arrow on a price and what the keeper says of it; the words are in `src/world/trade/words.ts`.

**No loop in a town.** Every card a store parts with is written down (`Receipts`, table `WorldReceipt`), and no store ever gives more for a copy than was paid there for it, also if it went by way of a collector. Whatever else sells cards in a town should call `Receipts.Write`.

**What the keeper is missing.** One card per store for three days (`Market.Missing`), paid at 140 per cent and 8 coins, once. Stores nearby have it more often than chance, and a keeper asked "What sells here?" tells of one nearby.

**The glass cabinet.** One card, dear (160 per cent), and only for those the keeper knows: a missing card brought, the town linked, or 400 coins dealt there. Once sold it stays empty for four days. It is a stall like the others (`way: 'cabinet'`) and stands in all the layouts.

**Collectors.** Twelve of the townsfolk (`src/world/trade/collectors.ts`, `Shops/Collectors.cs`: the keys must agree, and a test sees to it), each in the square of a town, the first of them near the start. One swap a day: a card out of their folder for two to four of what they collect. A copy beyond the player's third counts for more. After the fifth swap they make a present of a foil.

**Traders.** On some days one or two of those in a card shop or at the tables of a Duelists' Hall want to trade (`src/world/trade/traders.ts` says who, by the world, the town and the day; `systems/traders.ts`; the screen is `ui/shop/Trader.tsx`). They have the sign for a swap over their head (`render/shows/swapping.ts`, the collectors' too) until they have traded or had enough of it. It is always cards for cards and never a coin.
- **What they are like** is the server's to settle (`Shops/Traders.cs`), by the player's world and who they are, and stays so: the *shrewd* want 116 to 130 hundredths of what their card is worth, the *fair* 99 to 105, the *loose* 84 to 92. It isn't written anywhere on the screen; one hears it from how they talk (`TALK`) and from what they suggest.
- **What they are after** counts for a little more than it is worth, anything else for a little less: a taste, as a keeper has one, or in a hall cards of the colors of the deck they play there. Nothing of the kind is in their own binder. Two of its eight cards are of the colors of the player's deck.
- **An offer** is one to three of their cards for one to four of the player's. If it is too little they say how far off it is and which card more would do; the shrewd put up with three such offers in a day, the loose with five. If it is far too much, all but the shrewd give a card back. One trade a day with each.
- What was paid in a shop for the cards that are given goes on to those that are got, shared out by their worth (`Receipts.Pass`), and the sharpest trader of the tests trades with them as well.

**The living it makes.** `TradeRouteTests` lets a trader who sees every shelf play forty days in twelve towns, twelve visits a day: about four to six coins a visit, however rich they start.

- **Where.** At the east end of every town's street stands an empty shop (site 8, kind `shopfront`; `world/places/shopfront.ts`). It is sold for 1,200 coins to somebody the town is linked with, and there is only ever one. The server keeps it (`MTGWorld.Server/OwnShop`, module `ownshop`, tables `WorldOwnShop` and `WorldOwnWare`); `parts.ownshop` is the client's view of it, `systems/ownshop.ts` mirrors that into the simulation, and `ownShopOf(sim).shop` is the shop or null.
- **Cards on the shelves** are the player's very copies with `Stored` set, so no store, deck, duel, bounty or robber touches them. `Stored` means this and nothing else now. A copy the carried deck needs can't be laid out.
- **The rules** are in `OwnShop/Custom.cs`, without the database: who comes, what they would pay (`Share`, `Limit`), haggling, burglars, a name for honesty from 0 to 100. The going rate is `Market.Here` for the shop's town, asked in one place (`OwnShopModule.Rate`). A card bought or swapped in a store sells for no more than the best any store gives (65 per cent), and one bought across the player's own counter gets a receipt for that town.
- **Nobody in.** Norbert, a hat stand, minds the honesty box. What happened is worked out when the player comes in, four customers a day or so, for three hours of absence at most, and told as facts (`OwnNews`) that `world/ownshop/words.ts` puts into words. A new kind of news needs its lines there, and a test reads them all.
- **Behind the counter** (`BEHIND` in `world/rooms/ownshop.ts`) the simulation asks for a customer every few seconds (`ownshop-next`), and the server sends one every twenty at most. They hold a number of their own that is never sent to the page.
- **A new set** (the deed `release`) doubles the custom for four days. **Burglars** try the window on about one night in eight: a lock stops half of them, a dog most, a sleeping dragon all. A stolen card goes to the pawnbroker's by `WorldTaken`.
- **What stands in it** is drawn anew whenever the shop changes (`render/insides/ownshop.ts`, `art/ownshop.ts`): sign, wallpaper, a playmat from the swag, four trophies of guardians and dungeon bosses.
- **What it earns** (`OwnShopTests`, a hundred days, four cards a day to sell, at what cards are worth everywhere: the simulation doesn't lean them by the town): about 2,900 coins more than stores would give if one looks in every other day, 4,200 if one also serves eight customers a day, 1,300 if one comes every tenth. Flattering labels, fakes, store cards and packs all do worse than honest dealing or lose money.

### Houses from outside

- **The houses of a town, from outside** (`src/art/houses`): `street.ts` chooses for the whole town at once what each is like, so that no two share an outline. `MANNERS` has how each land builds: colors of walls, roofs and doors, shapes of roofs, windows and doors, outlines of its homes, and what stands about them (the first 13 anywhere, the rest only there). `build.ts` puts one up by its `form` (with a trade: shop, inn, hall, forge, chapel; homes: gable, narrow, long, tower, sunk, hull, cap, tree, mill, ribs, tank, drum and more), `things.ts` has vines, washing, bees, signs and the like, `kit.ts` the roofs, windows, doors and chimneys. A house is one model of at most four skins, as before. It keeps within its footprint, with its door in the middle of the south side: `tests/houses.test.ts`.
- **Who lives there is seen from the street:** `House.owner` is a calling from `world/rooms/dwellings.ts`, and `belonging` in `things.ts` has something for each (the Baker's pretzel, the Stargazer's telescope). A new calling needs a case there.
- **Smoke** (`render/shows/chimneys.ts`) comes from every chimney of a town, all of it one thing to draw.
- **Nothing solid before a door.** `tests/doors.test.ts` walks out of every door of every town of twelve worlds. Whoever is put down in something solid all the same is set free onto the nearest ground with a way out (`setFree` in `sim/walk.ts`): on arriving anywhere, on opening a saved game, or after 0.8 seconds wedged in one spot. What carries the player about may take them through things for less than that.

## The map

The overworld is 448 tiles square (`src/world/overworld.ts`), over a minute and a half from side to side at a walk. Each color has one great stretch of land with its keep, in a ring about the middle, and patches further out, so that one is in a land for a good while before it changes. How much stands on the ground goes by wide patches of its own (`fullness`): open country here, a thicket there. No two colors ever touch, which a test holds over thirty worlds: wherever they would, no-man's land lies between, about twenty tiles wide and much wider in places. There are three kinds, each with its own ground, light, plants, towns, folk, mobs and music: the Long Heath (heather and birches), the Pale Flats (salt, and the bones of something enormous) and the Old Works (pillars, and the wheels of some great machine). Strays from every color turn up there too.

The middle of the map belongs to the Colorless lands (`Colorless`), a home region like the five, with a keep (the Quiet Engine), towns, folk, mobs, a song and a walk of its own, but not one to start in. Everything in it was made and not grown: silver plating for ground (`plating` in `ground.ts`), poles with plates, wheels or vanes for trees (`mast`), power crystals, automatons that have nodded off (`husk`, and that is also what its ambushers pass for), and giant nuts to hop over.

A land is a number, in the order of `REGIONS`; what is an array by land has an entry for each of the nine.

**Cells and passes** (`src/world/map/`). The world is six cells, one about each keep (`area.cell` holds the land's number for each tile). Between two cells runs a barrier (`area.barrier`: cliff, gorge, thorns, wreckage, and rocks where it runs through water), at least two tiles thick and solid at any height, drawn by `src/art/barrier.ts`: higher the further it is from open ground to its north, so that it hides next to nothing. Eight gates (`kind: 'pass'`, five in the ring, three to the middle) are always gone through north or south; the border is bent about them to make it so (`map/cells.ts`). `site.pass` has the cells it joins, whether it is closed, a post for the guardian on each side and the tiles of its bars; `openPass(area, id)` clears it for good, and the bars sink.

**Its size** is `N` in `world/overworld.ts`, 640 tiles each way since 29 December 2026 (448 before, so twice the ground), with 92 towns, 40 dungeons, 36 rings and 18 castles. What goes by distance was made larger with it (`HOME`, `MIDDLE`, `GAP`, `WILD`, the noise of coast and borders). Whoever changes any of that runs `tools/seeds.ts` over all the maps of `map/seeds.ts`, a few runs of it side by side.

**Territories** (`map/territory.ts`): six hearts, which never change, and eighteen patches with a castle each, three to a land, on the side of the ally they take after. `makeOverworld(seed, owners)` gives patches (by territory id) to others: only the colors, the plants and the banners change. `region` on a site stays that of whoever built it; the one who has it now is `territories[id - 1].owner`. The last world made is kept, so to make it again takes about 10 ms, but a new Area has to be drawn afresh, about 1.8 s; and all its gates are shut until opened again.

Eighteen landmarks (`which` 0 to 17, three to a land in the order of `LANDS`) have three tiles square of solid ground and a clear way to them. Signposts (`kind: 'sign'`, `ways`) stand at forks. `drawMinimap(..., seen)` takes a byte for each tile and shows the rest as a dim guess.

`tests/worlds.ts` holds worlds 1 to 30 to all this, going by eight ways and over trees and water for the claim that nothing leaks; 240 worlds were looked through while it was made.

The ground is drawn in squares of 48 tiles, and the overworld and the last town are kept in memory once built, so that going in and out is quick (`Stage` in `diorama.ts`).

### The living map

- **The board** (`src/world/factions/board.ts`, pure; `systems/territories.ts` plays it): the six hearts never change hands, the twelve patches do. Each color's push grows by the day and is worn down by beating its creatures. A campaign is told two days before it comes; beating so many of its creatures (`TURN_BACK` 3) turns it back. At most one patch changes hands at a dawn. A color holds one to five patches, the Engine none to two.
- **Overhunting:** 6 to 14 creatures of a patch beaten, by its size, and it is quiet for two days; then the strongest neighbor's bigger creatures are about for a while, or the patch falls.
- **For who opens a castle's inside:** `castleFell(sim, castleSite)` from `systems/territories.ts` when its lord is beaten; the patch is open to the strongest neighbor at the next dawn.
- **Changing the land:** `changeHands(world, owners)` repaints patches in place and adds each to `world.changes` (`{id,x,y,w,h}[]`). Whoever keeps something drawn from the land (a map, a mesh) redoes it when `changes.length` has grown. The renderer redraws only the squares touched: one a frame out of sight, or all behind the veil if the patch is within 46 tiles of the player.
- **Links** (`systems/links.ts`, server `MTGWorld.Server/Factions/Links.cs`): a town helped is a friend and gives a life in duels on the road, up to five. On the server a bounty makes one, within its own work, with `Links.Make(w, player, townSiteId, townName, "bounty")`; the client follows by itself from `player.parts.links`. Without a server, `linkTown(sim, id, how)`. A threatened town holds out for three days (`HOLDS`); the attacker stands by its gate as an actor whose `post` is the threat's key.
- **News:** `tell(sim, text, color)` from `systems/tidings.ts` says something to the player now, or at dawn with the rest, and keeps it for the map's list. `tidings()` stays last in the list of systems.
- **The big map** (`src/ui/map/`, screen `map`, M or its button). A system puts something on both maps with `marks(sim)`: `{x, y, color, ring?, label?}`; a ring is a circle of so many tiles.
- **Server from the page:** `world.change(path, method, body)` calls an address of a module that answers with the PlayerView, and keeps that.

## Dungeons

The dragon's den, one of them, has a plan of its own, drawn as text in `src/world/dungeon.ts` and built in the stone of its own land (`src/art/dungeon.ts`, `src/render/cavern.ts`). As with all of them, its guard has to be beaten first. It is dark: the player has a lantern, and torches catch as they come by. Three cold braziers, two behind holes in the floor, are lit by striking them, and the third opens the gate. Pots break.

Beyond the gate a dragon is asleep on her gold, but lightly. While she snores one can walk; when she stops, she is listening, and whoever goes on faster than a tiptoe (`TIPTOE`: the cursor held close to the player), jumps or strikes tickles her nose. The last snore before she stops whistles. Three warnings, and she sneezes, which blows the player back to the door of her chamber black with soot, and does no other harm. Standing still is always safe. Once her chest has been opened she is a friend. What has been done in a dungeon stays done.

**Dungeons and castles** (`src/world/dungeons`, `MTGWorld.Server/Dungeons`). Every dungeon but the dragon's den, and every castle, is laid out by chance, always the same for one world and one place. `Area.deep` (`Deep`) is what is in it: rooms by their role, links between them, chests (`boxes`: 0 and 1 ordinary, 2 behind the hidden wall, 3 the great one, from 4 on the turnkeys'), the fountain, where creatures stand, the turnkeys, the boss. The chain has 7 to 11 rooms and up to four more to the side, of which some lie behind one another; a kind plays its trick two to four times.
- **Who is in the way** (the numbers are `many`, `about` and `keyed` in `world/dungeons/index.ts`): 3 to 6 who stay in their rooms (posts `<key>/0`...), 2 to 4 who go about from room to room (`/w0`..., `goAbout` in `systems/deep.ts`: by floor that holds, never into the first room or the last), and 1 to 3 **turnkeys** (`/turnkey0`...), a castle having 3, 2 and 2. A turnkey is one of the land's own, larger, with a gold key over their head, and has the key to a gate further along the chain (`gates`) and to a chest of their own; in the archive they mind drawers instead (`Kind.keeps`). Every turnkey can be got to before the gate they are for, which a test sees to. Whoever beats one has the gate and the chest open for good, also after being put out: the rest get up again. All but the turnkeys, the one at the end and a stronghold's lodger hunt (`hunt`, above).
- **Their decks** (`Dungeons/Dwellers.cs`, the user's wish): whoever lives in there plays the deck they play outside, but with its weakest cards replaced by better ones of their colors, 4 and 2 more for each step of depth (`Swaps`). The better ones come out of all the decks written for this game that are out, never any that is beyond price or that hurts its owner. In a stronghold it is only two cards, and none for its turnkeys, there being three times as many duels to one life. Weighed with the scales (`--castle 5,1`), a starter deck gets through the nearest castle about once in a hundred or more runs, where it was six; that of somebody with fifty wins some four times. Both are in the hands of simple bots that fight everybody; a person does better.
- **A kind** is a file in `world/dungeons` (`Kind`: `layout?`, `build`, `step`, `struck`, `entered`, `save`/`load`, its `boss`), one in `render/insides/dungeons` (`Style`), its line in both `index.ts`, and its boss's decks in `Dungeons/Bosses.cs`. The colors have theirs in `KIND_OF`; a castle is one of 7 rooms, of its owner's kind with banners and a champion (`CHAMPIONS`).
- **Where a thing may lie:** `restingPlaces(area, ends?)` in `world/dungeons/index.ts` gives `{x, y, room}[]`, those furthest in first; nothing at all in the den.
- **At the door** `descend(sim, site)` opens the screen `deep-door`; its "Go in" calls `goInside`. Creatures have `post` `dungeon/<site>/<n>`, `.../w<n>`, `.../turnkey<n>` or `.../boss` (castles `castle/<site>/<owner>/...`), which are in `sim.beaten` once beaten.
- **The server** (`POST /players/{id}/dungeon/look|enter|drink|open|leave`, `parts.dungeon.run`) keeps the life that is carried (`Dungeons.Life`: 20 and 2 for each step of depth, 24 in a castle; the fountain gives 10 and a turnkey beaten 8, never above what one came with), the boss's deck, and the prize, which is settled the first time somebody looks at the door. It answers `IWorldModule.Meet` for a challenge whose `Place` is in the dungeon. It writes the deed `dungeon`.
- **Losing** puts one outside; creatures stand up again on the way out unless the boss has been beaten. Doors opened and chests emptied stay so.
- **A page closed at the table:** as a game is taken up in a dungeon the ask `deep-resumed` compares what the server says and puts the player outside, past whoever it was, or back to before the duel.
- **How hard:** bots with the five starters against the bosses' first decks (nearest dungeon, 20 life) won 57% of 97 games (47 to 66), too few to tell one boss from another. That was one duel by itself; the longer dungeons of 29 December, with more life to begin with, haven't been measured.
- **Not there yet:** the Sliver Queen's dungeon; a bounty's thing as a prize.

## The keeps

The six keeps are the heart of the game (the user's wish of 30 December 2026): each is a gauntlet of 16 to 22 rooms, drawn by hand and the same in every world, with a trick that runs through all of it. The life one comes in with has to last from the first duel to the lord, and a run is all or nothing: whoever leaves or loses begins again at the door. Only opened chests stay open, and a beaten lodger stays gone.

- **The way through:** three turnkeys (`key`), each of whom has the key to one of the gates `gate0` to `gate2`; bolts (`'bolt'`) that open from the far side and make short cuts; the kind's own doors (`'trick'`); and the fountain, always in the last room before the lord's hall, with nobody in it.
- **The tricks.** Dawn Citadel: sunlight sent from mirror to mirror opens doors. Tidal Spire: the water of the whole keep stands at one of three marks, and floats are bridges at their own. Bone Keep: bridges of bone hold together near a cold flame, and doors of teeth open for a warm one; a torch lasts 18 seconds. Cinder Hold: lava has a crust while the house counts, and wheels send it elsewhere. Rootwood Hall: one plant at a time, a bean, a mushroom, a bluebell or a walnut. Quiet Engine: one spring drives one wing at a time, and some doors open only when it is quiet. Each has a test of its own (`tests/keep-<kind>.test.ts`, the citadel's in `keeps.test.ts`) that tries whatever a player can do and finds that nobody is ever stuck.
- **The lodger** (`world/guardians/lodgers.ts`, server `Guardians/Lodgers.cs`): Vesper, the Ninth Arm, Doctor Lint, the Temper, Regent Gnaw, Cuckoo. One to a keep, out of the way, who cheats worse than the lord and can be beaten only once: then they are gone for good, even if the run is lost afterwards. They never have to be beaten, and can be tried when the lord has long fallen. Behind them is the trove: three chests with a card beyond price, two rare foils and packs of Alpha (`Dungeons.Trove`). A lodger is a guardian in all else (`home: 'lodging'`, post `guardian/<key>`), but releases no set and gives no pick.
- **After the lord has fallen** the court goes home and the turnkeys' gates stand open for good. The lodger stays until beaten.
- **The numbers** (`Dungeons.cs`): `KeepLife` 30, `KeepDraught` 12 at the fountain, 8 for each turnkey beaten, never above what one came with. Chests: 0 and 1 ordinary, 2 hidden, 3 the lord's, 4 to 6 the turnkeys', 7 to 9 the trove, 10 to 15 whatever else the drawing has. The key of a run is `hold/<land>`.
- **How hard,** measured with the scales' simple bots (`--hold`, `tools/world/scales/Gauntlet.cs`): they reach the lord with about 26 life and win two in five from there, but only 7 to 12 runs in a hundred get all the way, as against 0 to 10 in the deeper dungeons. With all their 30 life they beat a lodger 10 to 27 times in a hundred.
- **To draw one:** `world/dungeons/keeps/<kind>.ts` has the `Drawing` (rooms on a grid of cells of 17 by 15 tiles, `size`, `at`, `foes`, `walks`, `key`, chests, ways and what shuts them) and the trick; `render/insides/dungeons/keeps/<kind>.ts` has the `Style`. What all six share, the hall (`art/hall.ts`), bolts, the trove's door and heaps of coins, is in `keeps/dress.ts`. A style may have another light in some rooms (`Style.other`), and in the rooms of the lord and the lodger the camera steps back. `tests/keeps.test.ts` goes through all six (`KEEP=spire` tries one).

## Day and night

A day lasts ten minutes and starts at half past eight (`src/world/day.ts`). The sun has five sixths of it, and the night a hundred seconds, so that an hour is about 36 seconds long by day and 10 by night: whoever moves the clock asks `between(from, to)` for the seconds, and never counts in hours. The sun rises in the east at six, passes to the south, the far side of the picture being the north, and sets in the west at eight; the moon takes the same way by night. Shadows follow, long at either end of the day and short at noon, and by the moon they are pale and soft-edged. The hour changes the light, the sky, the music and, by night, the game itself (see The night). Houses and dungeons have a light of their own. The setting "Time of day" holds it at one hour.

A cutout is flat and always faces the camera, so for its shadow it is turned to face the light (`cardShade` in `src/render/three.ts`); a new kind of card needs that as its `customDepthMaterial`.

## The night

Out in the wild it is close to black (`WILD` in `src/render/mood.ts`, `wild` in the lens of `diorama.ts`), eyes look out of the woods (`watching` in `src/render/shows/night.ts`), and there are owls, wolves and twigs to be heard (`SOUNDS`). From about half past eight (`DUSK` in `src/world/systems/night.ts`) until a little after five the world is another game: the creatures of the day are asleep (`doze`), and robbers come for whoever walks wild ground. Nobody comes within `LIT` tiles of a town that has its lanterns lit, nor for anyone who hasn't touched a key for a few seconds.

- **The gates of the towns** (`src/world/robbers/gates.ts`): after dark about half of the towns let in anybody, some take `TOLL` coins for it, and about a quarter are shut and have no lanterns, so that robbers come right up to them. It is always the same for a town. The first town is never shut, nor is one that has the player for a friend, nor the nearest neighbor of one that is; the map says of each how it is. Whoever is let in is met by the watch (screen `gate`, `POST /gate` at the server), who explains that they sit by the stove until morning: going in always ends the night.
- **A robber** is a line in `src/world/robbers/cast.ts` (who, how many hearts, what it says), a picture in `src/art/beasts/robbers.ts`, and a move in `src/world/robbers/moves.ts`. A move is shapes on the ground: `ground` is all it will strike, `strikes(t)` what it strikes at a moment. The simulation asks `covers` of these, and the show (`src/render/shows/night.ts`) paints them with the same function, so what is seen is what strikes. To add a robber, write those three and its `TIER` in the system, and give the server its worth (`MTGWorld.Server/Night`).
- **The fight** is `src/world/robbers/fight.ts`: stalk, wind up, strike, then dizzy if it missed, or a thief if it didn't. One robber winds up at a time. One blow that catches it unawares tells, and then blows glance off it (steel hearts) until it has had its turn. A blow in the last `ANSWER` seconds of a windup answers it. `tests/night.test.ts` holds every robber to being fair: all the ground shown, a way out on foot, a jump where a jump should do, a moment to answer, and no answer by hammering.
- **Theft** is the server's to decide: `/night/rob` takes coins or a carried copy the deck can do without, `/night/taken/{id}/back` returns that very copy, `/gone` sends it to the pawnshop's shelf (`NightModule.AllPawned`, `Redeem`), from where it may also come back off a beaten robber.
- `Sim.hour` is the hour as it is played, also when the settings hold the day still; `Show.lamps(sim)` lets a show put lights into the world; `Actor.pose` holds a creature in one step of its picture; `sprawl` (`sim/walk.ts`) sits the player down as a bump does.
- A test that runs the open world for more than half a day meets robbers: hold the hour with `sim.held = 12`.
- **Sleeping** is the inn's (see Houses): its screen pays, moves the clock on (`slept`) and shows the morning.

### The night market

On one night of every three (one of the first two, to begin with) lamps are lit in the wild 13 to 27 tiles from the town the player was nearest to that morning. The dawn news says which way, and it has a ring on the map.

- **When and where**: `src/world/systems/market.ts` (`marketOf(sim)`: `next`, `since`, `lights(x, y)`) and `src/world/market/ground.ts` (what stands where, and what ground is good enough). It is lit from 20:30 to 5:12. The stalls and those who keep them are sites of kind `stall` and actors, put into the world as the lamps come on and taken out again as they go, with the tiles as they were. `night.ts` asks `lights` in `safe`, so that no robber comes near.
- **Who**: `src/world/market/cast.ts` has everybody and all they say; looks in `art/looks/market.ts`, stalls in `art/market.ts`, put up by `render/shows/market.ts`. A new stall is a `StallKey`, a place in `STALLS`, a model, and a section in `ui/market/NightMarket.tsx`.
- **What is on the stalls**: `MTGWorld.Server/Night/MarketModule.cs`, drawn once a night and kept in `WorldNightMarket` (one row to a player). Prices hang on `Terms.Best`: other people's cards cost 8 hundredths more than any store gives, so that nothing can be carried from here for a living. Doubtful cards come with their `Flaw`, which the screen shows: a careful eye can tell. The one who buys what no store wants takes fakes (15 coins at the most, less than one costs to make) and copies worn past `Condition.Ragged`. The odd stall sells the swag marked `night`, which is had nowhere else.
- **By day** the player's own things stand on a shelf at every inn (`keptshelf` in `rooms/inn.ts`), at 45 hundredths of their worth and not a third.
- **Packs**: a guardian's fall brings one of the latest set (`GuardianModule.Packs`), and every set that comes out one of its own, besides those of the album, the bounties and the dungeons.
- **The sundial** (`world/toys/sundial.ts`) takes three pushes and throws off whoever gives it a fourth within a few minutes; then it is midnight.
- **`world/leaving.ts`** words the button that leaves a place.

## Surprises on the road

(Server `Wild/WildModule.cs`, `parts.wild`; client types and `tell` in `world/wild/told.ts`, calls in `cards/wild.ts`.) The server says what there is and what is won; a system says where it is. `ui/widgets/wild.tsx` tells every system that has a `told` (Hears) what the server last said.

- `shiny/<look>` and `cat/<coat>/<pose>` are looks made of what is asked for: MADE in `art/looks/index.ts`, by the word before the slash. Any creature has a shiny look.
- Posts `shiny/N`, `away/N`, `dare/N` reach the server as the `place` of a challenge; `WildModule.Meet` answers with the card they stake (`Challenge.Stake`) and the copy the player risks (`Challenge.Risk`), which any module may set.
- The deed `lost` has the whole copy that was lost in it. On the road (no key, or one of these) whoever won it keeps it in WorldAway, and it comes back as it was.
- `spotNear(sim, from, least, most)` finds open, reachable ground in the same cell, clear of places.
- `System.hush` turns the music down while there is something to listen to (the rings, `systems/stones.ts`; tunes by `tuneOf`, notes by land in `sound/noises/wild.ts`).
- Cats (`systems/cats.ts`, names in `world/wild/cats.ts`) are actors with no traits and a `mind`, each with a site of kind `cat` that goes where it goes. So `sim.mobs` holds some without traits: write `a.traits?.`.
- How often each happens: the constants at the top of `WildModule`.

### Hidden places and caches

- **Nooks** (`world/nooks/lay.ts`, `systems/nooks.ts`, `render/nooks/`): ten small places off the road, one of each to a world: the Garden of Good Manners, the Smallest Island, Teapot Cove, the Stair in the Reeds, the Curtain, the Tree With a Doorbell, the Last Flower Bed, the Whale's Harp, Four Plates and the Warm Camp. They are laid by the world's seed when the game begins, after all else has its place, as sites 900 and up, and move nothing: whoever picks a spot of the world by chance and must come to the same one as ever asks `withoutNooks(area)` for it, and then `besideNooks` so as not to land on one. A nook is on the map, by name, once it has been found. A new one is a line in `NOOKS`, `LINES`, `FINDS` and `heard.ts`, and a scene in `render/nooks`; the server's list of keys (`CachesModule.Nooks`) has to have it too, and tests say so.
- Three nooks have an inside (`world/rooms/nooks.ts`, `art/pieces/nooks.ts`, `render/insides/nooks.ts`). The moon lies in its pool by day and is out at night; the glowworms light up for whoever keeps still for three seconds, and then point; the lost things in the oak belong to true people of the towns about.
- What changes: the stone gardeners creep up while nobody faces them (`nooks/movers.ts`); the tide in the cove is out at ten, morning and evening (`tideAt`); the seven ribs passed in a row call the whale; there is a flower more in the bed every other day; somebody reads in the tent by night.
- **Caches** (`world/nooks/hides.ts`, `MTGWorld.Server/Caches`): twenty in the open and one in each nook of a new world, and two more hidden with every set. Each has something to notice: a blue stone, a cross of driftwood, a heart in a tree, footprints that stop, birds that circle, a gleam in the water, a pile of stones whose top one rocks, a burrow. The right button opens it. Where one is and whose it was (`stories.ts`, by the ties of `talk/who.ts`) is the client's to say, and what is in it the server's: `POST players/{id}/caches`, once to a game by `WorldFound` (`cache/<id>`): one to three cards, the first leaning to what the player lacks, a little gold, now and then a foil or something to play with. The numbers `FIRST` and `MORE` are the same on both sides, and a test holds them to it.
- One is worth 57 coins on average in a new world and about 35 later on, more in a nook. `TradeRouteTests.Playing_pays…` has somebody find two a day besides all else there is.
- What people have heard of all this is a `Source` (`world/nooks/heard.ts`), and says what to notice and which way, never just where. Every third torn map leads to a spot a few steps from a cache.

### Things to break, and those who pass by

**Things to break, those who pass by, and the small ones** (`src/world/marvels`, `systems/smash.ts`, `systems/passers.ts`, `systems/touches.ts`).

- **What can be broken** is in `marvels/things.ts`: a line in `SMASHABLE` (its size is its size to a blow, so it has to be that of its model in `art/marvels/things.ts`) and one in `SCENES` for where it stands. How it falls apart is a case in `render/shows/smash.ts`, how it sounds `<kind>burst` in `sound/noises/marvels.ts`. A blow asks `crosses` (`sim/blow.ts`), the same rule as for creatures, and strikes a thing once.
- **What is in them** the server settles (`MTGWorld.Server/Small/Marvels.cs`): four purses to a day of the game, a card in 90 minutes at most, a shining one in six hours. `TradeRouteTests` has a trader who breaks sixty things a day.
- **Those who pass by** are each a `Pass` in `systems/passers.ts` (when, come, go), a name, a line and what is said of them in `marvels/passing.ts`, and a case in `render/shows/passers.ts`. `EVERY` is how many minutes of walking in the right place they take on the whole. To look at one: `game.sim.system('passers').send(game.sim, 'bird')`.
- **Small pictures** go on one sheet (`art/marvels/small.ts`, `sheet.ts`) and are drawn by a `Flock` (`render/flock.ts`), all of them in two calls; bits of broken things by `Shards`, in one. Both keep one of no size, so that their shaders are made before anybody walks.
- **Grass** is cut by `Diorama.mow`, which needs no more than the tile and how high it stands.
- **What people say of it** is `marvels/told.ts`, a line in `SOURCES`.

## Little things

What one comes across by the way, all of it beside the point. On the server it is in `MTGWorld.Server/Small` (the company, the paper's news, fishing, riddles, the well, the sights: what any of them pays is settled there), and the page asks for it through `src/cards/small.ts`.

- **The one that trots behind** (`systems/company`, habits in `world/company/habits`): chosen on the Company screen (`ui/screens/mirror.tsx`) at three wins over a kind.
- **The Daily Mulligan** (`world/mulligan`): `pages.ts` has the words, `edition.ts` fills them from the ledger's news (`GET players/{id}/mulligan`, `Small/Mulligan.cs`), the same paper all day long. A new kind of deed gets a line in `Mulligan.cs` and stories in `pages.ts`.
- **Small things that stand about** (`world/toys`): `put` and `spot` set one down in a town; its looks are in `art/toys` by its `piece`. Jetties, scarecrows and the outfitter's cart are such; the well is the one that was there.
- **Fishing** (`systems/fishing`): the action button casts, and strikes while the bob is under.
- **Paintings** (`world/paintings`, `systems/paintings`): the gallery is behind the sixth door of the first town of each land. `canvas()` makes the place inside a painting, its rule steps in `systems/paintings`, and `render/insides/painted.ts` draws it. A painting whose set isn't out hangs under a cloth.
- **The eighteen sights** (`world/toys/sights`, `art/sights`, `render/shows/sights`): each has its words and what it does in the first, its model and its moving parts in the second, and how those move in the third, by its number. `fly` sends the player on a row of leaps.

### Talents, and the hive

- **The small one's talent** (N10; `world/company/talents.ts`: who has which, by what the card is, and the mirror's line for each; `systems/talents.ts`: what each does; `render/shows/talents.ts`, `sound/noises/talents.ts`): climb, swim, drift, trample, scent, coins, light, hush, gallop, awe, ping, woods, and sixteen creatures who only mean well (`MEANS_WELL`, a line each). It holds out in the land alone (`sim.area === sim.world`) and by itself, with no key. A new creature in the roster needs its look in one of the two lists, which `tests/talents.test.ts` asks for.
- **What it does to the player's legs** is all in `sim.knack` (`Knack` in `sim/types.ts`): pace in water and on a road, a mask of trees that let one through, whether a rise is climbed, and from how much of the usual distance one is noticed. Nothing in it opens a SOLID tile, so no barrier or gate can be got round: `tests/passes.test.ts` goes at the barriers with each of the moving talents along. A tree lets the player go on until they are out of it, whoever is along by then.
- **Where the small one has to be** for its talent is `company.lead`, which goes before its habits. The drifting jump asks `sim.airs` for its length like any jump, so it comes down on the beat; to let go of the mouse is to come down at once.
- **Bushes bowled over** lie flat for 40 seconds (`talents.flat`, `Diorama.press`), and get up when nobody is on them; they are all up again after a town.
- **The hive** (`world/dungeons/hive.ts`, a seventh kind, with its Style, `art/beasts/hive.ts` for the Queen, `art/hill.ts` for the hill): one to a world, raised by `map/hive.ts` when everything else is where it is, so that no other site changes its number. `wayInto` gives it the key `dungeon/hive`; a kind may name who stands in the way in it (`Kind.brood`). It is shut until `OPENS` = 13, Stronghold, on the page and on the server (`Dungeons.Open`), and `systems/hive.ts` tells the news when its lid comes off. The prize is always Sliver Queen.

## Equipment

The player wears up to two pieces of equipment, eighty of them in all, after real artifacts and equipment cards, each with a picture of its own (`src/art/gear.ts`, 32 by 32, after the card's painting). They took the place of the hats, which the user didn't like. What there is and what it does is one file, `MTGWorld.Server/Gear/gear.json`, read by the server and the page both; what it does in words is `src/world/gear/goods.ts` (`doing`), and nowhere else is an effect described.

- **Where it counts.** In every duel that begins with two lands in play, on the road and in dungeons. Not in the Duelists' Hall, at drafts, or against guardians, who play by the rules of the table (`Gear.Works`). The screen before a duel lists what is of use in it.
- **In a duel** (`Gear.Dress`): life, lands, cards or permanents to begin with; less life for the other; less damage from a color, a type or anything (`ward`); a rule for one's side (`rule`, `charm`). Those with a rule are emblems, whose cards are `decks/gear.jsonl`, written from gear.json by `tools/world/gear_rules.py`: run that again after a change to a `ward`, `rule` or `charm`.
- **Around a duel.** Either ante drawn anew (`POST duels/{id}/reroll`), a chance to keep one's ante on a loss, less to pay for walking away. In dungeons more life to go in with, some back for each duel won, and a flask to drink from (`POST dungeon/flask`), once or twice for each dungeon.
- **In the world.** More coins from duels and bounties, better prices in shops (never so good that cards could be bought and sold at a profit, `Gear.Sells` and `Gear.Asks`; the page works out the first for itself, `sells`), robbers who get nothing, more equipment found. On foot (`sim.kit`, `systems/gear.ts`): speed, roads, water, being noticed, light at night, the map, peace after a duel, stunned creatures.
- **Where it comes from** (`GearModule.Odds`): a guardian and a castle's great chest always have a piece; a dungeon's great chest, a hoard, a torn map's hole, a turnkey, a robber and a bounty sometimes; a duel or a chest on the road one time in twenty-five. The outfitter in each town has four, others with every restocking, and buys any for half its price. The Black Lotus and its like come only from guardians and castles until three sets are out. Every color begins with a small one: Ivory Cup, Crystal Rod, Throne of Bone, Iron Star, Wooden Sphere. Old games were given theirs as well.
- Nothing is changed or sold while a duel is on.
- **How strong it is** (`tools/world/scales --gear`: the same duels with a piece and without): of a hundred duels on the road a starter deck wins 54 with nothing on; a common or uncommon piece adds 2 to 5, a rare one 4 to 10, and a wonder 8 to 13. The scales' bots never equip anything, and so can't tell what an equipment card in play is worth to a person, which is far too much (the user's find, of Skullclamp). So **no equipment card is in play from the start** (a test sees to it): Skullclamp, Umezawa's Jitte, Loxodon Warhammer, Basilisk Collar and Bonesplitter have a milder rule of their own instead, as have Icy Manipulator and Zuran Orb, and Lightning Greaves no longer give haste, which was the strongest of all. A ward against one color is worth more in a castle, where everybody is of the color of its lord.

## Sound

Everything is made in code, with no recordings: `src/sound/synth.ts` has the voices, `effects.ts` what each thing sounds like, `sound.ts` what is heard when. The names of the effects are those of the simulation's happenings, so a new one of either needs only the other.

Music is data, in `src/sound/score.ts`: a tune as text, chords, and who plays what in which order. Each land has its own, the towns share one (`wander`), and `music.ts` has the instruments, the ways of accompanying and the drums. A track says how loud it is (`vol`), which is set from measurements so that all sound about as loud. The tests hold every tune to its bars and its long notes to their chords.

Every track but the showdowns has a night version (`night`): the same tune, slower, sparser and in the minor, with accompaniment of its own. One gives way to the other between two sections, never in the middle of a phrase, so it can come some seconds after dusk or dawn. In the wild no land's tune is heard at night, but the few notes of `wilds` (`src/sound/quiet.ts`), except by the lamps of the night market.

All music keeps to one beat (`src/sound/clock.ts`), whose tempo glides when the track changes. The player's footsteps keep to it (`src/feet.ts`): the first falls at once, and every other one where the music has it. It is the stride that gives, never the speed. "Walk and jump to the music" in the settings turns all of this off.

**Gaits** (`src/gaits.ts`): each color's tune, and the towns', has a pattern of steps, written as text, a sixteenth to a letter, and a manner of walking. The plains march to what a snare drum would play, the islands roll, the swamp shuffles with one leg dragging, the mountains skip, the forest prances. No-man's land and dungeons have none of their own, nor has anyone going slowly: that is a plain step to the beat. By night the light strokes are left out. A pattern has one, two, four or eight bars so as to come round with the sections of its tune, which a test sees to. How a gait looks is in `carry` in `feet.ts` and the pictures of the legs in `characters.ts`; what it adds to the sound of the ground is in `TREADS` in `effects.ts`, and is meant to be a hint and no more.

Each has a flourish of its own as well, once or twice in eight bars, where its tune takes a breath: a `*` in the pattern marks the height of it, and it lasts from the step before to the step after. It is done every other time it comes round, and only by one who has kept walking for a bar, so that it counts for something. The forest's is a click of the heels on the beat after the last note; the plains have a high kick and a salute, the islands a twirl, the swamp a scurry on tiptoe with a look behind, the mountains a leap with everything flung out, the towns a hop with the heels up, and the Colorless lands, where one walks as if wound up, a turn of the key: round by quarters with a stop at each. What is heard of one is in `FLOURISHES`. The movement is in the arms and legs, which are pictures (`legs.ts`); the body is tipped very little, as tipping the whole sprite looks cheap, and a test holds it to that.

In water it is the same everywhere: left and right, low and high, one to a beat and quite even, however the tune swings.

**A jump** goes as high as ever, but lasts up to a third longer or not much over half as long so as to land on the beat, or failing that on a half or a quarter of it (`fit` and `STRETCH` in `feet.ts`). It is reckoned from the beat as the player hears it, which is some hundredths of a second after it is played (`late` in `Pulse`, from the browser's own figure): a jump made right on what one hears had counted as late, and in quick tunes missed the next beat for the half after it. One made a hair before the beat is heard on it. Over a hole in a dungeon it is never made shorter.

**The long jump** (`src/world/sim/flight.ts`; the user's wish, 2026-12-30, to see how it feels). A jump over something in the way, up a step or down one lasts exactly as long as two ordinary ones, the second following at once (`fitTwo` in `feet.ts`), so that a row of jumps goes on across the land. It is as high as any other, so that nobody gets up where they shouldn't, and carries at a walk, or as much faster as it takes to get across. On the way down it is seen to that it ends when it should, whatever ground is there by then. What is in the way is looked for where the player means to go, up to 2.2 tiles off (`crossing`); a cliff of two steps doesn't count, nor do the chasms of a dungeon, which are measured for short jumps. In the middle of it, where the short one would be over, one may jump as well, which does nothing and costs nothing. Whoever merely steps down off an edge can ask for a jump at any moment of it. A long one counts as one in the row. To measure it, somebody who jumps on every beat was sent across worlds 3 and 7: their row broke 1 and 5 times in some 60 walks, where it had been 33 and 28.

A jump asked for in the last 0.16 seconds of another (`AGAIN` in `sim.ts`) follows as soon as the player is down, and comes down with the music as well; one asked for just after coming down does much the same. A row of them hops higher and higher in pitch. There is one try to a jump, so that hammering at the key won't do, and holding it does nothing.

**The tune played hard** (`src/sound/hard.ts`; the user's wish, 2026-12-30). Once five jumps have followed the first in time (`ROW`), which is when the hop sounds as high as it goes, whatever tune is on gets a hard drum on every beat and a growling bass between the beats, over the chords it has anyway, for as long as the row goes on (`inRow` in `sim/walk.ts`); it dies away in a moment when it ends. Every landing has a drum of its own, or adds weight to the one that falls just then, and jolts the picture a little (`jolt` in `diorama.ts`, not for whoever asked for less motion). What falls where is `strokes`, and no tune needs anything written for it. Measured in the red lands it is 4 dB louder than the tune alone; over the quiet pieces it is turned down to under half.

**With the music off** there is no beat (`Sound.pulse` is null): everybody walks in the plain way, by the ground covered, in every land, and a jump lasts as long as it lasts.

**The slash** can be played. A press while it lasts starts it over, the other way round if it comes within a beat (`sweepWay` in `sim.ts`), and each sounds a note of whatever chord the music is on (`src/sound/slash.ts`), going up through the chord and down again from blow to blow and beginning anew after a rest. It is a short, soft blip as from an old game machine, and in each land from another one (`BLADES` in `effects.ts`): a bugle's double tongue on the plains, a drop with a wobble on the islands, a thin unsteady one in the swamp, a fuzzy one in the mountains, a round hollow one in the forest, an echo on the heath, two that beat against each other on the flats, a ratchet in the works, and in the Colorless lands the whole chord run through at speed. The number with each makes them equally loud, by energy weighted as the ear hears (A-weighting) over five notes from D4 to A5; a new one has to be measured the same way.

The first slash of a run is always the plain one. Those that follow in time go on round the rainbow, at first by a little, and wilder in hue, saturation and lightness over some sixteen of them (`src/art/hues.ts`).

Like a hop, a slash waits for the beat if it comes just before it. It is no better a weapon for that: no one is struck more often than before (`STRUCK_EVERY`), only a blow that cuts no other short can parry, and only the first of a run holds the player to their course.

People speak in a mutter of two to five quick notes (`mumble` in `effects.ts`), under a third of a second in all.

Where one land gives way to another, so does the music (`src/sound/seams.ts`): once most of the ground about the player has belonged to the new land for a moment, the new land's comes in in about two seconds, tempo and all (see What plays when). Walking along a seam changes nothing. A track that is come back to takes up from the start of the section it left off in. The three tracks of no-man's land are sparse on purpose, as they lie between all the others. At the dragon's door the music all but stops, as her snoring is what one has to listen to.

### What plays when

- **What plays where** is said in one place, `own` in `src/sound/sound.ts`: the lands' music in the open, the towns' in the streets, `lamplight` in every room and over every screen one sits over for a while (`QUIET` in `ui/screens/index.tsx`: a new screen of that sort adds its name), `below` in dungeons, a showdown from the moment somebody makes the player sit down, and nothing during a duel. `src/sound/pieces.ts` has all pieces by name. In a script, `game.sound.piece` says which is on. (No music is muffled by walls any more: rooms and dungeons have their own.)
- **At once or slowly.** From land to land the music goes over in about a second and a half, tempo and all, once most of the ground has been the new land's for 0.4 seconds; the walk goes with the louder of the two, from a beat on (`Seams.follow`). Turning back to the land just left takes 1.6 seconds until that is well behind, so that a border walked to and fro changes nothing. Everywhere else it cuts over in about 0.3 seconds, and the new piece begins on a beat of its own a tenth of a second after (`cut` in `seams.ts`, `strike` in `sound.ts`). It is written down before the new place is drawn (`arrive`), so that loading doesn't hold it up.
- **The quiet** (`src/sound/quiet.ts`): one note or two to a bar, whole bars of silence, no drums, about 10 dB under the lands' music.
- **Showdowns** (`src/sound/showdown.ts`): one tune written in D minor and moved to the minor its land has after dark, with five bands, one to each strength, each faster, fuller and about 1 dB louder than the last. Whoever holds a pass, a keep or the end of a dungeon has a piece of their own, over a bass that goes down by half steps. A chord may name its bass (`A7/C#`), and then the bass is led to the nearest note. Tests hold all of it to its chords, and forbid fifths and octaves in a row from bar to bar, and a doubled leading note.
- **Flourishes** (`src/sound/stings.ts`, `kinds.ts`): two beats before the tune, always the dominant of the key, in the manner of the creature: beast, dragon, grave, knight, machine, spell, sea, rowdy, air or wood. A new creature needs its name in `kinds.ts`, which a test asks for. The duel begins on a cadence (`cadence`).
- **Loudness** is measured by rendering the notes and weighing them as BS.1770 does; nobody who made it could hear it.
- **Switches** (`src/ui/Toggles.tsx`): music on or off, in the bar of the world and of the draft, kept as `tunes` in the settings apart from how loud it is; and in a draft `oneClick`, whether one click takes a card or two (two, unless changed).
- **While picking** a click on a card one has lays it in the sideboard, and another takes it back; the server keeps which (`Draft.Aside`, `POST draft/aside`), and the deck is begun with what wasn't laid aside. Both buttons held on a card show it as large as in a duel, as in the shops (`cards/Huge.tsx`). How many there are of each kind is `kindsOf` in its `duel/siding.ts`.
- **Between the games of a match** the duel client shows the deck and the sideboard as cards, and one of each nonland card the opponent has shown in the match (`Sideboarding.tsx`; `Match` keeps `Seen` with the match, so a restart doesn't lose it).

- **Pictures keep time too** (`src/beat.ts`): a figure on a screen changes its picture on the half beats of whatever plays (`onBeat`), at 100 to the minute when nothing does, and stands still for whoever asked for less motion.

## Decisions

| Question | Decision |
|---|---|
| Style | The HD-2D diorama (2026-12-24, out of three) |
| Scale | Hybrid: an abstract overworld where a town is a landmark, and a true-scale scene inside each town |
| Time | Real time: mobs roam and give chase whether or not you move |
| Walking | Free in every direction |
| Geography | One continent; each color has one large home region with its keep and a few small patches, a land with no color lies in the middle of them (2026-12-24), and no-man's land of three neutral kinds lies between any two of the six |
| Mood | Each color's land has its own |
| Size | A mob's size goes with its starting life total; guards, who all have a lot of it, are drawn smaller than that (`GUARD_SIZE`) |
| Striking behind | By pointing there while the blow lasts. A flick of the cursor, and a harder whip there and back, were tried and dropped |
| Melee | Buys time to get away; it never destroys, but for a parry |
| Controls | The mouse alone for now, holding the left button to lead or clicking where to go. So that the player answers at once, they turn sharply, and already the way the cursor is moving, by as much whether it is near or far (`src/lead.ts`); an arrow before their feet shows where they are led, and the cursor is a spark that lights the ground under it (`SPARK` in `diorama.ts`), so that it is never lost from sight. Two others were tried and dropped: a compass, where moving the mouse turned the player by so much, and the floating joystick of touch-screen games. Following the cursor with nothing held, and a switch between the two, were tried and dropped |
| Bloom | Only from lights and special things, never from a character for being pale |
| Meetings | A dialog that closes itself after half a second (`MEETING` in `sim.ts`), and then the ante and the duel |
| Ambushes | Nothing on the screen says which button to press |
| Directions | The player has eight; everyone else has four. The painter can do eight for all but wolves |
| Zoom | The wheel works outdoors; houses and dungeons keep to one distance |
| Audience, devices | The user and friends; desktop browsers |
| Art so far | All made in code |
| Scenery | A mix: trees, rocks and mountains are low-poly (`src/art/scenery.ts`), rocks with flat faces and worn edges, between the angular and the round ones that were tried; bushes, stumps, stones and graves are solid too; wheat, reeds, flowers and the like are cutouts. A setting turns the solid ones back into cutouts, which are quicker to draw |

### What a newcomer minded

- **Fennel's way.** `lead` in `world/systems/first.ts` takes the nearest tile that can be reached when something stands on the one asked for. Whoever is more than 15 tiles behind the player is put near them again (`catchUp`), as nobody so far off is moved. A duel with the cousin that came to nothing is asked for once more.
- **What a duel brought** is shown also by a page that was opened in the middle of that duel: `since.won` in `ui/bounties/api.ts`, set by `Play.tsx` as it leaves the table. The staked card isn't among the three to pick from (`Pay.Offer(..., staked)`).
- **A new set's banner** goes before the guardian's prize also there: `Herald.tsx` holds the prize back while the banner is up.
- **A saved world is never written before it has been read**: `save` in `cards/state.ts` does nothing without `player.state`, and a hot reload of `cards/world.ts` reloads the page.
- **It and they.** `isIt(kind)` in `ui/bounties/Against.tsx` says which of the two a foe is.
- **The deck builder in the game** keeps a changed deck that can be played when one leaves it (`leaveBuilder` in `DeckBuilder.tsx`).
- **A sheet's `text-wrap: balance`** is for its own paragraphs (`.ante > p`): cards inherit it otherwise, and their text breaks early.

## Light

**Memory on the card.** Only the scene is drawn with more than one sample to a pixel, not what is done to the whole picture afterwards, which comes out the same to the last bit. At 4K that is still a quarter of a gigabyte, and where another program holds the card's memory (ComfyUI did, on 2026-12-30) it lands in the computer's own and the game falls from 140 pictures a second to 8. So `Smoothing` (`src/render/smoothing.ts`) goes from four samples to two when the pictures come too slowly for a second or two; a new page tries four again. To see whether that is what is wrong: `nvidia-smi dmon -s t` shows gigabytes a second going to and fro.

Only what is marked with `shining` in `src/render/three.ts` blooms: windows, lamps, runes, the fire in cracks, and couriers with rare or mythic loot.

### Seeing, and being led round

- **Seen by night** (`src/render/sight.ts`): out in the world the player has a faint warm light about them (`GLIM` in `diorama.ts`; less of it over pale ground, which would glare), and every figure has a rim of moonlight, one pixel of its picture wide, along the top and the side the moon is on (`moonlit`). The dark shape of the player behind a tree has it all round. A new material for people wants `moonlit(...)` round it.

### What stands before a fight
- **What stands before a fight gives way.** Trees, rocks and buildings are pierced, pixel by pixel in a pattern fixed to the screen, where they hide a robber or a creature giving chase within 9 tiles (`SIGHT` in `diorama.ts`), and also the player once one is within 5; four at a time at most. It opens in a third of a second, and closes a moment after it is over. The ground doesn't give way, nor does what lies in wait give itself away. Whatever is drawn in the open with `this.things` or `yielding(...)` does so by itself. Otherwise the player behind something is a dark shape, as before.

### Being led round things
- Held against something solid or a rise for a fifth of a second and getting nowhere, the player is led round it, if there is a way within reach that brings them nearer (`src/world/sim/round.ts`). Never up a rise, and not round a wall, fence or hole across the road: those are there to be jumped. As soon as the way is clear, or the hand turns, they go straight for the cursor again. In the open nothing is different, to the bit.
- The right button walks up to somebody a few steps off in town, as the left one does.
- **Rehearsed**: what gives way (`things`, and `yielding` leaves) and the moonlit figures have their lines in `rehearse`. Piercing is in the shader always and is switched by a uniform, so none is made as it begins. Whatever stands about in the open and could hide a fight takes `this.things[…]`; ground and cliffs take `this.skins[…]`.
- **Opening a saved game in a test**: give it a name of its own and click that, never the nth in the list: the list is in the order last played, and changes while others play.

### What it is for, and who says so

- **What it is all for** is said by those who live there, once each: Fennel's last line, the marshal of a Duelists' Hall, whoever is behind a counter once the player has the coins for a draft (`ui/shop/draftword.ts`), and at the foot of a guardian's ante. The map says who the next set is stuck behind (`ui/map/Next.tsx`, by `nextGoal` in `world/guardians/next.ts`). `guideOf(sim).first('something')` is true the first time only, and is kept with the game.
- **A town in trouble writes** (`world/factions/letter.ts`): who, where, for how long, and what helping is worth. The letter lies at the edge of the screen until it is read, or under the door in the morning. `open('map', { at })` opens the map at a spot.
- **The Duelists' Hall** has four at its tables who play for ante, each once a day. Who they are and what they say is in `world/rooms/regulars.ts`; their decks, of what is out, in the server's `HallPlayers.cs`, by the same names (a test holds the two together). Some of them want to trade cards as well (Traders, above).
- **One of a kind is beaten once** (`Once.cs`): a guard, a gate or a keep whose duel was won is known to the server, even if the page was closed on the victory. It is gone when the game is opened again, and there is no second duel to be paid for.
- **Your cards** on a counter (`ui/shop/YourCards.tsx`, chosen and ordered by `cards/shelf.ts`) can be kept to a set, colors, rarities and types, and are in order of what they bring or of the alphabet. What the player's decks need isn't shown unless they ask for it; of a card they have more of than that, the spare ones are. The choices are the same at the next counter.
- **One click** buys or sells a card at once while Ctrl is held: a lamp at the top is lit, and every card says "Buy" or "Sell". Deals are carried out one after the other, so that fast clicks are all counted.
- **What is said** never moves what is below it: the bubble is as high for a word as for a speech, and long speeches are written smaller (`ui/shop/Says.tsx`). For the same reason what only some cards have, as the choice between several copies, comes below the buttons to buy and sell.
- **How large the cards are** is set by the slider at the top of a counter, the player's own as well (`cards/size.ts`, `CardSize.tsx`), and kept in the browser. Until it is moved, they are as large as makes tidy rows.
- **A closer look:** both buttons held on a card show it as large as in a duel, that very copy with its wear, flaws and shine (`cards/Huge.tsx`, with `useBothButtons` of the duel client): at every counter and stall, the night market and in drafts. A screen has it by having `<Huge />` in it; every `PixelCard` says by itself what it is.
- **Undo** (`Shops/Regret.cs`, the button at the top or Ctrl+Z): what was bought, sold or swapped is undone, the latest first, for just the coins it was done for, until the player deals in another shop or this one has new cards. The very copies and wares go back. A purchase stays if its card has been played with, sleeved or put in the deck, or if a page of the album has been paid for since. The auction, the tray, the cabinet, sleeves and swag can't be undone.
- **Coins, purses, bills and tills** are heard as a deal is done, one of six noises and never the same twice running (`sound/noises/trade.ts`, `paying`).
- **Lost things in the open** have somebody small sitting with them (`world/systems/fans.ts`), who fights nobody and sees the thing off for a way.
- **The life over a creature's head** is the duel's own: the server is asked as they meet, and until it answers there is none.

### What must not go wrong

- **Work on the database** (`WorldStore.Together`) may be done over: the database undoes it now and then. So nothing loaded outside may be changed inside it (load it in there, or afresh), and what must not be lost with a deed belongs in a module's `With`, which is in the same work, and not in `On`, which only hears of it afterwards (a guardian's fall and a dungeon lord's are in `With`).
- **A duel already on** when another is asked for comes back with `older`: the page goes on with it and leaves whoever was met meanwhile out of it.
- **A saved world** that lacks something, as an older version's does, still opens: a place or system whose `load` throws begins anew (`recalled` in `sim/snapshot.ts`). `tests/memory.test.ts` takes away each part of what is remembered in turn, also of systems yet to be written.
- **AuditTests** has what goes wrong now and then: the database away, work done over, two requests at once, a file held open, a match gone. `Probe.Trouble` gets in the way of the next deed's own work.

## Settings

The Settings button, on the menu and in play, sets how loud the music and the other sounds are, whether steps and jumps keep to it, turns off what costs time to draw, lowers the resolution or caps the frame rate (`src/settings.ts`). The world waits while it is open and shows each change at once. A click outside closes it. The debug mode is for working on the game and trying things out: it sends the mobs away, all of them and wherever they were until they are wanted back, and holds the time of day. It can also have a click on the map, small or large, take one there at once. The wheel over the small map zooms it, apart from the world.

## How it is put together

- `src/world/`: the map, the towns, the mobs and the simulation, with no idea of how they are drawn.
- `src/render/`: the diorama. `src/overlay.ts` draws names, warnings and sparks flat over it.
- `src/sound/`: the music and every other sound.
- `src/art/`: palettes, sprites, tiles and models, all painted by code.
- **Files, not edits.** Nearly everything new in the client is a file of its own and one line in a list: places, rooms, systems, buildings, insides, shows, pieces, props, looks, noises, screens, asks, widgets. `src/world/README-extending.md` says which is which, with an example of each.
- **The world remembers.** `Sim.snapshot()` and `new Sim(seed, color, world, { from, released })`: where the player stands, down to the room; the hour; beaten guards; opened and emptied chests; how far each dungeon is; and the ground that has been seen (`chartOf(sim)`). `src/cards/state.ts` keeps it on the server under the key `world`, at most every four seconds, at once on entering or leaving a place and when the page is hidden. Who roams is not remembered.
- **Comeback.** One that roamed and was beaten is followed by another after 300 seconds, in the same land and at least 32 tiles from the player.
- **Sets.** What people think of each is in `src/world/talk/sets.ts`: two lines for it and two against, true of its cards. While a set is new it is what everybody talks of, about half of them on either side. `sim.season` has how long it has been out, how near the next is and how much of each the player has; the widget `collecting` keeps it up to date.
- `sim.released` is the place in `SET_NAMES` of the latest set that is out (0 is Alpha), and only its and earlier creatures roam. Where the player says nothing it is 6, Ice Age.
- `src/game.ts`: the loop that joins them to the input. `src/ui/` is the menu and the HUD, in React, as is the duel client's `DuelView`.

### What it costs to draw

- **Standing things in the open** (`src/render/still.ts`): the ground, what is built and what grows are kept by squares (`stage.ground`, `stage.buildings`, `stage.greenery`), and a square neither in view nor where the sun looks for shadows isn't looked at at all. Nothing in them is moved again by three: after moving something there, call `settle(it)`. Put a new kind of standing thing in with `add(square, mesh)`.
- **The ground is made as one goes** (`src/render/terrain.ts`, `GROUND` in `diorama.ts`): squares of 48 tiles, a few milliseconds of work a frame, well before they are in view, and let go of when they are far off. `sudden` makes all that is in sight at once, for when the player is put somewhere.
- **Shaders** are the hitch one feels: the first of a kind takes 15 to 100 ms. `rehearse` in `diorama.ts` draws one of each kind, unseen, in the second picture of the open. A new kind of material in the open (another mix of map, alphaTest, transparent, side, blending, instanced or not) wants a line there; without one it works and is felt once. **Never add or remove a light in a place that is there already**, nor hide it: every shader is made anew. Set its `intensity` to 0. How much something shines is a uniform (`shining`), so any amount is one shader.
- **What the graphics card has, the page lets go of** (`fleeting` in `src/render/three.ts`, `Kit.add` does it): a geometry's normals, colors and so on are gone after the first drawing. Give `fleeting(g, true)`, or `Kit.add` a site, to what is pointed at, and don't read or change the arrays of others afterwards. If the card is lost, `anew` makes all of it again.
- **Pictures of people** not seen for a minute go once there are 1,500 (`SPRITES`).
- **The first load** is the menu alone (268 KB, before 2,660 KB): the game (`Play`) and the packs are fetched as soon as the menu stands. Keep `src/ui/App.tsx` and `src/ui/menu` from importing the world, `three` or the cards' pictures. If a file of an older build is gone (`vite:preloadError`), the page loads again.
- **From one address**: `MTGWorld.Server` serves the built page from its `wwwroot` (`--webroot` says otherwise; what is under `/app` is kept for good by the browser, the page itself is asked for each time). It is published as the Windows service `MTGWorld` after every change (`MTGWorld.Server/Service/publish.ps1`; `MTGWorld.Server/Service/README.md` has all of it, playing from elsewhere through Cloudflare too): http://localhost:5395 here, and a port of its own for the tunnel. An open page loads itself anew when another build answers and goes on in the same game (`src/renew.ts`).
- **Whose game it is** (`WorldPlayer.UserId`, `MTGWorld.Server/Access/`): from elsewhere one is known by the address Cloudflare Access says, gets an account with the first visit (the owner can keep somebody out on the menu, Users), and has only the games one began; null is whoever sits at this computer, who needs none. What is asked under `/api/world/players/{id}` is checked in one place, so a module does nothing for it but call the game `id`; the duel hub offers only what is in the list of `SeatGuard`.
- **Measuring**: frame gaps in a shared Chrome say little, as a tab in the background gets one frame a second; time `game.advance` with a `readPixels` after it instead.
- **Open**: every return to the menu and into a game again leaves about 110 nodes behind (before: about 2,300), small canvases that something still holds; the heap grows by about 0.4 MB a time.

### Screens and what stands at the edge

- **Styles.** Every stylesheet is on the page once it has been loaded, so each begins its selectors with a root of its own screens (`.store .slip`, not `.slip`). Shared on purpose: `index.css`, `cards/cards.css`, `cards/copies.css`, `cards/copies/worn.css`. `tests/styles.test.ts` lists each sheet's roots and fails on a selector without one, a root styled in two sheets, keyframes with one name, and an animation that isn't there.
- **The edge of the screen** is one box (`.edge` in `index.css`) with a bar, a column left and right, news at the top, and the prompt below. Widgets put themselves into it with `<Edge side="...">` (`src/ui/Edge.tsx`) and share one look. Of the news in a column only the latest is up. It is laid out for 1280 by 720 and more, and is hidden while a screen is open.
- **Under a screen the world stands still** (`Game.shade`): it is drawn once, and again only after a change of size or place. Screens open at once and whole, without fading in.
- **Names** over people and places are written nearest first (`Overlay.spell`): one that would lie over another goes up, clear of it, or is left out.

## The server's parts

- **A subsystem is a file, not an edit.** A class that implements `IWorldModule` (`MTGWorld.Server/Modules.cs`) is found by itself: `Key`, `Tables` (SQL that makes its tables, each `World…` with a foreign key to WorldPlayer "on delete cascade"), `Map` (addresses under `/api/world`), `View(player)` (its part of `PlayerView.Parts`, `parts` in the client) and `On(deed)` (called after a deed is committed). Its constructor may ask for WorldStore, WorldGame, Market, Ledger, ICalendar, Printings, CardPool or Duels, but mustn't touch the database.
- **`store.Together(w => ...)`** is one transaction; throwing undoes it. On `Work`: `Coins`, `Gain(player, new NewCopy(name, how, from, set, foil, wear))`, `Take(player, copyId, kind)`, `Copies`, `Note` (the book of trades), `Deed`, `State`/`Put`, `Released`/`Release`, and `Execute`/`Query`/`Single`/`Scalar` for one's own tables. `game.Now(player)` is the view to answer with.
- **The ledger** (`Ledger.cs`, table WorldDeed) has every deed by kind and subject with details in json; the kinds are listed at `Deed`. `Count`, `First`, `Latest`, `Tallies`, and `Duels` (met, won and lost by creature).
- **State** (table WorldState): `world.save(key, value)` in the client, `player.state` as a game is opened. `released` is the server's own key.
- **Cards are things** (table WorldCopy). All numbers of wear, grades, sleeves and foils are in `Condition.cs`. A duel is played with the best copies carried, those in sleeves first; one from wear 50 on stays out unless sleeved. A game from before this is moved over once, when it is opened (`WorldStore.Move`), with Ice Age as its latest set; WorldCard is left as it was.
- **Only what is out turns up** in shops, finds and starting cards. Cards worth 400 or more turn up a sixth as often as others of their rarity (`Market.Precious`), since Alpha's rares are few and nine of them are the most powerful cards there are.

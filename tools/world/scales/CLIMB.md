# The climb, weighed

How a player who grows fares against the roads and the guardians, measured on December 25 with the numbers as they are in `Balance.cs`, `Pay.cs`, `Pack.cs`, `Guardians/` and `Rivals/`. Shares are in percent, ± two standard errors. The error goes by how much the twenty players differ from one another, not only by how many games there were.

## The players

Twenty players, four with each starter deck, each play until they have won 200 duels (6,524 duels, all really played).

| duels won | duels | guardians beaten (least to most) | strength sought | coins | cards |
|---|---|---|---|---|---|
| 0 | 0 | 0 | 1.0 | 200 | 37 |
| 10 | 14 | 0.4 (0-1) | 1.6 | 493 | 52 |
| 25 | 37 | 1.1 (0-3) | 2.2 | 678 | 82 |
| 50 | 75 | 3.0 (0-5) | 2.9 | 1,240 | 157 |
| 100 | 154 | 6.0 (2-9) | 3.9 | 2,787 | 320 |
| 200 | 326 | 11.0 (8-14) | 3.8 | 5,549 | 692 |

**After a hundred duels** a player has won 67, been paid 3,494 coins for them, opened 12 packs that were bought, and has 1,867 coins and 215 cards. What duels pay comes to the price of a first pack of Alpha (430) after 11 wins, not counting the 200 coins one begins with.

## How often they win

11,051 games. *Yardstick* is the same for everybody: creatures of Alpha of strength 3 and 4, with no towns' help, so it shows the deck alone. *Near* is the roads near home, 1 to 5 creatures of that strength among all that are out, *guardian* one they could walk up to next.

| duels won | yardstick | near | 1 | 2 | 3 | 4 | 5 | guardian |
|---|---|---|---|---|---|---|---|---|
| 0 | 55 ±7 | 72 ±8 | 94 ±3 | 78 ±6 | 61 ±6 | 50 ±7 | 23 ±6 | 24 ±6 |
| 10 | 58 ±7 | 74 ±7 | 93 ±4 | 79 ±6 | 62 ±7 | 55 ±7 | 28 ±7 | 29 ±6 |
| 25 | 56 ±8 | 72 ±6 | 88 ±4 | 77 ±6 | 62 ±8 | 55 ±9 | 37 ±8 | 34 ±8 |
| 50 | 54 ±7 | 76 ±6 | 88 ±7 | 83 ±5 | 73 ±7 | 59 ±9 | 39 ±8 | 36 ±7 |
| 100 | 59 ±9 | 85 ±5 | 94 ±3 | 87 ±4 | 77 ±9 | 61 ±8 | 47 ±8 | 32 ±6 |
| 200 | 55 ±7 | 71 ±7 | 80 ±12 | 76 ±7 | 62 ±7 | 60 ±8 | 41 ±9 | 20 ±6 |

These games were played with one card more from the towns. The second card (from three towns on) and less life for Marshal Reveille and Gormagog came after them. Played again with those (10,272 games), no number moved by more than its error: the guardian column read 24, 29, 33, 33, 31, 18.

The guardians by the time of the game, all of them that the players could walk up to, with everything as it is now (2,455 games):

| | early (under 4 sets) | middle (4 to 8) | late (9 and more) |
|---|---|---|---|
| all | 31 ±4 | 34 ±6 | 20 ±6 |
| hardest | Quorum 12 ±9, Nana 19 ±10 | Ottoline 24 ±17, Quercus 27 ±15 | Rex Tacet 2 ±6, Gormagog 2 ±7, Reveille 11 ±10 |
| easiest | Lintel 49 ±12, Ottoline 46 ±10 | Lintel 50 ±19, Brimble 46 ±13 | Quercus 70 ±26, Nana 50 ±32 |

## What it says

- **The start** is a little easier than was wanted: 72 of a hundred near home, not sixty. The levers (eight life, a creature's life) are settled, so it was left.
- **The guardian that is next** falls to a deck of its stage about one time in three through the first nine sets, where four in ten was wanted; that is near enough that a person makes up the rest. **The late ones are still too hard**, Rex Tacet and Gormagog above all: their life is as low as it goes (`Balance.Sides` takes off ten at most), so what is left to change is what they begin with or their decks.
- **No walk-over, but the decks hardly get better by themselves.** The yardstick stays where it is from the first duel to the two hundredth. What carries a player is the towns' life and cards. Either the bots can't use better cards, or the rule by which the players build is too simple; the two can't be told apart here. A person who builds with care should climb faster.
- **Coins pile up** after some fifty wins; packs, one's own shop and the tables are there to take them, but these players only buy cards and packs.
- **Nobody is burned out at once.** Against the starters no creature tried wins by the second turn of each side more than two times in a hundred. By the third it is one duel in a hundred in Alpha (761 games). Fast decks of later sets do it more often: Phyrexian Negator 18 of 86, Selenia 16, Serendib Efreet, Grim Lavamancer and Maraxus 12 each. That is starters against creatures met much later.
- **Second decks** (`Rivals/Learned.cs`) are more than one strength harder: starters beat them 58, 41, 37 and 23 of a hundred at strengths 2 to 5, and first decks of those strengths 81, 70, 54 and 25. That was before the burn was cut.

## How sure it is

Both sides are played by the simple bots, and they are the weak point. **A player who looks ahead wins more:** with `--real` (32 rollouts for the player, the game's own bots for the creatures) the starters won 88 of a hundred against Alpha's creatures (72 to 95; only 32 games), where the simple bots won 64 (60 to 67). Take the tables for how things compare, not for what a good player will meet: for one, the roads may be too easy.

The players don't draft, hunt bounties, open chests, trade or keep a shop, and they get a town's friendship every 25 wins, which is a guess. Whoever has 200 wins has beaten the easier guardians, so the last column at 200 is about those that are left.

## Again

From the repository's root, after `dotnet build -c Release tools/world/scales`:

    dotnet run -c Release --project tools/world/scales -- --threads 12 --seconds 480 --grow climb.json
    dotnet run -c Release --project tools/world/scales -- --threads 12 --seconds 280 --climb climb.json
    dotnet run -c Release --project tools/world/scales -- --threads 12 --seconds 260 --climb climb.json guardians

Some six, five and five minutes on a machine that is half free; a busy one plays a tenth as many games, and the errors say so. Setting `DOTNET_GCgen0size=0x8000000` helps. Waylayers are weighed with `--waylayers 0`, second decks with `--learned`, and `--write games.csv` gives every game's length.

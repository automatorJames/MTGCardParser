# Draft decks from 17Lands data

Makes the "DSK Curated" and "BLB Curated" decks: real decks of good drafters, one per color pair, for training the bot and playing against it. A real deck is the surest answer to "what does a good drafter at a table of eight end up with?", so nothing is invented.

The data is 17Lands' public Premier Draft game file (CC BY 4.0, attribution to 17Lands), a row per game with the deck played. For DSK it was read from the copy at `huggingface.co/datasets/unclemusclez/17LandsDSK` (3 GB, 1,011,949 games of 173,545 drafts, 24 September to 28 October 2024). For BLB it was 17Lands' own file (69 MB packed, read as it is; 931,230 games of 160,150 drafts, 30 July to 3 September 2024); they are listed at `https://www.17lands.com/api/public_datasets`.

Set `DRAFT_SET` to the set's code (`dsk` if not given) and `DRAFT_WORK` to a work folder holding the file and `pool.json` (the duel service's `/api/pool`), then run in order with Python (pandas and numpy):

| Script | What |
|---|---|
| `load.py game.csv` | Packs decks, cards seen and results into the work folder (half a minute) |
| `pick.py` | Per pair, for drafters with at least 100 games and a 58% win rate: how the pair and its cards did, and which decks fit the rules: two colors with no splash, 40 cards, 16 or 17 lands, one or two rares or mythics besides lands, at most three of a card |
| `choose.py` | The best four candidates per pair: cards better than about two in three of the pair's decks (but not the top 7%), and as typical of the pair as can be |
| `final.py` | The ten chosen by hand from those (winning records, no rare in two decks), as `decks.json`; the choices stand in it, by set |
| `save.py` | Saves them in the duel client through the service; decks already there are left alone |
| `txt.py <repo>` | Writes them to `decks/<set>` for the arena (`decks=dsk`) |

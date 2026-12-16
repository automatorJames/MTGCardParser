# Duel GUI: design and plan

A browser duel screen for playing the engine by hand: pick a net deck for yourself and one for a bot, play a game or a best-of-three match, and keep every game's log for replay and training. MTGO's duel screen is the reference for layout and interaction, not a target to clone. The duel is built as a self-contained client module so the larger browser game (the Shandalar-style RPG) can mount it when a battle starts.

## Decisions (2026-12-03)

| Question | Decision |
| --- | --- |
| Stack | ASP.NET Core (net10) server holds the authoritative game; React + TypeScript + Vite client over SignalR. Not Blazor: the engine is allocation-heavy and the bots search on many cores, which WASM can't match, and server-side hidden information is what multiplayer needs anyway. |
| Card drawing | Our own CSS frame around Scryfall art crops on the board and in hand (live characteristics, current Oracle text); the full card scan in the hover/zoom preview. |
| Art | One printing per card: the original printing (first paper, non-promo, non-digital), both faces of two-faced cards. Art crop + large JPG (672×936). Kept outside git in a configurable folder (default `%LocalAppData%/MTGDuel/assets`). |
| Priority | MTGO-style stops on the phase bar (yours and the opponent's turn), sensible defaults, F2/F4/F6-like hotkeys; priority without a stop is passed for you. |
| Mana | Auto-pay, plus clicking mana sources to float mana first (the payment spends the pool). |
| Bots | Every agent selectable with its main settings; fair play only (no cheat switches in v1). |
| v1 scope | Mulligans, replay viewer, best-of-three with sideboarding, chess clocks. |
| Logs | One JSONL per game: replay core (seed, decks, agents, engine commit, every decision answer) plus each decision's observation (what the deciding seat could see), its legal options, the choice and the time taken, and the event stream. |
| Diagnostics | Skipped-effect flags, a reveal-all debug toggle, a bot reasoning panel, a game log panel. |
| Decks | Net decks whose every card runs (as the arena uses), grouped by format and archetype, plus pasting a decklist checked the same way. |
| Layout | MTGO's structure, refined: left rail (avatar, life, clock, zone counts, prompt, preview), opponent's battlefield above yours, phase bar, hand at the bottom; rows for lands / creatures / other, stacked identical lands, target and combat arrows, a stack panel, hover zoom. |
| Networking | Seats and per-seat views from day one (two tabs could play each other); no accounts or lobbies yet. |
| Embedding | The duel UI is a package-like module (`DuelView` + a transport interface); the RPG will be a separate app on the same server that mounts it. |

## Art and card data

Source: Scryfall. Its API wants a `User-Agent` and `Accept` header; bulk files are listed at `https://api.scryfall.com/bulk-data` (`default_cards` is every English printing, ~80 MB). Images come from `cards.scryfall.io`; we download politely (a handful of requests at a time, resumable, skipping files we already have).

Policy note: Wizards' Fan Content Policy covers *published* fan content and excludes using its IP in other games, even free ones. This tool is private (not published or distributed), which is the basis for using the art here; anything we ever ship publicly would need the art question revisited. Scryfall's guidelines ask that the artist be credited and images not be paywalled; the zoom preview shows the artist.

`tools/sync_card_art.py <rules.jsonl> [vanilla.jsonl] [--root DIR]`:
1. Reads the corpus's card names (the engine's rules file plus the vanilla cards).
2. Downloads `default_cards`, groups printings by Oracle id and picks each card's original printing: earliest `released_at` among paper, non-promo, non-digital printings, skipping funny/token/memorabilia set types; falls back to any printing with images.
3. Downloads `art_crop` and `large` for each face to `art/<scryfall-id>[-b].jpg` and `scans/<scryfall-id>[-b].jpg`.
4. Writes `catalog.json`: card name → set, collector number, artist, and per face: name, mana cost, type line, Oracle text, power, toughness, loyalty, colors, art and scan paths. Also downloads the mana/symbol SVGs (`/symbology`).

The client draws text from the catalog (current Oracle text) and live values (P/T, types, counters, tapped, damage) from the game view; the engine's rules come from `rules.jsonl` as always.

## Server: `MTGDuel.Server`

References MTGEngine.Core and MTGEngine.Agents; changes to the engine stay additive (another agent works on Game/GameState for the bots).

- **Settings**: rules file (default `forge-study/lower-r15/rules.jsonl`), decks folder, assets root, logs folder (`%LocalAppData%/MTGDuel/games`).
- **DeckCatalog**: the net-deck loader (same runnable test as ConsoleUtility's `NetDecks`, duplicated for now so the server doesn't depend on ConsoleUtility; fold together later), deck parsing for pasted lists.
- **Session / Match**: a match of one or three games between two seats, each seat a human connection or a bot. Each game runs on its own thread (the engine is synchronous); the match handles play/draw, sideboarding between games and the score.
- **HumanSeat : IDecisionMaker**: `Decide` applies the seat's stops (passing a `ChooseAction` when no stop applies and nothing new is on the stack), otherwise publishes the decision to the seat's connections and blocks until an answer comes back (or the clock runs out, or the player concedes).
- **BotSeat**: wraps an agent, reports thinking time to the clock, and collects whatever reasoning the agent exposes for the reasoning panel (an optional `IExplains` interface the agents can implement over time).
- **ViewProjector**: `GameState` → `SeatView` for one seat: players (life, poison, counters, zone sizes, mana pool, clock), visible objects (characteristics from `Characteristics.Of`: name, P/T, types, counters, damage, tapped, attached, attacking/blocking, face-down), the stack, turn/step/priority, combat. Hidden objects stay ids only. The reveal-all debug toggle sends the full view.
- **Decision DTOs**: each `Decision` becomes a seat-facing prompt with a sequence number; `ChooseAction`'s options are grouped by object so a click on a card maps to its actions.
- **GameLogWriter**: JSONL as described above; `GameEvent`s serialize with a type discriminator, cards by name.
- **Hub** (`/hubs/duel`): create a match, join a seat, answer a decision, set stops, concede, toggle debug; the server pushes views, decisions, log lines and results. HTTP endpoints serve deck lists, the catalog, art, and saved logs.

## Client: `MTGDuel.Client`

React + TypeScript + Vite; the built files are served by the server (dev: the Vite dev server proxies to it).

- `src/duel/`: the module the RPG will reuse. `DuelView` takes a `DuelTransport` (SignalR implementation; a replay implementation feeds recorded views). Holds the board, card component, prompts, stops, arrows, stack, log and clocks.
- `src/app/`: the shell: match setup (deck pickers, agent and settings, clocks, best-of), the replay browser and viewer.
- Card component: frame colour by colour/type, name and mana cost, art crop, type line, text box (symbols as SVGs, reminder text italic, font shrinks to fit), P/T or loyalty box (marked when modified), counters, damage, tapped rotation, summoning sickness, skipped-effect badge.
- Layout (2026-12-07 tweaks): MTGO's rail, with the opponent's panel at the top left, yours at the bottom left and the prompt between them, the card preview above the prompt; each battlefield in two centred rows (lands at the back, everything else in front) that shrink to fit and glide when cards come and go; the stack as cards over the right of the table; the hand pane's height dragged by a splitter and kept in localStorage (`mtgduel.handHeight`).
- Mana: casting pays automatically, from the pool first. A human can also tap sources by hand first: the engine offers `TapForMana` actions to the players in `Game.TapsForManaByHand` (human seats; recorded in the log header so replays line up). Lands that can only tap for mana aren't lit up as playable, they just take the click.
- Interaction: click a card for its single action, or choose from a menu when it has several; targeting mode highlights candidates and confirms at min..max; attackers and blockers by click (blocker then attacker), with arrows; yes/no, choose-one and number prompts in the left rail's prompt box; hotkeys for pass and pass-until.

## Running it

- Server: `dotnet run --project MTGDuel.Server` serves http://localhost:5380 (5280 is taken by ChessTrainer on this machine). It loads the rules file and the net decks at startup and serves the built client from `wwwroot` (gitignored).
- Client: `npm install` then `npm run build` in `MTGDuel.Client` builds into the server's `wwwroot`. For development, `npm run dev` serves on http://localhost:5381 with hot reload and proxies `/api`, `/assets` and `/hubs` to the server.
- Art: `python tools/sync_card_art.py <rules.jsonl> decks/vanilla.jsonl` fills `%LocalAppData%/MTGDuel/assets`; it resumes where it left off.
- Driving the page from a script: `node MTGDuel.Client/scripts/cdp.mjs goto|eval|click|key|shot ...` against a Chrome started with `--remote-debugging-port=9333` (headless works), for checks and screenshots without a person at the browser.

## Playtesting (2026-12-15)

| Question | Decision |
| --- | --- |
| Decks | Players build named decks from every card the engine can run (the corpus's pinned exceptions can't, so they're not offered). Any number of cards for now; at most four of each, except basic lands and cards that say "a deck can have any number / up to N cards named …". A deck that breaks a rule still saves (work in progress) with its problems listed, but can't be played. Either seat plays a saved deck, chosen at setup ("My decks"). |
| Deck builder | Modeled on MTGO's editor, built as the foundation of the shipped one (`src/decks/`, pure logic apart from components): filters on the left (name search as you type, color with any/all/exactly/only, type and supertype, rarity, mana value, set with every printing counted, sort), the collection as card images over the deck as piles by mana value (lands last, sideboard beside), the hovered card and the deck as a grouped list with a curve on the right. Click adds, shift-click to the sideboard, right-click removes; undo/redo; Ctrl+S; the draft survives a reload. |
| Builder details (2026-12-16) | Sets are chips (their codes), any number, added from a searchable dropdown that widens over the collection into an aligned table, newest first: year, name, code, runnable cards, set type; a card printed in any chosen set shows. One undo history covers deck edits and filter changes (a run of keystrokes in the search is one step; Ctrl+Z works in the search boxes). "Add basic lands" sets the main deck's basics MTGO-style: land share 28% + 4.5 points per mana of average mana value (kept to 33-45%), split across colors by the colored symbols in the spells' costs (hybrid shared, every color used gets one), other lands kept and counted, Wastes for a colorless deck. Export is disabled while the deck has problems, with them as its tooltip (no problems box). The right pane is 450px for a larger preview. No ellipses on controls. `npm test` runs the deck logic's tests (`tests/`, Node's runner). |
| Card art printings (2026-12-16) | Every printing's art is downloaded (sync_card_art.py lists them as each catalog entry's "versions" and fetches their art crops and scans; about 80,000 printings). A deck entry may name a printing as `set:number` ("m10:146"), readable and the same as a decklist's "(M10) 146"; saved decks keep it (a reference the card doesn't have is dropped), export writes it Arena's way, import reads it from "(M10) 146", "[M10:146]" or "\| M10 \| 146". With sets chosen in the builder each card shows its newest printing among them (the set's plain one), and a card added from there takes that printing; each deck list line's Art button picks any printing or the default. In a game, the owner's deck's printing shows on their cards. `/api/printings` sends every card's printings compactly (0.7 MB compressed); `/api/art/{set}/{number}/{art\|scan}?face=n` serves the image, or the card's default art while that printing isn't downloaded. |
| Debug decks | A debug match plays any deck: no copy limits or minimum size, every net deck offered, and cards the engine can't run left out (it has no rules for them). What keeps a deck from normal play shows quietly under its totals in the builder and beside it at setup. |
| Builder lasso and land art (2026-12-16) | Dragging a rectangle in the deck piles (starting anywhere, cards included; past 5px it's a lasso, not a click) picks every copy it touches — a copy under others by its visible name bar; shift adds to the picks. A click, shift-click or right-click on a picked card then removes, moves to the other board, or adds one more of each card picked; so do the bar's buttons, and Delete; one undo takes the whole batch back; Escape or a click on empty space lets the picks go. "Add basic lands" with sets filtered gives the basics the newest of those sets' plain printing (an older chosen set where the newest printed none); without a set filter a basic keeps the art the deck had for it. |
| Import | Forgiving: counts before or after the name in any common form, bullets and numbering, set/collector suffixes, section headers, `SB:` prefixes, Arena's About block, MTGO's blank-line sideboard; names match loosely (case, accents, punctuation, either half of a split card); unknown lines come back with suggestions the player can click. |
| Recording | Every game was already logged (header, every decision with what the decider saw, the event stream) and replays exactly. A debug match also logs the whole state (nothing hidden) at each human decision. |
| Report kinds | Every report is one of three kinds, chosen by the player (nothing preselected; Alt+1/2/3), and the server refuses anything else: **Engine bug** (the rules went wrong: a card did the wrong thing, something legal was refused or something illegal allowed), **Bot play** (a decision to improve, e.g. an instant cast in its own main phase for no reason) and **Duel interface** (the screen showed or asked something wrongly, was confusing, or can't do something it should). Stored as `category`: `engine`, `bot` or `interface`. |
| Bug reports | In a debug match the duel screen offers 🐞 / F8: kind, title, description. The server saves the player's words, what the screen knew (hovered card, selection, prompt), the exact position (decision and event counts), the whole state, the reporter's view and prompt, recent log lines and events, and a copy of the log so far. The saved-games page lists reports; opening one replays its game to the moment it was filed. |
| Choosing targets | While a spell or ability is being targeted, everything that can't be chosen dims (battlefield, stack, hand) so the candidates stand out; the card being cast stays lit. A spell or ability on the stack is clicked as a target like any card. Targets of a spell being cast or an ability being activated from priority can be backed out of with Cancel or Escape (the engine's ChooseTargets.Cancelable: nothing has happened yet, the player keeps priority, and a backed-out action isn't a stall); a trigger's targets, or a spell an effect casts, can't. |
| Choice tray | Candidates the table doesn't show (the top of a library being looked at, a graveyard, exile, an opponent's revealed hand) appear in a tray over the middle of the table, labelled with where they are; "hide" uncovers the table. The engine shows the chooser such cards before asking (a look, logged as "You looked at: …"; the opponent reads only how many). |
| Card motion | Only mechanical motion: a card taps by turning in place, and steps forward to attack or block. Nothing glides when the layout changes. Each battlefield half keeps room at the middle of the table for a card stepping forward with its outline. The stack sits on the left, as on MTGO. Summoning sickness is a spiral over the middle of the art. |
| Remembered settings | The player's stops (and the two stop options) and the playmat brightness are kept in the browser; a new match starts with the stops set last. |
| Playmats | Two dark shades, a quiet frame around the half whose player has priority, and a brightness slider in ⚙ (an overlay: black below 100%, white above). |
| Forced choices | A choice of targets with only one answer (the lone attacker a trigger must target, all the cards when all must be chosen) is made for the player; not one they may back out of. |
| Scry and surveil | Each card in the tray says where it goes as it stands ("Stays on top", "Into your graveyard", "To the bottom"); the prompt says what a click does. |
| Big preview | Left and right held together on a card, pressed in either order, show its scan large beside the pointer until both are released, in either order; nothing else follows (no click, no context menu). Mouse events, not pointer events: the second button of a chord fires no pointerdown. Right-click's browser menu is off in the duel. |
| Debug peek | In a debug match the bot's ✋ opens its hand (reveal-all while the viewer is open; the view is resent at once). |
| Report dialog | Opens centred, drags by its title, ignores clicks outside, and asks before discarding written words (Cancel or Escape). A report can be filed after the game ends. |
| Tapping | Paying taps the lands that leave the most colors untapped (the engine's choice, so bots benefit too). A land tapped by hand can be clicked again (or Ctrl+Z, the last one) to untap it while its mana is unspent, in the same priority, if tapping set nothing off. With no land to untap, Ctrl+Z in a debug match takes the game back (see Undo). |
| Two-faced casts | A cast names the half it casts (a room's door, a split card's half, an adventure, a modal back face); a room's unlock reads "Unlock <door>" and is offered on the room. |
| Log snapshots | The client keeps the last 400 views, each with the last log line before it; hovering a log line draws the board, hands, stack and players as they were just after it, under an "As it was: …" banner. Leaving the log shows the game as it is. |
| Report history | "Past reports ▾" in the report dialog lists every report (filed, kind, title, status). One picked fills the dialog read-only; ✎ Edit makes it editable, with its status: Open, Reopened (offered for a closed report, with an optional note on why it isn't addressed), Addressed, or Not a bug (looked into; nothing to change). Editing a closed report defaults it to Reopened. Save changes updates the file (PUT /api/reports/{file}); leaving a closed status keeps its resolution under "history". POST /api/reports/{file}/status sets a status with a resolution (or, reopening, a note). |
| Undo (debug) | Ctrl+Z in a debug match takes the game back to before the player's last decision of their own (a pass counts; one made for them doesn't), undoing what the bot did since. The server records every answer in the game; undoing starts the same game again from its seed and replays the answers up to that one, unseen, then asks the player again. Bots think afresh from there. The game's log file is rewritten and the client's log is sent again from its first line. Repeated Ctrl+Z steps further back. |
| Options name cards | An option never shows an object's number: a face-down permanent is turned up by name with its printed cost ("Turn Grizzly Bears face up ({1}{G})"), offered on the card itself. Pointing at an option dims every other card. |
| Two-halved cards | Clicking a card with two halves that can be cast (split, room, adventure, modal) always shows both, each with its cost; a half that can't be cast now is listed dimmed and can't be chosen. Pointing at a half previews that face. |
| Passing priority | "Pass priority whenever I can't do anything" (⚙, kept in the browser) passes for the player at any priority with nothing to do but pass, including right after they act (a Plains with no one-mana spell ends their turn). |
| Stack pauses (2026-12-16) | The screen holds 700 ms (`BotActionDelayMs`) after the bot plays a land, attacks, blocks, or puts a spell or ability on the stack. "Don't pause on the bot's spells I can't answer" (⚙, kept in the browser, off by default) drops the hold for the stack: the bot's spell just resolves and its permanent flashes in. Where the player could respond, their priority prompt stops on it anyway, so nothing answerable is skipped; lands and combat still hold. |
| Fourth playtest batch (2026-12-16) | Hovering a cast option of a split card or Room shows only that half in the preview, upright (the scan turned a quarter clockwise and cut to the half; aftermath cards show whole). Lands of one name stay in one pile tapped or not, the tapped ones sideways behind the untapped, each a step to the right so every card's sliver shows; tapping no longer moves a land out of its pile. A card exiled until its exiler leaves the battlefield (`LinkedExile`, sent as the exiler's `holding`) rides under the exiler dimmed, like an attachment, until it returns. Target prompts are worded from the card: what may be chosen and what for ("Choose a creature you control to enchant", "Choose a nonland permanent an opponent controls to exile"). The lone legal target of a spell being cast is picked for the player when the card says whose it must be ("enchant creature you control"); a plain "target creature" with one candidate is still asked. |
| Fifth playtest batch (2026-12-16) | The log: each line carries its step, its targets and its card names (`LogLine.Step`, `Targets`, `Cards`; the step followed through the event stream, as a batch is formatted after the fact). Hovering a line outlines its step on the phase bar and, for a line that targets, draws an arrow from what targeted to each target and dims everything else. Players (you green, the opponent red), cards, zones and amounts are coloured (`logText.ts`); a search box keeps the lines containing what's typed, offering the log's card names. Enter does the default thing asked of every prompt: pass, keep the hand, yes, done, attack or block as chosen, a lone choice. The blocking preview's "→ life" is as big as the life total. |
| Blocking preview | While declaring blockers, the defender's life shows "→ N", what it would be after combat with the blocks as they stand, and every creature in a fight shows the damage it would take (red when lethal). Power, double strike, trample and deathtouch are counted; first strike killing first and prevention aren't. |
| Settings | The ⚙ panel closes on a press outside it or Escape. |

Files: `MTGDuel.Server/Cards/CardPool.cs` (`/api/pool`), `Decks/UserDecks.cs` (`/api/mydecks`), `Decks/DeckText.cs` (`/api/import`), `Logs/BugReports.cs` (`/api/reports`, hub `ReportBug`); `MTGDuel.Client/src/decks/`, `src/duel/components/BugReport.tsx`. Folders (settings `UserDecksFolder`, `ReportsFolder`): `%LocalAppData%/MTGDuel/decks` and `.../reports`. The pool's sets and mana values come from `catalog.json`; after an art sync, `python tools/sync_card_art.py <rules.jsonl> decks/vanilla.jsonl --offline` rebuilds it (and `sets.json`) from the cached bulk file without downloading.

## Replay

A log replays two ways: run the engine again with the recorded answers (exact, needs a compatible engine), or step through the stored observations (always works, shows one seat's view). The viewer steps forwards and back by decision or by event batch.

## Milestones

1. Plan (this file); art sync tool and catalog (runs in the background).
2. Server skeleton: settings, deck catalog, a game with a human seat and a bot, view projection, hub, log writer.
3. Client skeleton: setup screen, duel layout, card component, every decision kind, stops and hotkeys.
4. Mulligans, clocks, game log panel, skipped-effect flags, reveal-all.
5. Replay viewer.
6. Best-of-three and sideboarding.
7. Bot reasoning panel; arrows and animation polish.

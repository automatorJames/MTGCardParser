# Overworld

The overworld of the Shandalar-style RPG: walking, mobs and places, with no duels, trading or saving yet. A duel is to begin wherever the game now says "a duel would begin here".

It is drawn as an HD-2D diorama: pixel-art sprites standing in a lit 3D scene (three.js). Two other styles were tried, a 2D pixel isometric and a low-poly isometric; they are in git at `9c966b87`.

## Run

```
cd MTGWorld.Client
npm install
npm run dev      # http://localhost:5391
npm test
```

It needs no server. `?play&color=0..4&seed=N` skips the menu (colors are in the order white, blue, black, red, green).

The game is played with the mouse. Walking by keyboard or gamepad was taken out on purpose, to get the mouse right first; it is to come back.

| | Mouse | Key that does the same |
|---|---|---|
| Walk | The player follows the cursor: slower near it, and not at all under it | |
| Strike; enter or challenge what one stands before | Left button. A mob within reach is struck first. | F strikes, E enters |
| Jump | Right button | Space |
| Dash | Middle button | Shift |
| Zoom, camera, map, help, menu | Wheel | V, M, H, Esc |

A dash is a quarter faster than a walk for a second and a half, and takes six to refill; the bar under the player's feet is there only until it has.

## Mobs

What a mob is like is data, in `src/world/mobs.ts`; `src/world/sim.ts` reads it and acts. Every mob has a strength (its deck and how well it plays it), a life total, a size that follows from its life (`sizeOf`), a pace, a poise and a behavior:

| Behavior | What it does |
|---|---|
| `roam` | Wanders, and gives chase. Some kinds are a little faster than the player, some far slower. |
| `guard` | Never leaves its post before a keep, a dungeon or a ring of stones. It fights when challenged. |
| `ambush` | Lies hidden beside a road, in a plant or stone that stirs now and then; then it bursts out, too fast to outrun and not to be knocked back. |
| `flee` | Rare. Carries loot and runs from the player, always a little faster, and more so the better the loot (`LOOT`). But it stops to look back and quake, and it trips. |

**Pace** is the mob's own pace multiplied by every rule in `PACE_RULES`: the footing, being tired, being off its own color of land. What else chase speed should depend on isn't decided; a new cause is a new rule there, and whatever it needs to know goes into `PaceContext`.

**A blow** throws back and stuns by as much as the mob lacks poise, never harms, and can't be repeated until the mob has had a moment to recover.

**Barriers** (`Hurdle` in `area.ts`) lie across roads: walls, logs and fences, which can be stood on, and pits and missing bridge planks, which can't. Falling in sets one back where one jumped from. Most mobs can't cross them; goblins, elves, wolves and ambushers can.

## Decisions

| Question | Decision |
|---|---|
| Style | The HD-2D diorama (2026-12-24, out of three) |
| Scale | Hybrid: an abstract overworld where a town is a landmark, and a true-scale scene inside each town |
| Time | Real time: mobs roam and give chase whether or not you move |
| Walking | Free in every direction |
| Geography | Patches of the five colors' land spread naturally over one continent; each color also has one large home region with its keep |
| Mood | Each color's land has its own |
| Size | A mob's size goes with its starting life total |
| Melee | Buys time to get away; it never destroys |
| Controls | The mouse alone for now, with nothing to hold down |
| Bloom | Only from lights and special things, never from a character for being pale |
| Meetings | While the overworld is being worked on, a dialog that closes itself after half a second (`MEETING` in `sim.ts`) |
| Audience, devices | The user and friends; desktop browsers |
| Art so far | All made in code |

## Light

Only what is marked with `shining` in `src/render/three.ts` blooms: windows, lamps, runes, the fire in cracks, and couriers with rare or mythic loot.

## How it is put together

- `src/world/`: the map, the towns, the mobs and the simulation, with no idea of how they are drawn.
- `src/render/`: the diorama. `src/overlay.ts` draws names, warnings and sparks flat over it.
- `src/art/`: palettes, sprites, tiles and models, all painted by code.
- `src/game.ts`: the loop that joins them to the input. `src/ui/` is the menu and the HUD, in React, so that the duel client's `DuelView` can be mounted here later.

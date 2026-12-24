# Overworld demos

Three quick, playable sketches of the overworld for the Shandalar-style RPG, made to choose an art style and a feel for walking. There is no fighting, trading or saving yet. The plan is to pick one style and build on it; the other two can then be deleted.

## Run

```
cd MTGWorld.Client
npm install
npm run dev      # http://localhost:5391
npm test
```

It needs no server. `?style=iso2d|iso3d|hd2d&color=0..4&seed=N` opens a style directly (colours are in the order white, blue, black, red, green).

| Key | |
|---|---|
| WASD, arrows, gamepad | Walk |
| Click / hold the mouse | Walk to a place / steer towards the pointer |
| E | Enter a town, leave it, try a door |
| 1, 2, 3 | Swap the style where you stand |
| V | Variations of the style (pixel size, cameras) |
| Q, R | Turn the camera (low-poly style only) |
| Wheel, M, H, Esc | Zoom, map, hide the help, menu |

## The styles

| | Drawn with | Good for | Costs |
|---|---|---|---|
| 1. Pixel isometric (`styles/iso2d.ts`) | 2D canvas | The most like Shandalar; runs anywhere | Every building needs its own isometric drawing; the camera can't turn; light is only a tint |
| 2. Low-poly isometric (`styles/iso3d.ts`) | three.js | The camera turns; one model serves every angle; real shadows | Characters need models and animation |
| 3. HD-2D diorama (`styles/hd2d.ts`) | three.js | The most atmosphere: light, glow, shallow focus | Sprites and models both; tall things hide what is behind them |

## Decisions (2026-12-24)

| Question | Decision |
|---|---|
| Scale | Hybrid: an abstract overworld where a town is a landmark, and a true-scale scene inside each town |
| Time | Real time: wanderers roam and give chase whether or not you move |
| Walking | Free in every direction, by keyboard, gamepad or mouse |
| Geography | Patches of the five colours' land spread naturally over one continent; each colour also has one large home region with its keep |
| Mood | Each colour's land has its own |
| Audience, devices | The user and friends; desktop browsers |
| Art in the demos | All made in code |

## How it is put together

- `src/world/`: the map, the towns and the simulation, with no idea of how they are drawn. All styles run the same one.
- `src/styles/`: one file for each style, behind the `StyleView` interface in `view.ts`.
- `src/art/`: palettes, sprites, tiles, buildings and models, all painted by code.
- `src/game.ts`: the loop that joins a simulation, a style and the input. `src/ui/` is the menu and the HUD, in React, so that the duel client's `DuelView` can be mounted here later.

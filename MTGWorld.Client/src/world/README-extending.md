# Adding to the overworld

Nearly everything new is a file of its own and one line in a list (an `index.ts`). Keep the lines one to a line, and don't edit `sim.ts`, `diorama.ts`, `overlay.ts`, `game.ts`, `App.tsx` or `Play.tsx`: if a list doesn't let you do something, add what is missing to the list's own interface.

Everything under `src/world` is the simulation: no three.js, no page, no `Math.random` (use `sim.random`), and only TypeScript that can be erased, as the tests run it with node. The rest reads it and never changes it. The lists in `world/` are functions, so that files may import one another: keep them so.

| List | What a line is | Its interface |
|---|---|---|
| `world/places` | what one does at a kind of site: prompt, reach, guard, `enter` | `Place` |
| `world/rooms` | an inside, and in `LEADS` which doors lead to it | `Plan`, `furnished()` |
| `world/systems` | something that goes on by itself | `System` |
| `world/props.ts` | a prop too big to jump | |
| `render/buildings` | what a kind of site looks like from outside | `Building` |
| `render/insides` | how a plan is drawn, if not just as it is told | `InsideKind` |
| `render/shows` | what is to be seen of a system | `Show` |
| `art/pieces`, `art/props`, `art/looks` | furniture; what grows or stands about; people and beasts that are no cards | `PieceArt`, `PropArt`, `LookArt` |
| `sound/noises` | what a happening sounds like | `Noises` |
| `ui/screens` | a screen over the world | `Screen` |
| `ui/asks` | who answers something the simulation asks of the page or the server | `Ask` |
| `ui/widgets` | something at the edge of the screen while one walks | `Widget` |

## A place

`world/places/landmark.ts`, then `landmark,` in `PLACES`, and its looks in `BUILDINGS`. The site itself comes from the map (`kind: 'landmark'`).

```ts
export const landmark: Place = {
  kind: 'landmark', tall: 3, reach: 1.5, mark: { small: 3, large: 4, fill: '#ffe08a' },
  prompt: (_, s) => `Look at ${s.name}`,
  enter: (sim, s) => { sim.notice = `${s.name}. It has seen better days.` },
}
// render/buildings/index.ts
{ kind: 'landmark', model: s => shrineModel(s.region) },
```

With `guard` someone stands before it in a new world, and with `held` there is no going in while they do. Without a line here a kind of site can be walked up to, and is "closed for now."

## A room

`world/rooms/inn.ts`, then `inn,` in `PLANS` and a line in `LEADS`, before the last. Pieces are found by name in `art/pieces`; a room of any size has walls. Only what is unlike this needs a line in `render/insides` (`FurnishedRoom` takes a shell of your own, pieces to leave out, and `more`, which moves things).

```ts
export const inn = furnished({
  name: 'inn', size: [15, 11], title: () => 'The Sleeping Bear',
  lamps: [{ x: 4, y: 4, up: 2 }, { x: 11, y: 6, up: 2 }],
  furniture: [
    { piece: 'bed', at: [12.5, 2.4], on: [12, 1, 13, 3], use: { name: 'Bed', verb: 'Sleep in', from: [11.4, 2.6], reach: 1.6, tall: 1.4, lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'sleep' }) } } },
    { piece: 'barrel', at: [2, 2], on: [1, 1, 2, 2] },
  ],
})
// LEADS
(door, sim) => door.id === 3 && sim.town !== null && 'inn',
```

`people` says who is in it, `lasting` keeps them as they were left, and `save` and `load` are for what a saved game should remember of it. An area with a `prize` and a piece named `chest` has a chest with a card in it, once.

## Names

What happens (`sim.happen`), what is asked (`ask`) and what is heard go by names that everybody shares: look whether yours is taken, in `src` and not only in your own file. Two noises or two asks of one name stop the page (`merged.ts`), and `tests/names.test.ts` says so before.

## A system and its show

`world/systems/fireflies.ts`, then `fireflies(),` in `makeSystems`. What it knows stands in the function that makes it, so that each game has its own.

```ts
export interface Fireflies extends System { all: { x: number; y: number }[] }
export function fireflies(): Fireflies {
  const me: Fireflies = {
    name: 'fireflies', all: [],
    step(sim, dt) {
      if (sim.area !== sim.world) { me.all = []; return }
      while (me.all.length < 12) me.all.push({ x: sim.player.x + sim.random() * 16 - 8, y: sim.player.y + sim.random() * 16 - 8 })
      for (const f of me.all) f.x += Math.sin(sim.time + f.y) * dt
      me.all = me.all.filter(f => Math.hypot(f.x - sim.player.x, f.y - sim.player.y) < 14)
    },
  }
  return me
}
```

`render/shows/fireflies.ts`, then `fireflies(),` in `makeShows`:

```ts
export const fireflies = (): Show => ({
  name: 'fireflies',
  overlay(sim, over, view) {
    over.g.fillStyle = '#ffe98a'
    for (const f of sim.system<Fireflies>('fireflies').all) { const p = view.project(f.x, f.y, 1); if (p) over.g.fillRect(p.x - 2, p.y - 2, 4, 4) }
  },
})
```

For solid things, `load` puts models into `kit.group` with `kit.add`, and `frame` moves them. A system also hears `met` (answer true and there is no duel), `parted`, `struck`, `entered`, `happened`, `dawn`, and `act`, the right button, with `prompt` for what it would do. Someone who thinks for themselves is an `Actor` with a `mind`. To happen is `sim.happen('splash', actor)` or `sim.happenAt(...)`, with any name you like: shows and `sound/noises` hear it.

## A screen

`ui/screens/sleep.tsx`, then `sleep,` in `SCREENS`. The world waits while it is open, and Escape closes it. It is opened by its button, if it has one, or from the simulation with `sim.wants.push({ kind: 'open', screen: 'sleep', with: ... })`.

```tsx
export const sleep: Screen = {
  name: 'sleep', show: () => true,
  component: ({ onClose }) => <div className="sheet"><p>You sleep like a log.</p><button onClick={onClose}>Get up</button></div>,
}
```

Without `show` it needs a player with cards. Make a large one `lazy(() => import(...))`.

A screen's stylesheet begins every selector with the class of the screen itself (`.sleep .bed`, never `.bed`), and its keyframes have names nobody else would think of: all the sheets are on the page together. `tests/styles.test.ts` holds them to it, and a new sheet has its line there with its roots. What several screens use is in `index.css` or `cards/cards.css`. While a screen is open the world beneath it is a still picture (`Game.shade`).

What stands at the edge of the screen is put there with `<Edge side="left">` (or `right`, `top`, `foot`): it takes its place in that column and has the look of the rest from `index.css`. What comes and goes again has the class `news` too.

## A prop, a piece, a look, a noise

```ts
// art/props/cairn.ts; if it can't be jumped, 'cairn' goes in world/props.ts too. All of a solid prop is of one skin
export const cairn: PropArt = { type: 'cairn', solid: () => { const m = new Model(); m.box(-0.4, 0, -0.4, 0.8, 0.4, 0.8, hex('#8a8a90'), 'brick'); m.box(-0.25, 0.4, -0.25, 0.5, 0.35, 0.5, hex('#9a9aa0'), 'brick'); return m } }
// art/looks/index.ts: then { look: 'robber' } does for any actor
{ look: 'robber', dressed: () => dress('#e0b08a', '#2a2020', '#2b2b38', '#8a2f2f', '#1d1d26', 'hood') },
// sound/noises/index.ts
hiccup: s => { s.tone({ from: 300, to: 620, long: 0.12, vol: 0.12 }) },
```

## What is remembered

`sim.snapshot()` and `new Sim(seed, color, world, { from, released })` go together, and the page does the keeping. A system is remembered by its `save` and `load`, a plan by its own. Whoever is one of a kind has a `post`, a name that stays the same (`keep/3`): once beaten they are in `sim.beaten`, and don't come back. `chartOf(sim).has(x, y)` says whether ground has been seen.

Something that is no part of the simulation is kept with `save(key, value)` and `load(key)` of `cards/state.ts`, for the player who is playing.

Creatures by set are in `mobs.ts` (`SETS`, `rivalsOut`): `sim.released` is the place of the latest set that is out, and `sim.release(n)` brings out another.

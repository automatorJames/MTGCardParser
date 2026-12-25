import type { Area, House } from '../../world/area.ts'
import { hash2, rng } from '../../world/rng.ts'
import { hex, type RGB } from '../pixels.ts'
import type { DoorKind, Pointed, Ridged, WindowKind } from './kit.ts'

// What each house of a town looks like: chosen for the whole town at once, so that no two in it are alike. How it is built is in build.ts.

/** The outline of a house. The first five are for those with a trade; the rest are for anybody, each land having its own. */
export type Form =
  | 'shop' | 'inn' | 'hall' | 'forge' | 'chapel' | 'front'
  | 'gable' | 'narrow' | 'long' | 'cross' | 'tower' | 'porch' | 'stair' | 'round' | 'crooked' | 'sunk' | 'stack'
  | 'hull' | 'stilts' | 'cap' | 'tree' | 'mill' | 'ribs' | 'tank' | 'drum'
/** What there is about it. */
export type Extra =
  | 'vine' | 'washing' | 'bench' | 'catflap' | 'logs' | 'vane' | 'bees' | 'barrels' | 'pots' | 'lantern' | 'ladder' | 'wheel' | 'cat' | 'stork' | 'pumpkins' | 'flag'
  | 'net' | 'buoys' | 'crow' | 'candles' | 'chilies' | 'embers' | 'toadstools' | 'birdhouses' | 'heather' | 'gnome' | 'skull' | 'jars' | 'cogs' | 'gauge' | 'crystal' | 'dish'
export interface Look {
  form: Form
  /** Which of several ways its form is built. */
  way: number
  wall: RGB; roof: RGB; door: RGB; bright: RGB
  ridged: Ridged; pointed: Pointed
  window: WindowKind; doorKind: DoorKind
  shutters: boolean; boxes: boolean
  extras: Extra[]
  /** What it is known by, if its door leads to more than a home, or who lives in it. */
  name: string; owner?: string
  seed: number
}

interface Manner { walls: string[]; roofs: string[]; doors: string[]; ridged: Ridged[]; pointed: Pointed[]; windows: WindowKind[]; doorKinds: DoorKind[]; homes: Form[]; extras: Extra[] }
const m = (walls: string, roofs: string, doors: string, ridged: string, pointed: string, windows: string, doorKinds: string, homes: string, extras: string): Manner => {
  const list = (s: string) => s.split(' ') as never[], colors = (s: string) => s.split(' ').map(c => `#${c}`)
  return { walls: colors(walls), roofs: colors(roofs), doors: colors(doors), ridged: list(ridged), pointed: list(pointed), windows: list(windows), doorKinds: list(doorKinds), homes: list(homes), extras: list(extras) }
}
const ANYWHERE = 'vine washing bench catflap logs vane bees barrels pots lantern ladder wheel cat'

/** How each land builds: the colors of its walls, roofs and doors, the shapes of its roofs, windows and doors, the outlines of its homes, and what stands about them. In the order of the moods. */
export const MANNERS: Manner[] = [
  // Neat timbered houses under straw and gold tiles.
  m('f3e8cd e6d0a0 f8f2e2 e9d6c2 dcc793', 'c9973a dcb658 b4742c c4623a a88440 e2c47c', '7a4a2e b03a2e 3a6a9a 4a7a4a e8e0cc', 'gable thatch gambrel thatch', 'cone witch mansard', 'square arched tall wide', 'plain half arched', 'gable narrow long cross tower porch stair round', `${ANYWHERE} stork flag pumpkins`),
  // Painted boards by the water, boats for roofs.
  m('dfe8ea b9d8dc f3efe2 9cc4d0 e8d5b8', '2f78a8 3f9aa8 28548a 62aaa0 d07a62 6b86b8', 'd8603a f0e0b0 2a5a7a c84a4a e8b83a', 'gable barrel gambrel flared', 'dome cone onion', 'round square tall round', 'plain half arched', 'hull stilts gable tower porch round stair long', `${ANYWHERE} net buoys flag`),
  // Leaning houses with hats on.
  m('7c7480 64606e 938c7a 6d7a70 86708a', '3d3148 54405f 2c3a3e 5c4038 46503a 2b2736', '6a3a7a 8a3a3a 3a5a4a b88a3a 4a4054', 'flared gable flared', 'witch cone witch', 'tall slit arched round', 'planks arched', 'crooked narrow tower stack sunk cross stair', `${ANYWHERE} crow candles pumpkins`),
  // Baked clay, flat tops and ovens.
  m('c98f68 b06a4a dcae84 a45a44 e2bf98', '7a2f26 a2412a 5c2a2e c2602e 8f5434 b8391f', '3a7a80 f0c050 5a2f2a 2f5a7a 7a3a50', 'gable barrel gable', 'dome mansard cone', 'square slit arched', 'planks arched plain', 'stack round long tower stair sunk narrow', `${ANYWHERE} chilies embers`),
  // Logs and moss, under toadstools and trees.
  m('cdb68a a98a5c 8a6a45 dccfa6 9c9a68', '4f7a35 6f8f3e 35603a 8d6a34 b4502c 5a9060', '7a4a2e c8503a d8a83a 3f6a8a 5a7a3a', 'thatch gable barrel', 'cap dome cone', 'round square arched', 'round arched half', 'cap tree sunk round porch long cross crooked', `${ANYWHERE} toadstools birdhouses`),
  // Low under turf, among the heather.
  m('dcd0d2 b9a5b6 ebe0cd a89aa8 d2c0a8', '6f5a80 8f6088 566a86 a86a8c 7a8a52 8f7a5a', '4f7f8a 7a4a5a e0c070 5a6a4a b05a7a', 'thatch gambrel gable', 'cone witch dome', 'square round wide', 'half round plain', 'sunk long mill round narrow porch cross', `${ANYWHERE} heather gnome stork`),
  // Pale domes and awnings among the bones.
  m('efe7d7 dfd0b6 f8f3e8 dac4aa cbdcd4', '6fa39c 9cc6b8 5a8a98 d8a878 bf8468 4f8f8c', '4f8f8c c87a5a 8a6a50 e8c878 6a6a8a', 'barrel flared barrel', 'dome tent onion', 'arched round slit', 'arched round', 'round ribs stack porch tower sunk stilts', `${ANYWHERE} skull jars`),
  // Brick, copper and boilers.
  m('b8a283 a5624a cdb795 8f8a78 b97f54', '8f5230 5f8f7c b56a35 6a4a3a 7f7f76 a3412c', '4f7a74 c89a4a 7a3a2a 3f4a5a 8a6a3a', 'gable barrel gambrel', 'mansard dome cone', 'wide round square', 'planks double plain', 'tank stack narrow stair cross tower porch', `${ANYWHERE} cogs gauge`),
  // Silver plate, drums and domes.
  m('d3d4d6 b6bfca ebe8e0 cdb890 a9bcc0', '5f9a90 cf9f4c 7a8fa8 9ab8b0 5a6a80 bf8a58', 'c49a4c 4f8a88 5a6480 8a5a4a e8e4d8', 'barrel gable barrel', 'dome mansard onion', 'round wide slit', 'arched round double', 'drum round stack tower porch stair long', `${ANYWHERE} crystal dish`),
]
const BRIGHTS = ['#e05a4a', '#f0c040', '#f4f0e4', '#e88ab0', '#6a9ae0', '#e8884a', '#b070c8']
const TRADES: (Form | null)[] = ['shop', 'inn', 'hall', null, 'forge', 'chapel', null, null, 'front']

const known = new WeakMap<Area, Look[]>()
/** What the houses of a town look like, in their order. */
export function streetOf(area: Area): Look[] {
  let all = known.get(area)
  if (!all) known.set(area, (all = looksOf(area.houses, area.seed, n => area.sites[n]?.name ?? '')))
  return all
}

export function looksOf(houses: readonly House[], seed: number, name: (n: number) => string): Look[] {
  const region = houses[0].region, land = MANNERS[region], r = rng(seed * 31 + 11)
  for (let i = 0; i < 5; i++) r()
  /** Goes round a list in an order of the town's own, so that nothing comes again before all have been. */
  const deal = <T>(from: readonly T[]) => { const pack = from.map((v, i) => ({ v, at: hash2(i, seed, 77) })).sort((a, b) => a.at - b.at).map(o => o.v); let n = 0; return () => pack[n++ % pack.length] }
  const wall = deal(land.walls), roof = deal(land.roofs), door = deal(land.doors), bright = deal(BRIGHTS), ridged = deal(land.ridged), pointed = deal(land.pointed), window = deal(land.windows), kind = deal(land.doorKinds), home = deal(land.homes)
  // What is of the land comes first, or it might not come at all.
  const own = deal(land.extras.slice(13)), about = deal(land.extras.slice(0, 13))
  return houses.map((h, n) => {
    const form = TRADES[n] ?? home()
    return {
      form, way: Math.floor(hash2(n, seed, 5) * 3), wall: hex(wall()), roof: hex(roof()), door: hex(door()), bright: hex(bright()), ridged: ridged(), pointed: pointed(), window: window(), doorKind: kind(),
      shutters: r() < 0.4, boxes: r() < 0.45, extras: n === 8 ? [] : n < 3 || n === 4 ? [about()] : [own(), about(), about()], name: name(n), owner: h.owner, seed: seed * 13 + n * 101,
    }
  })
}

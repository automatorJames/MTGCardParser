import { nookSpots } from '../nooks/lay.ts'
import { type Area, Ground, GROWTH, Hurdle, type PropType, SOLID } from '../area.ts'
import { rng } from '../rng.ts'

// The things about the land that can be struck: what there is of each kind to a blow, and where they stand. They come in small
// scenes, each put together by hand and set down where it makes sense: a delivery that never got there, a row of pumpkins by the
// wheat, a snowman among the peaks who hasn't heard. The same world has them in the same places always.

export type SmashKind = 'crate' | 'barrel' | 'pumpkin' | 'pot' | 'puffball' | 'chime' | 'snowman' | 'egg' | 'hive'

/** half is how wide it is to each side, tall how high its top is, and off how high it hangs over the ground, all as it is drawn (art/marvels/things.ts). stands says whether it is in the way: low can be hopped over. blows are how many it takes. */
export interface Smashable { half: number; tall: number; off?: number; stands: 'solid' | 'low' | null; blows: number; many: string }
export const SMASHABLE: Record<SmashKind, Smashable> = {
  crate: { half: 0.32, tall: 0.48, stands: 'low', blows: 1, many: 'crates' },
  barrel: { half: 0.29, tall: 0.62, stands: 'low', blows: 1, many: 'barrels' },
  pumpkin: { half: 0.3, tall: 0.42, stands: 'low', blows: 1, many: 'pumpkins' },
  pot: { half: 0.23, tall: 0.56, stands: 'low', blows: 1, many: 'pots' },
  puffball: { half: 0.24, tall: 0.4, stands: null, blows: 1, many: 'puffballs' },
  chime: { half: 0.17, tall: 0.8, stands: 'solid', blows: 3, many: 'singing stones' },
  snowman: { half: 0.34, tall: 1.3, stands: 'solid', blows: 2, many: 'snowmen' },
  egg: { half: 0.24, tall: 0.62, stands: 'low', blows: 2, many: 'clockwork eggs' },
  hive: { half: 0.2, tall: 0.5, off: 0.74, stands: null, blows: 1, many: 'beehives' },
}

export interface Thing {
  /** The tile it was put down on, which it is remembered by. */
  id: number
  kind: SmashKind
  /** Which scene it belongs to, and which of that it is, from 0. */
  scene: number
  nth: number
  /** Where it belongs, and where it is. */
  hx: number
  hy: number
  x: number
  y: number
  z: number
  v: number
  region: number
  /** How often it has been struck, and when and which way it last was. */
  hits: number
  hitAt: number
  way: number
  /** When it was broken, until it is there again; and which way it lies, for a barrel that has rolled. */
  gone: number | null
  lies: number | null
  /** A barrel on its way, or an egg on its legs: how fast, how far it has come, and for how many seconds yet. */
  going: { vx: number; vy: number; vz: number; far: number; left: number } | null
}

/** How many of each scene there are to a land, in the order of REGIONS. */
type Scene = { kind: SmashKind; lands: Partial<Record<number, number>>; at: readonly (readonly [number, number])[]; by?: 'road' | PropType; hangs?: boolean; sand?: boolean }
const RING = Array.from({ length: 7 }, (_, i) => { const a = -Math.PI / 2 + (i / 7) * Math.PI * 2; return [Math.round(Math.cos(a) * 1.75 * 100) / 100, Math.round(Math.sin(a) * 1.65 * 100) / 100] as const })
const SCENES: readonly Scene[] = [
  { kind: 'crate', lands: { 0: 2, 1: 2, 2: 1, 3: 2, 4: 1, 5: 1, 8: 1 }, at: [[0, 0], [1, 0.1], [2, -0.9]], by: 'road' },
  { kind: 'barrel', lands: { 0: 1, 1: 3, 3: 3, 5: 1, 7: 1 }, at: [[0, 0], [1, -0.1]], by: 'road' },
  { kind: 'pumpkin', lands: { 0: 4 }, at: [[-1.5, 0], [0, 0.1], [1.4, -0.1], [-0.8, 1.2], [0.8, 1.3]], by: 'wheat' },
  { kind: 'pot', lands: { 2: 4 }, at: [[-1, 0], [0, 0.2], [1.2, -0.1]], by: 'grave' },
  { kind: 'pot', lands: { 7: 3 }, at: [[-1, 0], [0, 0.2], [1.2, -0.1]], by: 'pillar' },
  { kind: 'pot', lands: { 1: 2 }, at: [[0, 0], [1.2, 0.2]], sand: true },
  { kind: 'puffball', lands: { 4: 4, 2: 2 }, at: RING },
  { kind: 'chime', lands: { 6: 3, 8: 3 }, at: [[-1.7, 0.2], [-0.6, -0.2], [0.6, -0.2], [1.7, 0.2]] },
  { kind: 'snowman', lands: { 3: 3 }, at: [[0, 0]], by: 'peak' },
  { kind: 'egg', lands: { 7: 3, 8: 2 }, at: [[0, 0]] },
  { kind: 'hive', lands: { 4: 4, 0: 2 }, at: [[0, 0]], by: 'oak', hangs: true },
]
/** How far from any place, and from one another, scenes are at the least. */
const CLEAR = 6, APART = 15
/** Each land has so many times as many of a scene as is said there. */
const TIMES = 2

/** Sets every scene down, clear of the places there are and of the nooks still to come, and what grew there underfoot makes way. */
export function layOut(a: Area, reached: Uint8Array): Thing[] {
  const { w, h, blocked, hurdle, ground, level, region } = a, sites = [...a.sites, ...nookSpots(a, reached)], r = rng(a.seed * 7919 + 41), things: Thing[] = [], middles: { x: number; y: number }[] = [], grows = new Map<number, PropType>()
  for (const p of a.props) grows.set(Math.floor(p.y) * w + Math.floor(p.x), p.type)
  const open = (k: number, high: number) => !blocked[k] && !hurdle[k] && level[k] === high && !!reached[k]
  const near = (x: number, y: number, far: number, so: (k: number) => boolean) => { for (let v = -far; v <= far; v++) for (let u = -far; u <= far; u++) if (so((y + v) * w + x + u)) return true; return false }
  SCENES.forEach((s, n) => {
    for (const [land, many] of Object.entries(s.lands) as unknown as [string, number][]) for (let i = 0, tries = 0; i < many * TIMES && tries < 60000; tries++) {
      const x = 5 + Math.floor(r() * (w - 10)), y = 5 + Math.floor(r() * (h - 10)), k = y * w + x
      if (region[k] !== Number(land) || !level[k]) continue
      if (s.hangs ? grows.get(k) !== s.by || blocked[k] !== GROWTH || !open(k + w, level[k]) || !open(k + w * 2, level[k]) : !open(k, level[k]) || ground[k] !== (s.sand ? Ground.Sand : Ground.Natural)) continue
      if (sites.some(o => Math.hypot(o.x - x, o.y - y) < CLEAR) || middles.some(o => Math.hypot(o.x - x, o.y - y) < APART)) continue
      if (s.by === 'road' ? !near(x, y, 2, o => ground[o] === Ground.Road) : s.by && !s.hangs && !near(x, y, 4, o => grows.get(o) === s.by)) continue
      const flip = s.kind === 'crate' || s.kind === 'barrel' ? (r() < 0.5 ? -1 : 1) : 1
      // Room for all of it, and to walk round it.
      const tiles = s.at.map(([u, v]) => Math.floor(y + 0.5 + v) * w + Math.floor(x + 0.5 + u * flip))
      if (!s.hangs && (new Set(tiles).size < tiles.length || !tiles.every(t => [t, t - 1, t + 1, t - w, t + w, t - w - 1, t - w + 1, t + w - 1, t + w + 1].every(o => open(o, level[k])) && ground[t] !== Ground.Road && ground[t] !== Ground.Bridge))) continue
      middles.push({ x, y })
      s.at.forEach(([u, v], nth) => {
        const at = { x: x + 0.5 + u * flip, y: y + 0.5 + v }
        if (s.hangs) { at.x += 0.34; at.y += 0.52 }
        const id = Math.floor(at.y) * w + Math.floor(at.x)
        if (!s.hangs && !open(id, level[k])) return
        things.push({ id, kind: s.kind, scene: n * 100 + i + Number(land) * 10, nth, hx: at.x, hy: at.y, ...at, z: 0, v: r(), region: Number(land), hits: 0, hitAt: -99, way: 0, gone: null, lies: null, going: null })
      })
      i++
    }
  })
  const under = new Set(things.filter(t => t.kind !== 'hive').map(t => t.id))
  a.props = a.props.filter(p => !under.has(Math.floor(p.y) * w + Math.floor(p.x)))
  return things
}

/** Puts one in the way, or takes it out of it. */
export function stand(a: Area, t: Thing, on: boolean) {
  const { stands } = SMASHABLE[t.kind], k = Math.floor(t.y) * a.w + Math.floor(t.x)
  if (stands === 'solid') a.blocked[k] = on ? SOLID : 0
  if (stands === 'low') a.hurdle[k] = on ? Hurdle.Low : 0
}

/** What a tenant says who is knocked up, by where they live; and what they say as they leave. */
export const OCCUPIED: Partial<Record<SmashKind, readonly string[]>> = {
  crate: ['Occupied!', 'Do you MIND?', 'This side UP!'],
  barrel: ['Occupied!', 'I’m in the bath!', 'Knock first!'],
  pumpkin: ['Hey! I’m reading!', 'Occupied!', 'Not carving season!'],
  pot: ['Occupied!', 'We gave already!', 'I just swept in here!'],
}
export const LEAVES = ['My HOUSE!', 'I’ll write to somebody!', 'Eleven years I lived there!', 'It had a view!']
/** What a snowman says to the first blow. */
export const COLD = ['Cold hands!', 'That was my hat.', 'Is it winter yet?', 'It’s lovely and warm today!']

import { type Area, Barrier, Black, Blue, Colorless, Flats, Green, Ground, GROWTH, Heath, Hurdle, Red, type Site, SOLID, tileAt, White, Works } from '../area.ts'
import { hash2 } from '../rng.ts'

// Small places in the open land that one stumbles on: what each is, and where the world has it. They are put in after all
// else is where it is, off the roads and on the way to nothing, and leave every other thing as it was.

export type NookKey = 'statues' | 'letters' | 'crabs' | 'moonpool' | 'grotto' | 'hollow' | 'tinman' | 'whale' | 'picnic' | 'camp'

export interface NookPlan {
  key: NookKey
  name: string
  /** In which lands it may be, the likeliest first. */
  lands: readonly number[]
  /** The ground it takes, in tiles to the west and east of its middle, to the north and to the south. A tile more all round is kept open, so that one can always go round it. */
  ground: readonly [wide: number, north: number, south: number]
  /** Those of its tiles nothing can be walked through, from its middle. */
  solid: readonly (readonly [number, number])[]
  /** Where one stands for what is to be done there, if not in front of its middle, and from how near. */
  from?: readonly [number, number]
  reach?: number
  tall?: number
  /** What is asked of the ground, if it isn't level and dry; and what is made of it. */
  fits?(a: Area, x: number, y: number): boolean
  shape?(a: Area, x: number, y: number, dry: (u: number, v: number, sand?: boolean) => void): void
}

const row = (v: number, from: number, to: number): [number, number][] => Array.from({ length: to - from + 1 }, (_, i) => [from + i, v])
const col = (u: number, from: number, to: number): [number, number][] => Array.from({ length: to - from + 1 }, (_, i) => [u, from + i])
const wet = (a: Area, x: number, y: number) => { const k = y * a.w + x; return a.level[k] === 0 && a.ground[k] !== Ground.Bridge && !a.barrier?.[k] }
const all = (x0: number, x1: number, y0: number, y1: number, so: (x: number, y: number) => boolean) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) if (!so(x, y)) return false; return true }

const count = (x0: number, x1: number, y0: number, y1: number, so: (x: number, y: number) => boolean) => { let n = 0; all(x0, x1, y0, y1, (x, y) => { if (so(x, y)) n++; return true }); return n }

/** The stones to the smallest island, from the shore north of it: one is a jump from the next. */
export const STONES: readonly (readonly [number, number])[] = [[0, -3], [1, -5]]
/** The arms of the cove, as they run out into the water. */
export const ARMS: readonly (readonly [number, number])[] = [[-5, 1], [-5, 2], [-4, 3], [-4, 4], [5, 1], [5, 2], [4, 3]]

/** In the order of their numbers (Site.which), which stay as they are. */
export const NOOKS: readonly NookPlan[] = [
  { key: 'statues', name: 'The Garden of Good Manners', lands: [White], ground: [4, 4, 3], solid: [...row(-4, -4, 4), ...col(-4, -3, 0), ...col(4, -3, 0), [0, -2]], from: [0, -1.1], reach: 1.3, tall: 2.3 },
  {
    key: 'letters', name: 'The Smallest Island', lands: [Blue, Heath, Green, White], ground: [4, 6, 4], solid: [[-1, 0], [1, 0]], from: [0.35, 1], reach: 1.35, tall: 1.9,
    fits: (a, x, y) => all(x - 3, x + 3, y - 4, y + 3, (i, j) => wet(a, i, j)) && [0, 1, 2].some(u => !!a.level[(y - 6) * a.w + x + u] && !a.blocked[(y - 6) * a.w + x + u]),
    shape(_, __, ___, dry) { for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) dry(u, v, true); for (const [u, v] of STONES) dry(u, v) },
  },
  {
    key: 'crabs', name: 'Teapot Cove', lands: [Blue, Green, White, Heath], ground: [5, 3, 5], solid: [[-2, 0], [-1, 0], [0, 0]], from: [-1, 0.95], reach: 1.6, tall: 2.6,
    // A bit of beach with water before it, as well as the coast has it; the arms are built out into that, where there is no land already.
    fits: (a, x, y) => a.level[(y - 1) * a.w + x] === 1 && a.level[(y + 2) * a.w + x] === 0 && all(x - 5, x + 5, y - 3, y + 5, (i, j) => a.level[j * a.w + i] < 2 && !a.barrier?.[j * a.w + i] && a.ground[j * a.w + i] !== Ground.Bridge && a.blocked[j * a.w + i] !== SOLID) && count(x - 3, x + 3, y + 1, y + 4, (i, j) => wet(a, i, j)) > 22 && count(x - 2, x + 2, y - 2, y, (i, j) => !wet(a, i, j)) > 10,
    shape(_, __, ___, dry) { for (let v = -1; v <= 0; v++) for (let u = -4; u <= 4; u++) dry(u, v, true); for (const [u, v] of ARMS) dry(u, v) },
  },
  { key: 'moonpool', name: 'The Stair in the Reeds', lands: [Black], ground: [2, 2, 2], solid: [...row(-1, -1, 1), [-1, 0], [1, 0], [0, 0]], from: [0.75, 1.25], reach: 1.45, tall: 2.4 },
  { key: 'grotto', name: 'The Curtain', lands: [Red], ground: [4, 2, 2], solid: [...row(-1, -3, 3), ...row(0, -3, 3)], from: [-0.8, 1.25], reach: 1.45, tall: 3.4 },
  { key: 'hollow', name: 'The Tree With a Doorbell', lands: [Green], ground: [3, 2, 2], solid: [...row(-1, -1, 1), ...row(0, -1, 1)], from: [0.8, 1.3], reach: 1.5, tall: 2.6 },
  { key: 'tinman', name: 'The Last Flower Bed', lands: [Colorless], ground: [4, 2, 2], solid: row(-1, -3, 3), from: [0, 0.1], reach: 1.9, tall: 2.2 },
  { key: 'whale', name: 'The Whale\u2019s Harp', lands: [Flats], ground: [3, 6, 4], solid: [...col(-2, -3, 3), ...col(2, -3, 3), ...row(-5, -1, 1), ...row(-4, -1, 1)], from: [0, -3], reach: 1.4, tall: 2.6 },
  { key: 'picnic', name: 'Four Plates', lands: [Heath], ground: [4, 4, 3], solid: [...row(-4, -2, 2), [-3, -3], [3, -3], [-4, -1], [4, -1], [0, 0]], from: [-0.75, 1.3], reach: 1.8, tall: 1.6 },
  { key: 'camp', name: 'The Warm Camp', lands: [Works, Red], ground: [4, 2, 2], solid: [...row(-1, -2, 0), ...row(0, -2, 0), [2, 0]], from: [0.7, 1], reach: 1.4, tall: 2.2 },
]
export const nookAt = (key: NookKey): number => NOOKS.findIndex(n => n.key === key)
export const nookOf = (s: Site): NookPlan => NOOKS[s.which!]
/** Where one of them is in a world, if there was room for it. */
export const siteOf = (a: Area, key: NookKey): Site | undefined => a.sites.find(s => s.kind === 'nook' && s.which === nookAt(key))

/** The first of the numbers they go by as sites: far from all others, so that they keep them. */
const FIRST = 900
/** How far off any road, place and barrier one is; and from one another. */
const ROAD = 6, SITE = 9, BARRIER = 7, APART = 40

const before = new WeakMap<Area, { blocked: Uint8Array; hurdle: Uint8Array; level: Uint8Array; ground: Uint8Array }>()
/** The world as it was without them, for whoever picks a spot of it by chance and has to come to the same one as ever. */
export function withoutNooks(a: Area): Area { const was = before.get(a); return was ? { ...a, ...was, sites: a.sites.filter(s => s.kind !== 'nook') } : a }

/** The same spot, or if there is a nook there now, the nearest one beside it that can be stood on. */
export function besideNooks<T extends { x: number; y: number }>(a: Area, reached: Uint8Array, at: T): T {
  const taken = (x: number, y: number) => a.sites.some(s => { if (s.kind !== 'nook') return false; const [wide, north, south] = nookOf(s).ground; return Math.abs(x - s.x) <= wide + 1 && y - s.y >= -north - 1 && y - s.y <= south + 1 })
  if (!taken(at.x, at.y)) return at
  const cell = a.cell?.[tileAt(a, at.x, at.y)]
  let best = at, least = 99
  for (let v = -14; v <= 14; v++) for (let u = -14; u <= 14; u++) {
    const x = at.x + u, y = at.y + v, k = tileAt(a, x, y), d = Math.hypot(u, v)
    if (d < least && !a.blocked[k] && !a.hurdle[k] && a.level[k] && reached[k] && a.cell?.[k] === cell && !taken(x, y)) { best = { ...at, x, y }; least = d }
  }
  return best
}

/** How many steps every tile is from the nearest of some, up to a number of them. */
export function steps(a: Area, from: (k: number) => boolean, most: number): Uint8Array {
  const far = new Uint8Array(a.w * a.h).fill(most), todo: number[] = []
  for (let k = 0; k < far.length; k++) if (from(k)) { far[k] = 0; todo.push(k) }
  for (let i = 0; i < todo.length; i++) {
    const k = todo[i], next = far[k] + 1, x = k % a.w
    if (next >= most) break
    if (x && far[k - 1] > next) { far[k - 1] = next; todo.push(k - 1) }
    if (x < a.w - 1 && far[k + 1] > next) { far[k + 1] = next; todo.push(k + 1) }
    if (k >= a.w && far[k - a.w] > next) { far[k - a.w] = next; todo.push(k - a.w) }
    if (k < far.length - a.w && far[k + a.w] > next) { far[k + a.w] = next; todo.push(k + a.w) }
  }
  return far
}

const known = new Map<number, (number | null)[]>()
/** Where each of them has its middle, by tile: worked out once for a world. */
function places(a: Area, reached: Uint8Array): (number | null)[] {
  let found = known.get(a.seed)
  if (found) return found
  found = []
  const { w, h, ground, blocked, hurdle, region } = a, road = steps(a, k => ground[k] === Ground.Road || ground[k] === Ground.Bridge, 24), bar = a.barrier ? steps(a, k => a.barrier![k] !== Barrier.None, BARRIER + 1) : null
  const spots: { x: number; y: number }[] = [], ours = (k: number) => { const t = a.territory?.[k]; return !t || a.territories![t - 1].heart }
  for (const [n, plan] of NOOKS.entries()) {
    const [wide, north, south] = plan.ground
    /** Level ground with nothing on it but what grows there. */
    const level = (x: number, y: number) => { const at = a.level[y * w + x]; return all(x - wide - 1, x + wide + 1, y - north - 1, y + south + 1, (i, j) => { const o = j * w + i; return a.level[o] === at && ground[o] !== Ground.Road && ground[o] !== Ground.Bridge && (!blocked[o] || blocked[o] === GROWTH) && (!hurdle[o] || hurdle[o] === Hurdle.Low) && !a.barrier?.[o] }) }
    let best: number | null = null
    for (const land of plan.lands) {
      const maybe: { k: number; score: number }[] = []
      for (let y = north + 4; y < h - south - 5; y++) for (let x = wide + 4; x < w - wide - 5; x++) {
        const k = y * w + x
        // Not in a patch, whose color changes.
        if (region[k] !== land || road[k] < ROAD || (bar && bar[k] <= BARRIER) || (plan.fits ? a.level[k] > 1 : !reached[k]) || !ours(k)) continue
        maybe.push({ k, score: hash2(x, y, a.seed * 13 + n) * 12 + Math.min(16, road[k]) * 0.5 })
      }
      maybe.sort((p, q) => q.score - p.score || p.k - q.k)
      // In the midst of its land rather than on the edge of another, where there is room for that.
      const whole = (x: number, y: number) => all(x - wide - 1, x + wide + 1, y - north - 1, y + south + 2, (i, j) => region[j * w + i] === land), fit = (k: number) => { const x = k % w, y = Math.floor(k / w); return (plan.fits ? plan.fits(a, x, y) : level(x, y)) && !a.sites.some(s => Math.hypot(s.x - x, s.y - y) < SITE + wide) && !spots.some(s => Math.hypot(s.x - x, s.y - y) < APART) }
      best = (maybe.find(({ k }) => whole(k % w, Math.floor(k / w)) && fit(k)) ?? maybe.find(({ k }) => fit(k)))?.k ?? null
      if (best !== null) break
    }
    found.push(best)
    if (best !== null) spots.push({ x: best % w, y: Math.floor(best / w) })
  }
  known.set(a.seed, found)
  return found
}

/** Where they are to be, before anything new stands about that would make them move, and with how much ground each. */
export const nookSpots = (a: Area, reached: Uint8Array): { x: number; y: number }[] => places(a, reached).flatMap(k => (k === null ? [] : [{ x: (k % a.w) + 0.5, y: Math.floor(k / a.w) + 0.5 }]))

/** Puts them into a world, once, and says whether it did. reached is what of it can be come to on foot. */
export function layNooks(a: Area, reached: Uint8Array): boolean {
  if (before.has(a)) return false
  const at = places(a, reached), { w } = a
  before.set(a, { blocked: a.blocked.slice(), hurdle: a.hurdle.slice(), level: a.level.slice(), ground: a.ground.slice() })
  const cleared = new Set<number>()
  for (const [n, k0] of at.entries()) {
    if (k0 === null) continue
    const plan = NOOKS[n], x = k0 % w, y = Math.floor(k0 / w), [wide, north, south] = plan.ground
    for (let v = -north; v <= south; v++) for (let u = -wide; u <= wide; u++) {
      const k = (y + v) * w + x + u
      if (!a.level[k]) continue
      cleared.add(k)
      if (a.blocked[k] === GROWTH) { a.blocked[k] = 0; reached[k] = 1 }
      if (a.hurdle[k] === Hurdle.Low) a.hurdle[k] = 0
    }
    plan.shape?.(a, x, y, (u, v, sand) => {
      const k = (y + v) * w + x + u, was = a.level[k]
      if (!was) a.level[k] = 1
      if (sand) a.ground[k] = Ground.Sand
      // The rocks of the arms are in nobody's way, as there was no way there.
      a.blocked[k] = !was && plan.key === 'crabs' && v > 0 ? SOLID : 0
      reached[k] = a.blocked[k] ? 0 : 1
    })
    for (const [u, v] of plan.solid) a.blocked[(y + v) * w + x + u] = SOLID
    const [fx, fy] = plan.from ?? [0, 1]
    a.sites.push({ id: FIRST + n, kind: 'nook', which: n, name: plan.name, region: a.region[k0], x: x + 0.5, y: y + 0.5, ex: x + 0.5 + fx, ey: y + 0.5 + fy, v: 0, reach: plan.reach, tall: plan.tall })
  }
  a.props = a.props.filter(p => !cleared.has(Math.floor(p.y) * w + Math.floor(p.x)))
  return true
}

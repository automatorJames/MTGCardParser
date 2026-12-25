import { type Area, Black, Blue, Colorless, Flats, Green, Ground, Heath, LANDS, Red, SOLID, tileAt, WATER, White, Works } from '../area.ts'
import { rng } from '../rng.ts'
import { NOOKS, siteOf, steps, type NookKey } from './lay.ts'

// Cards that somebody hid: by what one notices each, where it is, and since when. Where there is one is this side's to say, and what
// is in it the server's (MTGWorld.Server/Caches), which gives each once to a game.

/** What there is to notice: a blue stone among gray ones, a cross of driftwood, a tree with a heart cut in it, footprints that stop, birds that circle, a gleam under water, a pile of stones whose top one rocks, a burrow with ears in it; or something in a nook. */
export type Sign = 'stone' | 'drift' | 'heart' | 'prints' | 'birds' | 'glint' | 'cairn' | 'burrow' | 'nook'
export interface Hide {
  /** What it is called to the server: its set and its number there, 0/12, or nook/whale. */
  id: string
  sign: Sign
  x: number
  y: number
  region: number
  /** The place in the order of the sets of the one with which it was hidden. */
  since: number
  /** 0 to 1, for whatever differs between two of a sign. */
  v: number
  nook?: NookKey
}

/** How many there are in the open land of a new world, and how many more with each set; the server's numbers are the same (Caches.cs), and a test holds them to it. */
export const FIRST = 20, MORE = 2
/** How far off a road, from any place and from one another. */
const ROAD = 4, SITE = 6, APART = 15

/** The signs of a land, by turns. */
const SIGNS: Partial<Record<number, Sign[]>> = {
  [White]: ['burrow', 'heart', 'birds', 'stone'], [Blue]: ['drift', 'glint', 'prints', 'birds'], [Black]: ['prints', 'glint', 'heart', 'stone'],
  [Red]: ['cairn', 'birds', 'stone', 'prints'], [Green]: ['heart', 'burrow', 'stone', 'drift'], [Colorless]: ['prints', 'stone', 'cairn', 'glint'],
}
/** On what ground each may be. */
const ON: Record<Exclude<Sign, 'nook'>, (land: number) => boolean> = {
  stone: () => true, drift: l => l === Blue || l === White || l === Green || l === Heath, heart: l => l === White || l === Green || l === Black || l === Heath, prints: l => l !== Green && l !== White, birds: l => l !== Works,
  glint: () => true, cairn: l => l !== Flats, burrow: l => l === White || l === Green || l === Heath,
}

const known = new Map<number, Hide[]>()
/** All there will ever be in a world, in the order in which they are hidden. It is worked out once, after the nooks are laid. */
export function hidesOf(a: Area, reached: Uint8Array, sets: number): Hide[] {
  let all = known.get(a.seed)
  if (all) return all
  all = NOOKS.flatMap(n => { const s = siteOf(a, n.key), at = s && NOOK_HIDES[n.key]; return s ? [{ id: `nook/${n.key}`, sign: 'nook' as const, x: s.x + (at?.[0] ?? 0), y: s.y + (at?.[1] ?? 0), region: s.region, since: 0, v: 0, nook: n.key }] : [] })
  const { w, h, level, blocked, hurdle, ground, region } = a, road = steps(a, k => ground[k] === Ground.Road || ground[k] === Ground.Bridge, 30), bar = a.barrier ? steps(a, k => a.barrier![k] > 0, 5) : null
  const ours = (k: number) => { const t = a.territory?.[k]; return !t || a.territories![t - 1].heart }
  const trees = new Map(a.props.filter(p => ['oak', 'birch', 'dead'].includes(p.type)).map(p => [Math.floor(p.y) * w + Math.floor(p.x), p])), sand = new Map<number, number[]>()
  // Beaches are few, and would hardly be hit upon by chance.
  for (let k = 0; k < w * h; k++) if (ground[k] === Ground.Sand && !blocked[k]) { const c = a.cell![k]; let l = sand.get(c); if (!l) sand.set(c, (l = [])); l.push(k) }
  const open = (k: number) => !blocked[k] && !hurdle[k] && reached[k] === 1 && ground[k] !== Ground.Road && ground[k] !== Ground.Bridge
  const fits: Record<Exclude<Sign, 'nook'>, (k: number) => boolean> = {
    stone: k => open(k) && open(k + w), birds: k => open(k) && open(k + w) && open(k - 1) && open(k + 1), burrow: k => open(k) && open(k + w) && level[k - w] === level[k],
    drift: k => open(k) && ground[k] === Ground.Sand,
    heart: k => trees.has(k) && blocked[k] !== SOLID && open(k + w) && open(k + 2 * w) && level[k] === level[k + w],
    prints: k => [0, 1, 2, 3, 4].every(i => open(k - i) && level[k - i] === level[k]),
    glint: k => blocked[k] === WATER && level[k] === 0 && ground[k] !== Ground.Bridge && [k - 1, k + 1, k - w].some(open) && blocked[k + w] === WATER,
    // Up on a ledge, where there is one.
    cairn: k => open(k) && level[k] > 1 && level[k + w] < level[k],
  }
  const find = (r: () => number, land: number, sign: Exclude<Sign, 'nook'>): number | null => {
    const beach = sign === 'drift' ? sand.get(land) ?? [] : null
    for (let tries = 0; tries < (beach ? 600 : 9000); tries++) {
      const k = beach ? beach[Math.floor(r() * beach.length)] : (4 + Math.floor(r() * (h - 8))) * w + 6 + Math.floor(r() * (w - 12))
      if (k === undefined || a.cell![k] !== land || !fits[sign](k) || !ON[sign](region[k]) || road[k] < ROAD || road[k] > 28 || (bar && bar[k] < 4) || !ours(k)) continue
      const x = (k % w) + 0.5, y = Math.floor(k / w) + 0.5
      if (all!.some(o => Math.hypot(o.x - x, o.y - y) < APART) || a.sites.some(s => Math.hypot(s.x - x, s.y - y) < SITE)) continue
      return k
    }
    return null
  }
  const hide = (id: string, n: number, since: number) => {
    const r = rng(a.seed * 977 + since * 131 + n * 17 + 5), land = LANDS[(n + since * 2) % LANDS.length], signs = SIGNS[land]!, from = Math.floor(n / LANDS.length) + since + (land % 3)
    for (let i = 0; i < signs.length; i++) {
      const sign = signs[(from + i) % signs.length] as Exclude<Sign, 'nook'>, k = find(r, land, sign)
      if (k === null) continue
      const tree = sign === 'heart' ? trees.get(k)! : null
      all!.push({ id, sign, x: tree?.x ?? (k % w) + 0.5, y: tree?.y ?? Math.floor(k / w) + 0.5, region: region[k], since, v: tree?.v ?? r() })
      return
    }
  }
  if (a.cell) {
    for (let n = 0; n < FIRST; n++) hide(`0/${n}`, n, 0)
    for (let s = 1; s < sets; s++) for (let n = 0; n < MORE; n++) hide(`${s}/${n}`, n, s)
  }
  known.set(a.seed, all)
  return all
}

/** Where in a nook its own is, from its middle. Those with an inside have it in there. */
export const NOOK_HIDES: Partial<Record<NookKey, readonly [number, number]>> = { statues: [0, 0.6], letters: [2.5, 0.9], crabs: [1.6, 1.9], tinman: [3.5, 0.75], whale: [0, -3.6], picnic: [1.25, 0.35], camp: [1.6, 1.15] }
export const INSIDE: ReadonlySet<NookKey> = new Set<NookKey>(['moonpool', 'grotto', 'hollow'])

/** How high the water stands: 1 at high tide, and 0 at low, at ten in the morning and ten at night. */
export const tideAt = (hour: number): number => 0.5 - 0.5 * Math.cos(((hour - 10) / 12) * Math.PI * 2)

/** What the button does at each. */
export const DO: Record<Sign, string> = { stone: 'Turn over the blue stone', drift: 'Dig under the cross', heart: 'Feel behind the heart', prints: 'Dig where the footprints stop', birds: 'Look what the birds see', glint: 'Reach into the water', cairn: 'Lift the stone that rocks', burrow: 'Reach into the burrow', nook: 'Look closer' }
/** The same on another ground: on the shore there is one tile that it can be done from. */
export const near = (a: Area, h: Hide, p: { x: number; y: number }): boolean => Math.hypot(h.x - p.x, h.y - p.y) < (h.sign === 'heart' ? 1.35 : h.sign === 'nook' ? 1.05 : 1.15) && (h.sign !== 'heart' || a.level[tileAt(a, h.x, h.y)] === a.level[tileAt(a, p.x, p.y)])

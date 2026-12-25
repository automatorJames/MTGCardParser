import { type Area, type Site, SOLID } from '../area.ts'
import { type SetName, SET_NAMES } from '../mobs.ts'
import type { Sim } from '../sim.ts'

// The paintings one can jump into, and what the insides of them have in common: each is a small place under its card's rule,
// with a chest in it, and the back of its own frame to climb out by.

export interface Painting {
  /** The card it is the picture of, and the set that has it: until that is out, the picture hangs under a cloth. */
  card: string
  set: SetName
  plan: string
  /** What the little plate under it says. */
  plate: string
}

export const PAINTINGS: readonly Painting[] = [
  { card: 'Moat', set: 'Legends', plan: 'painted moat', plate: '\u201cMoat.\u201d Oil on canvas. The water is wet.' },
  { card: 'Stasis', set: 'Alpha', plan: 'painted stasis', plate: '\u201cStasis.\u201d The artist asks that you take your time.' },
  { card: 'Chaos Orb', set: 'Alpha', plan: 'painted orb', plate: '\u201cChaos Orb.\u201d Not hung. Dropped, from a height of at least one foot.' },
]

export const isHung = (sim: Sim, p: Painting): boolean => SET_NAMES.indexOf(p.set) <= sim.released

/** The place in a painting: open floor in a border nobody can cross, and the way out, which one walks into from the south. */
export function canvas(o: { name: string; plan: string; region: number; w: number; h: number; out: [number, number]; solid(x: number, y: number): boolean; chest: [number, number]; lines: [string, string]; sites?: Partial<Site>[] }): Area {
  const { w, h, region, name } = o, blocked = new Uint8Array(w * h), [x, y] = o.out, [cx, cy] = o.chest
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) if (!i || !j || i === w - 1 || j === h - 1 || o.solid(i, j)) blocked[j * w + i] = SOLID
  for (const [u, v] of [[x, y], [cx, cy]]) blocked[Math.floor(v) * w + Math.floor(u)] = SOLID
  const sites: Site[] = [
    { id: 0, kind: 'thing', piece: 'chest', name: 'Chest', region, x: cx, y: cy, ex: cx, ey: cy + 0.9, v: 0, reach: 1.3, tall: 1.1, lines: o.lines },
    ...(o.sites ?? []).map((s, i): Site => ({ id: 1 + i, kind: 'thing', name: '', region, x: 0, y: 0, ex: s.x ?? 0, ey: (s.y ?? 0) + 0.8, v: 0, reach: 1.4, tall: 2, ...s })),
    { id: 99, kind: 'exit', name: 'The Gallery', region, x, y, ex: x, ey: y + 0.9, v: 0, tall: 2.6, prompt: 'Climb out of the painting' },
  ]
  return {
    kind: 'dungeon', name, plan: o.plan, seed: 1, w, h, region: new Uint8Array(w * h).fill(region), level: new Uint8Array(w * h).fill(1), ground: new Uint8Array(w * h), blocked, hurdle: new Uint8Array(w * h),
    props: [], houses: [], sites, start: { x, y: y + 1.1 }, prize: 1, prizeId: `painting/${name}`,
  }
}

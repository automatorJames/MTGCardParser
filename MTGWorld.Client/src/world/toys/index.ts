import { type Area, Ground, type Site, SOLID, tileAt } from '../area.ts'

// The small things that stand about in the towns and by the roads. The system of the same name (systems/toys.ts) puts them
// there; how each looks is in art/toys, by its piece.

export type Toy = Pick<Site, 'name' | 'piece'> & Partial<Pick<Site, 'act' | 'prompt' | 'lines' | 'reach' | 'tall' | 'which' | 'verb'>>

/** The first number toys go by as sites, clear of any others in the towns; in the world they come after all that are there. */
const FIRST = 200

/** Puts a toy into an area with its middle at a spot, where nothing can be walked through it: whatever grew there goes. How far it reaches to either side is wide. */
export function put(area: Area, toy: Toy, x: number, y: number, wide = 0): Site {
  const { w, blocked, hurdle, sites } = area, region = area.region[tileAt(area, x, y)]
  for (let u = -wide; u <= wide; u++) { const k = tileAt(area, x + u, y); blocked[k] = SOLID; hurdle[k] = 0 }
  area.props = area.props.filter(p => !(Math.abs(p.x - x) < wide + 0.75 && Math.abs(p.y - y) < 0.8))
  const id = Math.max(FIRST, ...sites.map(s => s.id + 1)), s: Site = { id, kind: 'toy', region, x, y, ex: x, ey: y + 0.95, v: (Math.floor(x) + Math.floor(y) * w) % 97 / 97, ...toy }
  sites.push(s)
  return s
}

/** Whether a toy so wide can stand at a spot: with nothing on it that is there for a reason, and room before it. */
export function room(area: Area, x: number, y: number, wide = 0): boolean {
  const { w, blocked, ground, props, sites } = area
  for (let u = -wide; u <= wide; u++) { const k = tileAt(area, x + u, y); if (ground[k] !== Ground.Natural || (blocked[k] && !props.some(p => tileAt(area, p.x, p.y) === k && !['well', 'stall', 'board', 'lamp'].includes(p.type)))) return false; if (blocked[k + w]) return false }
  return !sites.some(s => Math.abs(s.x - x) < 1.4 + wide && Math.abs(s.y - y) < 1.4)
}

/** The first of some spots with room, or null. */
export const spot = (area: Area, spots: readonly [number, number][], wide = 0): [number, number] | null => spots.find(([x, y]) => room(area, x, y, wide)) ?? null

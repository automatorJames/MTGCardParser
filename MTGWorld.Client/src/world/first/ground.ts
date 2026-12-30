import { type Area, Ground, GROWTH, Hurdle, type Site, tileAt } from '../area.ts'
import { findTiles, type Point } from '../path.ts'
import type { Sim } from '../sim.ts'

// Where the first minutes of a new game are spent: between the house of the player's parents and the first town.

/** The way someone goes who stays out of the water and off the stones, tile by tile, or nothing if there is none. */
export function wayTo(a: Area, from: Point, to: Point): Point[] {
  const goal = tileAt(a, to.x, to.y), tiles = findTiles(a, tileAt(a, from.x, from.y), goal, {
    enter: (k, was) => (a.blocked[k] || a.hurdle[k] === Hurdle.Pit || a.hurdle[k] === Hurdle.Low ? Infinity : a.hurdle[k] ? 4 : a.level[k] > a.level[was] ? 2 : a.ground[k] === Ground.Road ? 0.8 : 1),
    diagonal: true, least: 0.8, limit: 12000,
  })
  return tiles.at(-1) === goal ? tiles.map(k => ({ x: (k % a.w) + 0.5, y: Math.floor(k / a.w) + 0.5 })) : []
}

/** The first town: the one the player's color is at home in. */
export const firstTown = (sim: Sim): Site => sim.world.sites.filter(s => s.kind === 'town').sort((a, b) => Math.hypot(a.ex - sim.home.x, a.ey - sim.home.y) - Math.hypot(b.ex - sim.home.x, b.ey - sim.home.y))[0]

/** Takes away the trees that stand between someone at a spot and whoever looks at them, before the world is first drawn. */
export function open(a: Area, spot: Point) {
  a.props = a.props.filter(o => {
    const k = tileAt(a, o.x, o.y), hides = a.blocked[k] === GROWTH && Math.abs(o.x - spot.x) < 1.9 && o.y > spot.y - 0.6 && o.y < spot.y + 3.6
    if (hides) a.blocked[k] = 0
    return !hides
  })
}

/** Whether a spot is level and open, and all that is next to it. */
export const roomAt = (a: Area, p: Point): boolean => { const level = a.level[tileAt(a, p.x, p.y)]; return [-1, 0, 1].every(j => [-1, 0, 1].every(i => { const k = tileAt(a, p.x + i, p.y + j); return !a.blocked[k] && !a.hurdle[k] && a.level[k] === level })) }

/** Where somebody would be found close to the house, or to any building: in the open, not behind it, with room to walk about them, and better on the way than off it. */
export function beside(a: Area, from: Point, by: Site, way: Point[]): Point | null {
  let best: Point | null = null, least = Infinity
  // A little further off where the trees stand close.
  for (const far of [6, 9]) if (!best) for (let v = -far; v <= far; v++) for (let u = -far; u <= far; u++) {
    const p = { x: Math.floor(from.x) + u + 0.5, y: Math.floor(from.y) + v + 0.5 }, d = Math.hypot(p.x - from.x, p.y - from.y)
    if (d < 3.4 || d > far || (Math.abs(p.x - by.x) < 3.6 && p.y < by.y + 1.5) || !roomAt(a, p)) continue
    const off = Math.min(...way.map(q => Math.hypot(q.x - p.x, q.y - p.y)))
    if (off < least && wayTo(a, from, p).length) { least = off; best = p }
  }
  return best
}

/** A spot at about that distance from someone, from which one can walk up to them; the nearest there is to straight ahead of them on their way there. */
export function roundAbout(a: Area, of: Point, far: number, ahead = Math.PI / 2): Point | null {
  for (const turn of [0, 0.5, -0.5, 1, -1, 1.6, -1.6, 2.3, -2.3, Math.PI]) for (const d of [far, far - 1.5, far + 1.5]) {
    const p = { x: Math.floor(of.x + Math.cos(ahead + turn) * d) + 0.5, y: Math.floor(of.y + Math.sin(ahead + turn) * d) + 0.5 }
    if (p.x < 3 || p.y < 3 || p.x > a.w - 3 || p.y > a.h - 3 || a.blocked[tileAt(a, p.x, p.y)] || a.hurdle[tileAt(a, p.x, p.y)]) continue
    const way = wayTo(a, p, of)
    if (way.length && way.length < d * 2.5) return p
  }
  return null
}

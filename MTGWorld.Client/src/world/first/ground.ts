import { type Area, Ground, GROWTH, Hurdle, type Site, tileAt } from '../area.ts'
import { findTiles, type Point } from '../path.ts'
import type { Sim } from '../sim.ts'

// Where the first minutes of a new game are spent: a small pen a little way out of the first town, and the way to it.

/** A pen, fence and all: from which tile, and how many tiles wide and deep. way leads to out, from where one goes over the fence and comes down at in. */
export interface Pen { x: number; y: number; w: number; h: number; way: Point[]; out: Point; in: Point }

const SIZES = [[8, 7], [7, 6], [6, 5]] as const
/** How far from the town, at the least and at the most, and how many tiles there may be to go. */
const FAR = [14, 32] as const, WAY = 34

/** Whether a tile is on the ground that is cleared for a pen, which reaches one tile beyond the fence. */
const about = (p: { x: number; y: number; w: number; h: number }, x: number, y: number) => x >= p.x - 1 && y >= p.y - 1 && x <= p.x + p.w && y <= p.y + p.h

/** The way someone goes who stays out of the water and off the stones, tile by tile, or nothing if there is none. clear says which tiles are as good as empty. */
export function wayTo(a: Area, from: Point, to: Point, clear: (x: number, y: number) => boolean = () => false): Point[] {
  const goal = tileAt(a, to.x, to.y), tiles = findTiles(a, tileAt(a, from.x, from.y), goal, {
    enter: (k, was) => (clear(k % a.w, Math.floor(k / a.w)) ? 1 : a.blocked[k] || a.hurdle[k] === Hurdle.Pit || a.hurdle[k] === Hurdle.Low ? Infinity : a.hurdle[k] ? 4 : a.level[k] > a.level[was] ? 2 : a.ground[k] === Ground.Road ? 0.8 : 1),
    diagonal: true, least: 0.8, limit: 12000,
  })
  return tiles.at(-1) === goal ? tiles.map(k => ({ x: (k % a.w) + 0.5, y: Math.floor(k / a.w) + 0.5 })) : []
}

/** The first town: the one the player began before. */
export const firstTown = (sim: Sim): Site => sim.world.sites.filter(s => s.kind === 'town').sort((a, b) => Math.hypot(a.ex - sim.home.x, a.ey - sim.home.y) - Math.hypot(b.ex - sim.home.x, b.ey - sim.home.y))[0]

/** Looks for level ground near where the player begins that is open or can be cleared, the nearest there is. It is always the same for one world and one home. */
export function findPen(a: Area, home: Point): Pen | null {
  for (const [w, h] of SIZES) {
    const spots: { x: number; y: number; w: number; h: number; d: number }[] = []
    for (let y = Math.floor(home.y) - FAR[1]; y < home.y + FAR[1]; y++) for (let x = Math.floor(home.x) - FAR[1]; x < home.x + FAR[1]; x++) {
      const mx = x + w / 2, my = y + h / 2, d = Math.hypot(mx - home.x, my - home.y)
      if (d < FAR[0] || d > FAR[1] || x < 3 || y < 3 || x + w > a.w - 3 || y + h > a.h - 3 || a.sites.some(s => Math.hypot(s.x - mx, s.y - my) < 7)) continue
      const grown = trees(a, { x, y, w, h })
      // The nearest first, with little to clear; and rather one to the south, where one looks into it as one comes.
      if (grown !== null) spots.push({ x, y, w, h, d: d + grown * 0.8 - (my - home.y) * 0.15 })
    }
    for (const s of spots.sort((p, q) => p.d - q.d).slice(0, 60)) {
      const clear = (x: number, y: number) => about(s, x, y), way = wayTo(a, home, { x: Math.floor(s.x + w / 2) + 0.5, y: Math.floor(s.y + h / 2) + 0.5 }, clear)
      const at = way.findIndex(p => p.x > s.x && p.y > s.y && p.x < s.x + w && p.y < s.y + h)
      if (at < 10 || at > WAY) continue
      // Over the fence square on, and not over a corner of it.
      const by = way[at - 1], cx = Math.max(s.x + 1.5, Math.min(s.x + w - 1.5, by.x)), cy = Math.max(s.y + 1.5, Math.min(s.y + h - 1.5, by.y))
      const flat = Math.abs(by.x - cx) > Math.abs(by.y - cy), low = flat ? by.x < cx : by.y < cy
      const spot = (from: number, long: number, off: number) => (low ? from + off : from + long - off)
      const out = flat ? { x: spot(s.x, w, -0.5), y: cy } : { x: cx, y: spot(s.y, h, -0.5) }, into = flat ? { x: spot(s.x, w, 1.6), y: cy } : { x: cx, y: spot(s.y, h, 1.6) }
      const there = wayTo(a, home, out, clear)
      if (there.length) return { x: s.x, y: s.y, w, h, way: there, out, in: into }
    }
  }
  return null
}

/** How many trees and the like stand where a pen would, or null if it couldn't be there at all. */
function trees(a: Area, p: { x: number; y: number; w: number; h: number }): number | null {
  const level = a.level[(p.y + 1) * a.w + p.x + 1]
  let n = 0
  for (let y = p.y - 1; y <= p.y + p.h; y++) for (let x = p.x - 1; x <= p.x + p.w; x++) {
    const k = y * a.w + x, within = x >= p.x && y >= p.y && x < p.x + p.w && y < p.y + p.h
    if (!level || a.level[k] !== level || a.barrier?.[k] || (a.blocked[k] && a.blocked[k] !== GROWTH) || (a.hurdle[k] && a.hurdle[k] !== Hurdle.Low) || (within && a.ground[k] !== Ground.Natural)) return null
    if (a.blocked[k]) n++
  }
  return n
}

/** The tiles the fence of a pen stands on, and which way it runs there. */
export function fenceOf(p: Pen): { x: number; y: number; alongX: boolean }[] {
  const all: { x: number; y: number; alongX: boolean }[] = []
  for (let i = 0; i < p.w; i++) for (const y of [p.y, p.y + p.h - 1]) all.push({ x: p.x + i, y, alongX: true })
  for (let j = 1; j < p.h - 1; j++) for (const x of [p.x, p.x + p.w - 1]) all.push({ x, y: p.y + j, alongX: false })
  return all
}

/** Clears the ground and puts up the fence, before the world is first drawn. */
export function build(a: Area, p: Pen) {
  a.props = a.props.filter(o => !about(p, Math.floor(o.x), Math.floor(o.y)) || (!a.blocked[tileAt(a, o.x, o.y)] && !a.hurdle[tileAt(a, o.x, o.y)]))
  for (let y = p.y - 1; y <= p.y + p.h; y++) for (let x = p.x - 1; x <= p.x + p.w; x++) a.blocked[y * a.w + x] = a.hurdle[y * a.w + x] = 0
  for (const { x, y, alongX } of fenceOf(p)) a.hurdle[y * a.w + x] = alongX ? Hurdle.AlongX : Hurdle.AlongY
}

/** Takes away the trees that stand between someone at a spot and whoever looks at them, before the world is first drawn. */
export function open(a: Area, spot: Point) {
  a.props = a.props.filter(o => {
    const k = tileAt(a, o.x, o.y), hides = a.blocked[k] === GROWTH && Math.abs(o.x - spot.x) < 1.9 && o.y > spot.y - 0.6 && o.y < spot.y + 3.6
    if (hides) a.blocked[k] = 0
    return !hides
  })
}

/** Where somebody would be found close to a town: in the open, not behind its houses, with room to walk about them, and better on the way than off it. */
export function besideTown(a: Area, home: Point, town: Site, way: Point[]): Point | null {
  let best: Point | null = null, least = Infinity
  for (let v = -5; v <= 5; v++) for (let u = -5; u <= 5; u++) {
    const p = { x: Math.floor(home.x) + u + 0.5, y: Math.floor(home.y) + v + 0.5 }, d = Math.hypot(p.x - home.x, p.y - home.y), level = a.level[tileAt(a, p.x, p.y)]
    if (d < 3 || d > 5 || (Math.abs(p.x - town.x) < 3.6 && p.y < town.y + 1.5)) continue
    if (![-1, 0, 1].every(j => [-1, 0, 1].every(i => { const k = tileAt(a, p.x + i, p.y + j); return !a.blocked[k] && !a.hurdle[k] && a.level[k] === level }))) continue
    const off = Math.min(...way.map(q => Math.hypot(q.x - p.x, q.y - p.y)))
    if (off < least && wayTo(a, home, p).length) { least = off; best = p }
  }
  return best
}

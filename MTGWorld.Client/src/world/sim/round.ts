import { GROWTH, groundAt, Hurdle, rises, stairsAt, tileAt, WATER } from '../area.ts'
import { findTiles, type Point } from '../path.ts'
import { type Actor, turnTo } from './types.ts'
import { barred, shut } from './body.ts'
import type { Sim } from '../sim.ts'

// Being led by a held button, the player goes straight for the cursor, and that is all there is to it in the open. Only once
// they push against something and get nowhere are they taken round it, if there is a way round near by: never up a rise,
// never far, and not round a wall or a fence across the road, which is there to be jumped.

/** After how many seconds of getting nowhere it is looked for, and how little of the way they meant to go counts as nowhere. */
const STALL = 0.2, NOWHERE = 0.35
/** How far ahead the other side is looked for, in tiles, at least and at most; how much longer than straight ahead the way round may be; and by how much it has to bring them nearer. */
const NEAR = 3, FAR = 11, LONGER = 2.2, SPARE = 7, GAIN = 1
/** How far the hand may turn before it means another way, in radians. */
const TURNED = 0.6
/** How long to leave it when there was no way round. */
const AGAIN = 0.8

/** The way round, in straight legs; which way the player was being led as it was found, and to where. */
export interface Round { path: Point[]; led: number; to: Point }
export interface Stall { /** Where they were a moment ago. */ was: Point; from: Point; long: number; meant: number; rest: number; round: Round | null }
export const noStall = (): Stall => ({ was: { x: 0, y: 0 }, from: { x: 0, y: 0 }, long: 0, meant: 0, rest: 0, round: null })

/** Whether the player gets from one spot to another in a straight line without a jump. */
function straight(sim: Sim, a: Actor, x: number, y: number, tx: number, ty: number): boolean {
  const d = Math.hypot(tx - x, ty - y), n = Math.ceil(d / 0.12), r = 0.27
  let was = Infinity
  for (let s = 0; s <= n; s++) {
    const u = x + ((tx - x) * s) / (n || 1), v = y + ((ty - y) * s) / (n || 1)
    let top = 0
    // Where they stand now they stand already, whatever they touch.
    if (s > 1) for (const i of [-r, r]) for (const j of [-r, r]) {
      const k = tileAt(sim.area, u + i, v + j)
      if (shut(sim, a, k) || barred(sim, a, k)) return false
      if (!stairsAt(sim.area, u, v)) top = Math.max(top, groundAt(sim.area, u + i, v + j))
    }
    // Stairs are no rise, on the way up them or as they are come to.
    if (top > was + (sim.area.stairs ? 0.6 : 0)) return false
    was = groundAt(sim.area, u, v)
  }
  return true
}

/** Looks for a way round to a point, or to as near it as one gets; and says no if it is long, or hardly brings them nearer. */
function wayRound(sim: Sim, a: Actor, to: Point): Point[] | null {
  const { area } = sim, { w } = area, start = tileAt(area, a.x, a.y), straightOn = Math.hypot(to.x - a.x, to.y - a.y)
  const tiles = findTiles(area, start, tileAt(area, to.x, to.y), {
    enter: (k, from) => {
      if (shut(sim, a, k) || barred(sim, a, k) || rises(area, from % w, (from / w) | 0, k % w, (k / w) | 0)) return Infinity
      return area.blocked[k] === WATER ? 2.2 : area.blocked[k] === GROWTH ? 1.7 : 1
    },
    diagonal: true, least: 1, limit: 1500,
  })
  const pts = tiles.map(k => ({ x: (k % w) + 0.5, y: ((k / w) | 0) + 0.5 })), end = pts[pts.length - 1]
  let long = 0
  for (let i = 1; i < pts.length; i++) long += Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y)
  if (long > straightOn * LONGER + SPARE || Math.hypot(to.x - end.x, to.y - end.y) > straightOn - GAIN) return null
  pts[0] = { x: a.x, y: a.y }
  const path: Point[] = []
  for (let i = 0; i < pts.length - 1; ) {
    let j = Math.min(pts.length - 1, i + 24)
    while (j > i + 1 && !straight(sim, a, pts[i].x, pts[i].y, pts[j].x, pts[j].y)) j--
    path.push(pts[j])
    i = j
  }
  return path
}

/** Whether it is a wall, a fence or a hole they are held up by, which is there to be jumped: whoever comes up to it square stays there until they do. */
function atBarrier(sim: Sim, way: number): boolean {
  const p = sim.player, h = sim.area.hurdle[tileAt(sim.area, p.x + Math.cos(way) * 0.62, p.y + Math.sin(way) * 0.62)]
  return h !== Hurdle.None && h !== Hurdle.Low
}

/** Forgets that they were held up: they have jumped, let go or been sent somewhere. */
export function unstall(s: Stall) { s.long = s.meant = s.rest = 0; s.round = null }

/** Which way to push, given which way the player is led and how fast that ought to take them: that way, unless they are being taken round something. */
export function round(sim: Sim, s: Stall, x: number, y: number, pace: number, to: Point | undefined, dt: number): [number, number] {
  const p = sim.player, led = Math.atan2(y, x), hard = Math.hypot(x, y)
  // Whoever has been put down elsewhere begins afresh.
  if (Math.hypot(p.x - s.was.x, p.y - s.was.y) > 1) unstall(s)
  s.was = { x: p.x, y: p.y }
  if (s.round) {
    const { round: r } = s, next = () => Math.hypot(r.path[0].x - p.x, r.path[0].y - p.y) < 0.2
    while (r.path.length && next()) r.path.shift()
    if (!r.path.length || Math.abs(turnTo(r.led, led)) > TURNED || straight(sim, p, p.x, p.y, r.to.x, r.to.y)) unstall(s)
  }
  // How far they have come for how far they meant to: by where they are, as one may well tremble on the spot.
  if (!s.long) s.from = { x: p.x, y: p.y }
  s.long += dt
  s.meant += pace * hard * dt
  s.rest -= dt
  if (s.long >= STALL) {
    const come = Math.hypot(p.x - s.from.x, p.y - s.from.y)
    if (come < s.meant * NOWHERE && s.rest <= 0) {
      // One who is held up on the way round as well is better left alone.
      const lost = !!s.round, d = Math.max(NEAR, Math.min(FAR, to ? Math.hypot(to.x - p.x, to.y - p.y) : 6)), goal = { x: p.x + Math.cos(led) * d, y: p.y + Math.sin(led) * d }, path = lost || atBarrier(sim, led) ? null : wayRound(sim, p, goal)
      s.round = path && { path, led, to: goal }
      if (!path) s.rest = AGAIN
    }
    s.long = s.meant = 0
  }
  if (!s.round) return [x, y]
  const n = s.round.path[0], d = Math.hypot(n.x - p.x, n.y - p.y) || 1
  return [((n.x - p.x) / d) * hard, ((n.y - p.y) / d) * hard]
}

import type { Area } from '../src/world/area.ts'
import { findTiles, type Point } from '../src/world/path.ts'
import { type Sim, WALK } from '../src/world/sim.ts'

// A player for the tests, who finds the way to a place and walks it as someone with a mouse would.

const clear = (a: Area, x0: number, y0: number, x1: number, y1: number, pad: number) => {
  const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0) * 5) + 1
  const l = Math.hypot(x1 - x0, y1 - y0) || 1
  const px = (-(y1 - y0) / l) * pad, py = ((x1 - x0) / l) * pad
  for (let s = 0; s <= n; s++) {
    const x = x0 + ((x1 - x0) * s) / n, y = y0 + ((y1 - y0) * s) / n
    for (const m of [-1, 1]) {
      const i = Math.floor(x + px * m), j = Math.floor(y + py * m)
      if (i < 0 || j < 0 || i >= a.w || j >= a.h || a.blocked[j * a.w + i]) return false
    }
  }
  return true
}

/** A walkable way from one point to another as few straight legs, or to as near as one can get. */
function findPath(a: Area, sx: number, sy: number, tx: number, ty: number): Point[] {
  const at = (x: number, y: number) =>
    Math.max(0, Math.min(a.h - 1, Math.floor(y))) * a.w + Math.max(0, Math.min(a.w - 1, Math.floor(x)))
  const goal = at(tx, ty)
  const tiles = findTiles(a, at(sx, sy), goal, {
    // A jump costs a little more than a few steps round.
    enter: k => (a.blocked[k] || (k === goal && a.hurdle[k]) ? Infinity : a.hurdle[k] ? 4 : 1),
    diagonal: true,
    least: 1,
    limit: 30000,
  })
  const pts: Point[] = tiles.map(k => ({ x: (k % a.w) + 0.5, y: ((k / a.w) | 0) + 0.5 }))
  pts[0] = { x: sx, y: sy }
  if (tiles[tiles.length - 1] === goal && tiles.length > 1) pts[pts.length - 1] = { x: tx, y: ty }
  const path: Point[] = []
  let i = 0
  while (i < pts.length - 1) {
    let j = Math.min(pts.length - 1, i + 40)
    while (j > i + 1 && !clear(a, pts[i].x, pts[i].y, pts[j].x, pts[j].y, 0.27)) j--
    path.push(pts[j])
    i = j
  }
  return path
}

/** Walks to a point, jumping what lies in the way, until something is so or the time is up. Says whether it was so. */
export function walk(sim: Sim, x: number, y: number, done: () => boolean, seconds = 90): boolean {
  const p = sim.player, { hurdle, w } = sim.area
  let path: Point[] = [], stale = 0
  for (let t = 0; t < seconds && !done(); t += 1 / 60) {
    // The way is looked for afresh now and then, as a blow or a fall may have moved the walker.
    if ((stale -= 1 / 60) < 0) { path = findPath(sim.area, p.x, p.y, x, y); stale = 3 }
    while (path.length > 1 && Math.hypot(path[0].x - p.x, path[0].y - p.y) < 0.25) path.shift()
    const dx = (path[0]?.x ?? x) - p.x, dy = (path[0]?.y ?? y) - p.y, d = Math.hypot(dx, dy)
    const at = (far: number) => hurdle[Math.floor(p.y + (dy / d) * far) * w + Math.floor(p.x + (dx / d) * far)]
    if (d > 0.1 && !at(0) && at(0.62)) sim.jump()
    const push = Math.min(1, (d * 3) / WALK + 0.1)
    sim.step(1 / 60, d < 0.05 ? { x: 0, y: 0 } : { x: (dx / d) * push, y: (dy / d) * push })
  }
  return done()
}

import { groundAt } from '../src/world/area.ts'
import { findPath, type Point } from '../src/world/path.ts'
import { type Sim, WALK } from '../src/world/sim.ts'

// A player for the tests, who finds the way to a place and walks it as someone with a mouse would.

/** Walks to a point, jumping what lies in the way, until something is so or the time is up. Says whether it was so. */
export function walk(sim: Sim, x: number, y: number, done: () => boolean, seconds = 90): boolean {
  const p = sim.player, { hurdle, w } = sim.area
  let still = 0
  let path: Point[] = [], stale = 0
  for (let t = 0; t < seconds && !done(); t += 1 / 60) {
    // The way is looked for afresh now and then, as a blow or a fall may have moved the walker.
    if ((stale -= 1 / 60) < 0) { path = findPath(sim.area, p.x, p.y, x, y); stale = 3 }
    while (path.length > 1 && Math.hypot(path[0].x - p.x, path[0].y - p.y) < 0.25) path.shift()
    const dx = (path[0]?.x ?? x) - p.x, dy = (path[0]?.y ?? y) - p.y, d = Math.hypot(dx, dy)
    const at = (far: number) => hurdle[Math.floor(p.y + (dy / d) * far) * w + Math.floor(p.x + (dx / d) * far)]
    const up = groundAt(sim.area, p.x + (dx / d) * 0.62, p.y + (dy / d) * 0.62) > groundAt(sim.area, p.x, p.y)
    still = Math.hypot(p.vx, p.vy) < 0.4 ? still + 1 / 60 : 0
    if (d > 0.1 && ((!at(0) && at(0.62)) || up || still > 0.15)) sim.jump()
    const push = Math.min(1, (d * 3) / WALK + 0.1)
    sim.step(1 / 60, d < 0.05 ? { x: 0, y: 0 } : { x: (dx / d) * push, y: (dy / d) * push })
  }
  return done()
}

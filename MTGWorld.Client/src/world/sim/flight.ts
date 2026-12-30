import { groundAt, Hurdle, tileAt } from '../area.ts'
import { barred, floor, lift, shut } from './body.ts'
import { type Actor, GRAVITY, LEAP, STEP } from './types.ts'
import type { Sim } from '../sim.ts'

// The long jump: over something in the way, or from one level of the ground to another. It lasts for two ordinary ones, so
// that whoever jumps in time to the music gets across the land without falling out of it, and is no higher than they are, or
// one could get up where nobody is meant to. It ends when it should wherever the ground is there, up a step, down one or level.

/** How high a jump goes; and from how far off what is in the way counts, at a full walk, and at the least. */
const HIGH = LEAP ** 2 / (2 * GRAVITY), REACH = 2.2, LEAST = 0.7

const top = (sim: Sim, p: Actor, x: number, y: number) => groundAt(sim.area, x, y) * STEP + floor(sim, p, x, y)

/** How far a jump that way has to go to be past what is in the way, or on the other level, or 0 if there is nothing that calls for a long one. Speed is as a part of a full walk. */
export function crossing(sim: Sim, dx: number, dy: number, speed: number): number {
  const p = sim.player, here = lift(sim, p), reach = Math.max(LEAST, REACH * speed)
  let over = false
  for (let d = 0.1; d <= (over ? reach + 2 : reach); d += 0.1) {
    const x = p.x + dx * d, y = p.y + dy * d, k = tileAt(sim.area, x, y), rise = top(sim, p, x, y) - here
    if (shut(sim, p, k)) return over ? d : 0
    if (barred(sim, p, k)) {
      // The chasms of a dungeon are measured for short jumps, from one thing to stand on to the next.
      if (sim.area.kind === 'dungeon' && sim.area.hurdle[k] === Hurdle.Pit) return 0
      over = true
    } else if (over) return d + 0.4
    else if (rise > HIGH) return 0
    else if (Math.abs(rise) > 0.01) return d + 0.35
  }
  return over ? reach : 0
}

/** How high the ground is where somebody comes down who goes on like this for so long, or where something stops them. */
function under(sim: Sim, vx: number, vy: number, long: number, most: number): number {
  const p = sim.player, far = Math.hypot(vx, vy) * long, n = Math.ceil(far / 0.25)
  let at = Math.min(most, top(sim, p, p.x, p.y))
  for (let i = 1; i <= n; i++) {
    const x = p.x + (vx * long * i) / n, y = p.y + (vy * long * i) / n, h = top(sim, p, x, y)
    if (shut(sim, p, tileAt(sim.area, x, y)) || h > most) break
    at = h
  }
  return at
}

/** Takes off on a jump that is to last so long, going that way at that speed. */
export function takeOff(sim: Sim, vx: number, vy: number, long: number) {
  const p = sim.player, here = lift(sim, p), rise = under(sim, vx, vy, long, here + HIGH - 0.05) - here
  p.vz = (2 * HIGH * (1 + Math.sqrt(1 - rise / HIGH))) / long
  sim.heft = p.vz ** 2 / (2 * HIGH)
  sim.span = long
}

/** Sees to it, on the way down, that it ends when it should, even if the player has turned meanwhile. */
export function comeDown(sim: Sim, dt: number) {
  const p = sim.player, left = sim.span - sim.aloft
  if (p.vz >= 0 || left < 0.05) return
  const up = lift(sim, p), fall = up - under(sim, p.vx, p.vy, left, up)
  sim.heft = Math.max(0, Math.min(GRAVITY * 1.5, (2 * (fall + p.vz * left)) / (left * (left + dt))))
}

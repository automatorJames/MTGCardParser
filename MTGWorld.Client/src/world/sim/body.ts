import { Black, Ground, groundAt, GROWTH, Hurdle, rises, SOLID, stairsAt, tileAt, WATER, wetAt } from '../area.ts'
import { type Actor, BRUSH, GRAVITY, LEAP, LEDGE, SINK, STEP, SURFACE, turnTo } from './types.ts'
import { stop } from './walk.ts'
import type { Sim } from '../sim.ts'

// What holds bodies up, and what stops them.

/** How high one must be to clear a low obstacle. */
const CLEARS = 0.2

/** Whether the player is over water; only they ever go in. */
export function over(sim: Sim, a: Actor, x = a.x, y = a.y): boolean { return a === sim.player && wetAt(sim.area, x, y) }

export function footing(sim: Sim, a: Actor): number {
  const me = a === sim.player, k = tileAt(sim.area, a.x, a.y)
  if (over(sim, a) && grounded(sim, a)) return Math.max(sim.knack.wade, sim.kit.wade)
  if (me && sim.area.blocked[k] === GROWTH) return BRUSH
  return (sim.area.kind !== 'dungeon' && sim.area.region[k] === Black ? 0.85 : 1) * (me && (sim.area.ground[k] === Ground.Road || sim.area.ground[k] === Ground.Bridge) ? sim.knack.road * sim.kit.road : 1)
}

/** How high an actor's feet are, wherever it is. */
export function lift(sim: Sim, a: Actor): number { return groundAt(sim.area, a.x, a.y) * STEP + a.z }

/** Puts an actor somewhere near without lifting or lowering it, whatever the ground does. */
export function place(sim: Sim, a: Actor, x: number, y: number) {
  const was = lift(sim, a)
  a.x = x
  a.y = y
  a.z += was - lift(sim, a)
}

export function open(sim: Sim, a: Actor, angle: number, far: number, leaps = !!a.traits?.jumps): boolean {
  const x = a.x + Math.cos(angle) * far, y = a.y + Math.sin(angle) * far
  if (x < 1 || y < 1 || x > sim.area.w - 1 || y > sim.area.h - 1) return false
  const k = tileAt(sim.area, x, y)
  // The player is led round a stone as round a tree, unless they jump it.
  return !shut(sim, a, k) && (!barred(sim, a, k) || (leaps && !(a === sim.player && sim.area.hurdle[k] === Hurdle.Low)))
}

/** Whether a tile can't be gone onto at all, and whether something on it has to be jumped. For the player, water is neither. */
export function shut(sim: Sim, a: Actor, k: number): boolean { const b = sim.area.blocked[k]; return b === SOLID || (b === WATER && a !== sim.player) || (b === GROWTH && a.mood !== 'squeeze' && !(a === sim.player && sim.knack.woods?.[k])) }

export function barred(sim: Sim, a: Actor, k: number): boolean { return sim.area.hurdle[k] > 0 && !(a === sim.player && sim.area.hurdle[k] === Hurdle.Pit && sim.area.ground[k] === Ground.Bridge) }

export function drive(sim: Sim, a: Actor, vx: number, vy: number, dt: number, grip: number) {
  const t = 1 - Math.exp(-grip * dt)
  a.vx += (vx - a.vx) * t
  a.vy += (vy - a.vy) * t
  const fade = Math.exp(-7 * dt)
  a.kx *= fade
  a.ky *= fade
  // Everyone but the player hops up a rise without being told.
  const v = Math.hypot(vx, vy)
  if (a !== sim.player && v > 0.3 && grounded(sim, a) && ledgeAhead(sim, a, vx / v, vy / v)) a.vz = LEAP * 0.95
  const ox = a.x, oy = a.y, was = lift(sim, a), steps = !!sim.area.stairs && a.vz <= 0 && grounded(sim, a)
  const nx = a.x + (a.vx + a.kx) * dt
  if (free(sim, a, nx, a.y)) a.x = nx
  else if (vx) slip(sim, a, 0, Math.abs(a.vx) * dt, nx - a.x)
  const ny = a.y + (a.vy + a.ky) * dt
  if (free(sim, a, a.x, ny)) a.y = ny
  else if (vy) slip(sim, a, Math.abs(a.vy) * dt, 0, ny - a.y)
  a.z += was - lift(sim, a)
  // Down stairs one walks, and doesn't drop from step to step.
  if (steps && (stairsAt(sim.area, ox, oy) || stairsAt(sim.area, a.x, a.y))) a.z = floor(sim, a)
  const moved = Math.hypot(a.x - ox, a.y - oy)
  if (grounded(sim, a)) a.stride += moved
  if (Math.hypot(vx, vy) > 0.3) a.facing += turnTo(a.facing, Math.atan2(vy, vx)) * (1 - Math.exp(-16 * dt))
  if (moved < 0.0005) { a.vx *= 0.8; a.vy *= 0.8 }
  fall(sim, a, dt)
}

/** Walking square into the corner of something slides round it rather than stopping dead. */
export function slip(sim: Sim, a: Actor, sx: number, sy: number, ahead: number) {
  for (const s of [-1, 1]) {
    const px = sy > 0 ? 0 : s, py = sy > 0 ? s : 0, by = (sx + sy) * 0.7
    const ax = sy > 0 ? ahead : 0, ay = sy > 0 ? 0 : ahead
    if (free(sim, a, a.x + ax + px * 0.3, a.y + ay + py * 0.3) && free(sim, a, a.x + px * by, a.y + py * by)) { a.x += px * by; a.y += py * by; return }
  }
}

export function free(sim: Sim, a: Actor, x: number, y: number): boolean {
  const { w, h } = sim.area, r = Math.min(0.4, 0.24 * Math.max(1, a.size))
  if (tooHigh(sim, a, x, y, r)) return false
  // Over an obstacle already, or high enough to clear one, nothing about it stops anyone.
  let over = a.z > CLEARS
  for (const u of [-r, r])
    for (const v of [-r, r]) {
      const i = Math.floor(x + u), j = Math.floor(y + v)
      if (i < 0 || j < 0 || i >= w || j >= h || shut(sim, a, j * w + i)) return false
      if (barred(sim, a, j * w + i) && !over) {
        if (!touchesHurdle(sim, a, r)) return false
        over = true
      }
    }
  return true
}

/** Whether going to a point near by runs into the face of a rise that the feet aren't above. */
export function tooHigh(sim: Sim, a: Actor, x: number, y: number, r: number): boolean {
  const top = lift(sim, a) + (sim.area.stairs ? 0.3 : 0.1), high = (u: number, v: number) => (over(sim, a, u, v) ? -SINK : groundAt(sim.area, u, v) * STEP) > top
  if (high(x, y)) return true
  // Having stepped down off a rise the body still overlaps it, which mustn't hold it there.
  const shoulders = (u: number, v: number, pu: number, pv: number) =>
    high(x + u, y + v) || [-r, r].some(s => high(x + u + pu * s, y + v + pv * s) && !high(a.x + pu * s, a.y + pv * s) && !high(a.x + u + pu * s, a.y + v + pv * s))
  const dx = x - a.x, dy = y - a.y
  return (dx !== 0 && shoulders(Math.sign(dx) * r, 0, 0, 1)) || (dy !== 0 && shoulders(0, Math.sign(dy) * r, 1, 0))
}

export function touchesHurdle(sim: Sim, a: Actor, r: number): boolean {
  const { w } = sim.area
  for (const u of [-r, r]) for (const v of [-r, r]) if (barred(sim, a, Math.floor(a.y + v) * w + Math.floor(a.x + u))) return true
  return false
}

export function hurdleAhead(sim: Sim, a: Actor, dx: number, dy: number): boolean {
  const { hurdle } = sim.area
  return !hurdle[tileAt(sim.area, a.x, a.y)] && hurdle[tileAt(sim.area, a.x + dx * 0.62, a.y + dy * 0.62)] > 0
}

export function ledgeAhead(sim: Sim, a: Actor, dx: number, dy: number): boolean {
  return rises(sim.area, a.x, a.y, a.x + dx * 0.62, a.y + dy * 0.62)
}

/** How high the thing is that a walker's middle is over: the top of a log or a wall can be stood on. */
export function floor(sim: Sim, a: Actor, x = a.x, y = a.y): number {
  if (over(sim, a, x, y)) return -SINK
  const u = sim.area.hurdle[tileAt(sim.area, x, y)]
  // A stone holds up only who comes down on the middle of it: at its edge one is over it.
  if (u === Hurdle.Low) return Math.hypot(x - Math.floor(x) - 0.5, y - Math.floor(y) - 0.5) < 0.34 ? LEDGE : 0
  return u === Hurdle.AlongX || u === Hurdle.AlongY ? LEDGE : 0
}

export function grounded(sim: Sim, a: Actor): boolean { return a.vz <= 0 && a.z <= floor(sim, a) + 0.001 }

export function fall(sim: Sim, a: Actor, dt: number) {
  const wet = over(sim, a), pit = !wet && sim.area.hurdle[tileAt(sim.area, a.x, a.y)] === Hurdle.Pit
  const top = floor(sim, a), was = a.z
  if (a.vz > 0 || a.z > top || pit) {
    a.vz -= (a === sim.player ? sim.heft : a.heft ?? GRAVITY) * dt
    a.z += a.vz * dt
    if (wet && was > SURFACE !== a.z > SURFACE) sim.happen('splash', a, a.vz < 0 ? -a.vz * (a === sim.player && sim.span ? (sim.span * GRAVITY) / (2 * LEAP) : 1) : 1)
    if (pit && a.z < -0.05) { a.mood = 'fallen'; a.timer = 0.55; stopFor(sim, a); sim.happen('fall', a); return }
    // On the way up over the lip of a step a long jump only brushes it.
    if (!pit && a.z <= top && a === sim.player && sim.span && a.vz > 0) a.z = top + 0.002
    else if (!pit && a.z <= top) {
      // A long jump comes down softly, but it does come down.
      if ((a.vz < -3 || (a === sim.player && sim.span > 0)) && !wet) sim.happen('land', a)
      a.z = top
      a.vz = 0
      if (a === sim.player) sim.heft = GRAVITY
    }
  } else a.z = top
  if (a.z === 0 && !touchesHurdle(sim, a, 0.24)) { a.safeX = a.x; a.safeY = a.y }
}

export function stopFor(sim: Sim, a: Actor) {
  a.vx = a.vy = a.kx = a.ky = 0
  if (a === sim.player) stop(sim)
}

/** Down a hole: a moment out of sight, then back on the ground one jumped from, no worse for it. */
export function climbOut(sim: Sim, a: Actor, dt: number) {
  a.timer -= dt
  a.z = Math.max(-1.6, a.z + a.vz * dt)
  a.vz -= GRAVITY * dt
  if (a.timer > 0) return
  a.x = a.safeX
  a.y = a.safeY
  a.z = a.vz = 0
  a.mood = a === sim.player || !a.traits ? 'idle' : a.fled ? 'flee' : 'home'
  a.timer = 1
  if (a === sim.player) sim.grace = Math.max(sim.grace, 0.8)
}

import { Ground, tileAt } from '../area.ts'
import { type Behavior, rollMob, type Traits } from '../mobs.ts'
import type { Actor, Look } from './types.ts'
import type { Sim } from '../sim.ts'

// Who there is in the world.

export function actor(sim: Sim, look: Look, region: number, name: string, traits: Traits | null, x: number, y: number): Actor {
  return {
    id: sim.nextId++, look, region, name, traits, size: traits?.size ?? 1, x, y, z: 0, vx: 0, vy: 0, vz: 0, kx: 0, ky: 0,
    facing: sim.random() * 6.28, stride: 0, mood: 'idle', timer: sim.random() * 3, stun: 0, numb: 0, grit: 0, fedUp: false, running: 0, gait: 'press', gaitPace: 1, gaitGoal: 1, gaitLeft: 0, route: [], replan: 0, nerve: 16 + sim.random() * 12, side: 1,
    hx: x, hy: y, tx: x, ty: y, bx: x, by: y, safeX: x, safeY: y, best: Infinity, round: false, vain: 0, antic: 'glare', anticWas: 'glare', variant: 0, lines: [], said: 0, waits: 0,
  }
}

/** Puts one mob into the overworld. */
export function spawn(sim: Sim, behavior: Behavior, x: number, y: number, strength: number, region = sim.world.region[tileAt(sim.world, x, y)]): Actor {
  const t = rollMob(behavior, region, strength, sim.random)
  const a = actor(sim, t.look, region, t.name, t, x, y)
  if (behavior === 'ambush') { a.mood = 'hidden'; a.timer = 0 }
  if (behavior === 'guard') a.facing = Math.PI / 2
  sim.mobs.push(a)
  return a
}

export function populate(sim: Sim) {
  const { w, h, blocked, hurdle, sites, ground } = sim.world
  sim.reached = flood(sim)
  // The further from where the player starts, the harder.
  const hardness = (x: number, y: number) => {
    const far = Math.hypot(x - sim.player.x, y - sim.player.y) / (w * 0.6)
    return Math.max(1, Math.min(5, 1 + Math.floor(far * 3.2 + sim.random() * 1.6)))
  }
  const scatter = (behavior: Behavior, count: number, apart: number, away: number, fits: (x: number, y: number) => boolean = () => true) => {
    for (let tries = 0, n = 0; tries < 30000 && n < count; tries++) {
      const x = Math.floor(sim.random() * w), y = Math.floor(sim.random() * h), k = y * w + x
      if (blocked[k] || hurdle[k] || !sim.reached[k] || !fits(x, y)) continue
      if (Math.hypot(x - sim.player.x, y - sim.player.y) < away) continue
      if (sites.some(s => Math.hypot(s.x - x, s.y - y) < 5)) continue
      if (sim.mobs.some(f => Math.hypot(f.x - x, f.y - y) < apart)) continue
      spawn(sim, behavior, x + 0.5, y + 0.5, hardness(x, y))
      n++
    }
  }
  // Every place that matters has someone standing before it.
  for (const s of sites) {
    if (s.kind === 'keep') spawn(sim, 'guard', s.ex + 1.1, s.ey + 0.2, 5, s.region)
    else if (s.kind === 'dungeon') spawn(sim, 'guard', s.ex + 1, s.ey, hardness(s.x, s.y), s.region)
    else if (s.kind === 'shrine') spawn(sim, 'guard', s.x, s.y, hardness(s.x, s.y), s.region)
  }
  // Ambushers lie beside the roads, where people pass.
  const byRoad = (x: number, y: number) => {
    if (ground[y * w + x] !== Ground.Natural) return false
    for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) if (ground[(y + v) * w + x + u] === Ground.Road) return true
    return false
  }
  const many = (w * h) / 42000
  scatter('ambush', Math.round(16 * many), 9, 14, byRoad)
  scatter('flee', Math.round(5 * many), 12, 18)
  scatter('roam', Math.round(85 * many), 6, 9)
}

export function flood(sim: Sim): Uint8Array {
  const { w, blocked } = sim.world
  const seen = new Uint8Array(blocked.length)
  const todo = [tileAt(sim.world, sim.player.x, sim.player.y)]
  seen[todo[0]] = 1
  while (todo.length) {
    const k = todo.pop()!
    for (const n of [k - 1, k + 1, k - w, k + w]) if (n >= 0 && n < seen.length && !seen[n] && !blocked[n]) { seen[n] = 1; todo.push(n) }
  }
  return seen
}

import { groundAt, Hurdle, tileAt, WATER } from '../src/world/area.ts'
import { rng } from '../src/world/rng.ts'
import { type Actor, Sim, SLASH } from '../src/world/sim.ts'
import { DT } from './field.ts'

// Players for the tests who would rather not be caught, set against whoever roams the real maps.

/** What a player does about being chased: how long they take to run, whether they look where they are going, how many of their chances to strike they take, how soon they see one, how long the cursor is on its way back to whoever is behind them, and how far off the mark it ends; and how often they jump what has to be jumped. */
export interface Hand { late: number; looks: boolean; strikes: number; quick: number; flick: number; off: number; jumps: number }
export const HANDS = {
  good: { late: 0.35, looks: true, strikes: 0.8, quick: 0.2, flick: 0.12, off: 0.3, jumps: 1 },
  careless: { late: 0.85, looks: false, strikes: 0.5, quick: 0.3, flick: 0.2, off: 0.8, jumps: 0.6 },
  runner: { late: 0.35, looks: true, strikes: 0, quick: 1, flick: 0, off: 0, jumps: 1 },
} satisfies Record<string, Hand>

export interface Chase { caught: boolean; took: number; hits: number; near: number; begun: number; a: Actor; land: number; why: string }

/** How far about them they look, and how fast a hand brings the cursor round, as a share of the way in a second. */
const SEES = 9, HAND = 14
const R = 11, N = R * 2 + 1
/** How long it takes to get to each of the tiles about a middle one, in tiles of open ground, for the player or for a mob. */
function reachOf(sim: Sim, cx: number, cy: number, x: number, y: number, a: Actor | null, shy?: Actor): { d: Float64Array; from: Int32Array } {
  const { w, h, blocked, hurdle } = sim.area, d = new Float64Array(N * N).fill(Infinity), from = new Int32Array(N * N).fill(-1)
  const at = (i: number, j: number) => (j - cy + R) * N + (i - cx + R), todo: number[] = []
  const i0 = Math.floor(x), j0 = Math.floor(y)
  if (Math.abs(i0 - cx) > R || Math.abs(j0 - cy) > R) return { d, from }
  d[at(i0, j0)] = 0
  todo.push(at(i0, j0))
  const cost = (k: number, was: number) => {
    const wet = blocked[k] === WATER
    if (blocked[k] && !(wet && !a)) return Infinity
    if (hurdle[k] && a && !a.traits!.jumps) return Infinity
    const up = groundAt(sim.area, k % w, (k / w) | 0) > groundAt(sim.area, was % w, (was / w) | 0) || (!a && !wet && blocked[was] === WATER)
    return (wet ? 2.1 : 1) + (hurdle[k] === Hurdle.Pit ? 3 : hurdle[k] ? 0.6 : 0) + (up ? 0.4 : 0)
  }
  for (let n = 0; n < todo.length; n++) {
    const s = todo[n], i = (s % N) - R + cx, j = ((s / N) | 0) - R + cy
    for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) {
      const ii = i + u, jj = j + v
      if ((!u && !v) || ii < 1 || jj < 1 || ii > w - 2 || jj > h - 2 || Math.abs(ii - cx) > R || Math.abs(jj - cy) > R) continue
      if (u && v && (blocked[j * w + ii] || blocked[jj * w + i] || hurdle[j * w + ii] || hurdle[jj * w + i])) continue
      const near = shy ? Math.max(0, 3.5 - Math.hypot(ii + 0.5 - shy.x, jj + 0.5 - shy.y)) : 0, t = d[s] + (cost(jj * w + ii, j * w + i) + near * 1.5) * (u && v ? 1.414 : 1), k = at(ii, jj)
      if (t < d[k] - 1e-6) { d[k] = t; from[k] = s; todo.push(k) }
    }
  }
  return { d, from }
}

/** Whether one could walk straight there without a jump or a swim. */
function plain(sim: Sim, x: number, y: number): boolean {
  const p = sim.player, dx = x - p.x, dy = y - p.y, d = Math.hypot(dx, dy) || 1, here = groundAt(sim.area, p.x, p.y)
  for (let s = 0.3; s < d; s += 0.3) for (const u of [-0.3, 0.3]) {
    const qx = p.x + (dx / d) * s - (dy / d) * u, qy = p.y + (dy / d) * s + (dx / d) * u, k = tileAt(sim.area, qx, qy)
    if (sim.area.blocked[k] || sim.area.hurdle[k] || groundAt(sim.area, qx, qy) > here) return false
  }
  return true
}

/** The way away from a mob for one who looks about: to wherever they are long before it is, and from which there is further to go. was is where they were off to already, which they don't change for little, nor turn on their heel. */
function plan(sim: Sim, a: Actor, was?: { x: number; y: number }): { x: number; y: number }[] {
  const p = sim.player, cx = Math.floor(p.x), cy = Math.floor(p.y), me = reachOf(sim, cx, cy, p.x, p.y, null, a), it = reachOf(sim, cx, cy, a.x, a.y, a)
  const v = Math.hypot(p.vx, p.vy) || 1
  let best = -Infinity, to = -1
  for (let k = 0; k < N * N; k++) {
    if (me.d[k] === Infinity) continue
    const lead = Math.min(14, it.d[k]) - me.d[k], i = (k % N) - R + cx + 0.5, j = ((k / N) | 0) - R + cy + 0.5
    const score = Math.min(lead, 6) * 1.5 + Math.min(me.d[k], SEES) * 0.8 + (lead < 0.8 ? -20 : 0) + (was && Math.hypot(i - was.x, j - was.y) < 2.5 && me.d[k] > 2 ? 4 : 0) + (was ? (i - p.x) * (p.vx / v) + (j - p.y) * (p.vy / v) : 0) * 0.15
    if (score > best) { best = score; to = k }
  }
  const way: { x: number; y: number }[] = []
  for (let k = to; k >= 0 && me.from[k] >= 0; k = me.from[k]) way.unshift({ x: (k % N) - R + cx + 0.5, y: ((k / N) | 0) - R + cy + 0.5 })
  return way
}

/** One goes by a mob where it lives, on the way to somewhere else, and it sees them. From there on they only want to get away. Null if it never did. */
export function evade(sim: Sim, a: Actor, hand: Hand, seed: number): Chase | null {
  const r = rng(seed), p = sim.player, { w, blocked, hurdle } = sim.world
  ;(sim as unknown as { random(): number }).random = rng(seed + 5)
  sim.held = 12
  sim.mobs = sim.actors = [a]
  sim.encounter = null
  sim.happenings.length = 0
  Object.assign(a, { x: a.hx, y: a.hy, bx: a.hx, by: a.hy, tx: a.hx, ty: a.hy, z: 0, vx: 0, vy: 0, vz: 0, kx: 0, ky: 0, mood: 'idle', timer: 1, stun: 0, numb: 0, grit: 0, fedUp: false, running: 0, route: [], mind: undefined, side: 1, best: Infinity, vain: 0, pin: undefined })
  if (a.traits!.behavior === 'ambush') { a.mood = 'hidden'; a.timer = 0 }
  let k = -1, way = 0
  for (let n = 0; n < 40 && k < 0; n++) {
    way = r() * 6.28
    const far = a.traits!.sight + 1.5 + r() * 1.5, q = tileAt(sim.world, a.x + Math.cos(way) * far, a.y + Math.sin(way) * far)
    if (sim.reached[q] && !blocked[q] && !hurdle[q]) k = q
  }
  if (k < 0 || !sim.teleport((k % w) + 0.5, ((k / w) | 0) + 0.5)) return null
  sim.grace = sim.shield = 0; sim.away = false; sim.sinceSwing = sim.sinceFirst = 9
  const aside = (r() - 0.5) * 8, to = { x: a.x - Math.cos(way) * 8 - Math.sin(way) * aside, y: a.y - Math.sin(way) * 8 + Math.cos(way) * aside }
  let t = 0
  for (; t < 6 && a.mood !== 'notice' && a.mood !== 'chase'; t += DT) { const d = Math.hypot(to.x - p.x, to.y - p.y) || 1; sim.step(DT, { x: (to.x - p.x) / d, y: (to.y - p.y) / d }) }
  if (a.mood !== 'notice' && a.mood !== 'chase') return null
  const land = sim.world.region[tileAt(sim.world, a.x, a.y)], begun = Math.hypot(a.x - p.x, a.y - p.y)
  let led = { x: 0, y: 0 }, steer = { x: (to.x - p.x) / 8, y: (to.y - p.y) / 8 }, think = hand.late, road: { x: number; y: number }[] = [], near = Infinity, hits = 0, seen = 0, still = 0, chance = true, leapt = true, wasStun = 0, miss = 0
  const end = (caught: boolean, why: string): Chase => ({ caught, took: t, hits, near, begun, a, land, why })
  for (t = 0; t < 45; t += DT) {
    const dx = a.x - p.x, dy = a.y - p.y, d = Math.hypot(dx, dy)
    if (sim.encounter) return end(true, 'caught')
    if (!sim.actors.includes(a)) return end(false, 'parried')
    if (d > 13) return end(false, 'far')
    if (a.mood === 'home' && (d > 7 || a.numb > 10)) return end(false, a.numb > 10 ? 'beaten' : 'gave up')
    if (a.stun > wasStun + 0.1) hits++
    wasStun = a.stun
    if (a.mood === 'chase') near = Math.min(near, d)
    if ((think -= DT) <= 0) {
      if (hand.looks) { road = plan(sim, a, road.at(-1)); think = 0.4 }
      else { const off = Math.atan2(-dy, -dx) + (r() - 0.5) * 1.1; steer = { x: Math.cos(off), y: Math.sin(off) }; think = 0.7 + r() * 0.5; leapt = r() < hand.jumps }
    }
    if (road.length) {
      while (road.length > 1 && Math.hypot(road[0].x - p.x, road[0].y - p.y) < 0.3) road.shift()
      let n = Math.min(road.length, 7) - 1
      while (n > 0 && !plain(sim, road[n].x, road[n].y)) n--
      if (n > 0) road.splice(0, n)
      const q = Math.hypot(road[0].x - p.x, road[0].y - p.y) || 1
      steer = { x: (road[0].x - p.x) / q, y: (road[0].y - p.y) / q }
    }
    still = Math.hypot(p.vx, p.vy) < 0.4 ? still + DT : 0
    const s = Math.hypot(steer.x, steer.y) || 1, ux = steer.x / s, uy = steer.y / s, on = tileAt(sim.area, p.x, p.y), next = tileAt(sim.area, p.x + ux * 0.62, p.y + uy * 0.62)
    const bar = (!hurdle[on] && hurdle[next] > 0) || groundAt(sim.area, p.x + ux * 0.62, p.y + uy * 0.62) > groundAt(sim.area, p.x, p.y) || (blocked[on] === WATER && blocked[next] !== WATER)
    if ((bar && (hand.looks || leapt)) || still > (hand.looks ? 0.15 : 0.4)) { sim.jump(); if (still) still = -0.3 }
    // A mob that comes within reach is a chance to strike, taken or missed; and there is another if it stays there.
    const reach = d < SLASH.reach + 0.1 + (a.traits!.girth[0] * a.size) * 0.6 && a.stun <= 0 && a.mood === 'chase'
    seen = reach ? seen + DT : 0
    if (!reach) chance = true
    if (seen > 0.7) { seen = 0; chance = true }
    if (reach && chance && seen > hand.quick && sim.sinceSwing > SLASH.time) { chance = false; if (r() < hand.strikes) { sim.swing(Math.atan2(uy, ux)); miss = (r() - 0.5) * 2 * hand.off } }
    const turn = 1 - Math.exp(-HAND * DT)
    led = { x: led.x + (ux - led.x) * turn, y: led.y + (uy - led.y) * turn }
    sim.step(DT, { ...led, aim: sim.sinceSwing < hand.flick ? Math.atan2(uy, ux) : Math.atan2(dy, dx) + miss })
  }
  return end(false, 'time')
}

/** The roamers of a few worlds at a few times in the game, each of them met once. */
export function* chases(hand: Hand, worlds: readonly (readonly [seed: number, released: number])[], many: number, make: (seed: number) => Sim['world']): Generator<Chase> {
  for (const [seed, released] of worlds) {
    const sim = new Sim(seed, seed % 5, make(seed), { released }), all = sim.mobs.filter(a => a.traits?.behavior === 'roam' && !a.mind && !a.post), r = rng(seed * 31 + released)
    for (let n = 0; n < many && all.length; n++) {
      const a = all.splice(Math.floor(r() * all.length), 1)[0], one = evade(sim, a, hand, 1000 + n * 7919 + seed)
      if (one) yield one
    }
  }
}

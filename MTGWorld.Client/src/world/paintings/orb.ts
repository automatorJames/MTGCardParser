import { type Area, Colorless } from '../area.ts'
import type { Plan } from '../rooms/plan.ts'
import { lookAt } from '../sim/places.ts'
import type { Sim } from '../sim.ts'
import { canvas } from './canvas.ts'

// Chaos Orb: it is flipped onto the table, turning over at least once, and whatever it comes down on is destroyed. Here the
// floor is the table. The tiles it hits turn over, and anyone on them goes with them.

export const W = 17, H = 22
/** The tiles that can turn, from one corner to the other; and how far from its middle the orb touches them. */
export const TABLE = [2, 5, 14, 16] as const, TOUCH = 1.55
/** How long the orb is in the air, how long a tile takes to turn over, and how long it is gone. */
export const TOSS = 1.25, REST = 0.35, TURN = 0.4, GONE = 2.6

export interface Orb { x: number; y: number; from: [number, number]; to: [number, number]; /** Time since it was tossed; it is down from TOSS on. */ t: number; /** For every tile, how long ago it was hit, or -1. */ hit: Float32Array; thrown: number }
const states = new WeakMap<Area, Orb>()
export const orbOf = (a: Area): Orb => states.get(a)!
export const onTable = (x: number, y: number): boolean => x >= TABLE[0] && x <= TABLE[2] && y >= TABLE[1] && y <= TABLE[3]
/** How far over a tile has turned: 0 is as it was, 1 is gone. */
export const turned = (hit: number): number => (hit < 0 ? 0 : hit < TURN ? hit / TURN : hit < GONE - TURN ? 1 : Math.max(0, (GONE - hit) / TURN))

export const orb: Plan = {
  name: 'painted orb',
  make() {
    const area = canvas({
      name: 'Chaos Orb', plan: 'painted orb', region: Colorless, w: W, h: H, out: [8.5, 18.2], chest: [8.5, 2.6], solid: (x, y) => (y >= TABLE[1] && y <= TABLE[3] && !onTable(x, y)) || (y < TABLE[1] && (x < 5 || x > 11)) || (y > TABLE[3] && (x < 3 || x > 13)),
      lines: ['It had been under the table all this time.', 'You shut it. Something overhead goes on turning.'],
      sites: [{ name: 'House Rules', piece: 'notice', x: 5.5, y: 17.6, tall: 1.4, prompt: 'Read the house rules', act: lookAt, lines: ['IF IT TURNS OVER AT LEAST ONCE, WHATEVER IT TOUCHES IS DESTROYED. That includes you, but only for a moment.', 'NO TEARING IT UP AND SCATTERING THE PIECES. We know who you are.', 'Watch for its shadow.'] }],
    })
    states.set(area, { x: 8.5, y: 10.5, from: [8.5, 10.5], to: [8.5, 10.5], t: TOSS, hit: new Float32Array(W * H).fill(-1), thrown: 0 })
    return area
  },
}

export function stepOrb(sim: Sim, dt: number) {
  const o = orbOf(sim.area), p = sim.player, { hit } = o
  for (let k = 0; k < hit.length; k++) if (hit[k] >= 0 && (hit[k] += dt) > GONE) hit[k] = -1
  const before = o.t
  o.t += dt
  if (before < TOSS && o.t >= TOSS) {
    [o.x, o.y] = o.to
    for (let y = TABLE[1]; y <= TABLE[3]; y++) for (let x = TABLE[0]; x <= TABLE[2]; x++) if (Math.hypot(x + 0.5 - o.x, y + 0.5 - o.y) < TOUCH) hit[y * W + x] = 0
    sim.happenAt('orbdown', { x: o.x, y: o.y, region: Colorless })
  }
  if (o.t > TOSS + REST) {
    // It goes for where the player is headed, more or less: fair warning is all there is.
    const near = p.y < TABLE[3] + 1.5 && p.y > TABLE[1] - 0.5, r = () => sim.random() - 0.5, clamp = (v: number, a: number, b: number) => Math.max(a, Math.min(b, v))
    const x = near ? p.x + p.vx * 0.7 + r() * 3 : 8.5 + r() * 10, y = near ? p.y - 0.8 + p.vy * 0.6 + r() * 3 : 10.5 + r() * 9
    o.from = [o.x, o.y]
    o.to = [clamp(x, TABLE[0] + 0.5, TABLE[2] + 0.5), clamp(y, TABLE[1] + 0.5, TABLE[3] + 0.5)]
    o.t = 0
  }
  if (o.t < TOSS) { const t = o.t / TOSS; o.x = o.from[0] + (o.to[0] - o.from[0]) * t; o.y = o.from[1] + (o.to[1] - o.from[1]) * t }
  // Whoever stands where there is no floor is thrown back to where there is.
  const at = hit[Math.floor(p.y) * W + Math.floor(p.x)]
  if (sim.blown || p.z > 0.12 || turned(at) < 0.3 || (at > GONE - TURN)) return
  let to = { x: 8.5, y: TABLE[3] + 1.6 }, best = Infinity
  for (let y = Math.floor(p.y) + 3; y <= TABLE[3]; y++) for (let x = TABLE[0]; x <= TABLE[2]; x++) {
    const d = Math.hypot(x + 0.5 - p.x, y + 0.5 - p.y - 4)
    if (hit[y * W + x] < 0 && d < best) { best = d; to = { x: x + 0.5, y: y + 0.5 } }
  }
  o.thrown++
  sim.path = []
  sim.blown = { x: p.x, y: p.y, t: 0, to }
  sim.happen('destroyed', p)
}

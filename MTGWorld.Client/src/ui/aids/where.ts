import type { Sim } from '../../world/sim.ts'
import { errors } from './errors.ts'

// Where the player stands and what goes on there, for a bug report: enough for whoever reads it to go and look.

const round = (n: number) => Math.round(n * 100) / 100

/** The world about the player, in what json can hold. */
export function spot(sim: Sim) {
  const { player: p, area } = sim
  return {
    place: sim.placeName, where: sim.where, area: area.kind, x: round(p.x), y: round(p.y), z: round(p.z), region: sim.regionHere,
    seed: sim.world.seed, color: sim.color, released: sim.released, day: sim.day, hour: round(sim.hour), camera: round(sim.slope),
    encounter: sim.encounter && { with: sim.encounter.foe.name, post: sim.encounter.foe.post ?? null, how: sim.encounter.how },
    speech: sim.speech?.text ?? null, target: sim.target && 'name' in sim.target ? sim.target.name : null,
    near: sim.actors.map(a => ({ a, far: Math.hypot(a.x - p.x, a.y - p.y) })).filter(o => o.far < 14).sort((a, b) => a.far - b.far).slice(0, 12)
      .map(({ a, far }) => ({ name: a.name, look: a.look, post: a.post ?? null, mood: a.mood, far: round(far) })),
  }
}

let sim: Sim | null = null, last: ReturnType<typeof spot> | null = null
/** The world one walks in, or null as one leaves it: where they stood then is kept for a report from the menu. */
export function walking(in_: Sim | null) {
  if (!in_ && sim) last = spot(sim)
  sim = in_
}

/** All that goes with a report from the game. from says where it was asked for. */
export const context = (from: 'world' | 'menu' | 'duel') => ({
  from, world: sim ? spot(sim) : last, errors: errors(),
  page: { address: location.pathname + location.search, viewport: { width: innerWidth, height: innerHeight }, ratio: devicePixelRatio, userAgent: navigator.userAgent, localTime: new Date().toString() },
})

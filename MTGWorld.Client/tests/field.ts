import type { Area } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { type Actor, Sim } from '../src/world/sim.ts'

export const DT = 1 / 60

/** World 7, of which every caller gets a copy; making it the first time is most of what a small test takes. */
export const worldSeven = (): Area => makeOverworld(7)

/** The player alone on a flat open field of green land. */
export function field(): Sim {
  const sim = new Sim(7, 4, worldSeven()), a = sim.world
  a.blocked.fill(0); a.hurdle.fill(0); a.ground.fill(0); a.level.fill(1); a.region.fill(4)
  sim.reached.fill(1)
  a.sites.length = a.props.length = 0
  sim.actors.length = 0
  sim.player.x = sim.player.y = sim.player.safeX = sim.player.safeY = 80.5
  for (let i = 0; i < 150; i++) sim.step(DT, { x: 0, y: 0 })
  return sim
}
export const gap = (sim: Sim, a: Actor) => Math.hypot(a.x - sim.player.x, a.y - sim.player.y)
/** Steps until something is so, and says how long that took, or Infinity. */
export function until(sim: Sim, so: () => boolean, seconds: number, steer: () => { x: number; y: number } = () => ({ x: 0, y: 0 })): number {
  for (let t = 0; t < seconds; t += DT) { if (so()) return t; sim.step(DT, steer()) }
  return so() ? seconds : Infinity
}

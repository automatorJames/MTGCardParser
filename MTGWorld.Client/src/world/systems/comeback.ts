import { scatter } from '../sim/people.ts'
import type { Behavior } from '../mobs.ts'
import type { Actor } from '../sim/types.ts'
import type { System } from './system.ts'

/** How many seconds after one that roamed is gone another of its land turns up, and how far from the player at the least. */
export const AFTER = 300
const AWAY = 32

/** The land is never emptied for good: for each that roamed it and was beaten, or got away, there is another after a while, somewhere else in the same land. There is nothing of it to remember, as the world is full again whenever a game is gone on with. */
export function comeback(): System {
  let due: { region: number; at: number; as: Behavior }[] = []
  const gone = (a: Actor, time: number) => { if (a.traits?.behavior === 'roam' && !a.post && !a.mind) due.push({ region: a.region, at: time + AFTER, as: 'roam' }) }
  return {
    name: 'comeback',
    happened(sim, h) { if ((h.kind === 'die' || h.kind === 'escape') && sim.area === sim.world) gone(h.actor, sim.time)
      // A courier that was lost sight of leaves room for another; one that was caught has been paid for.
      if (h.kind === 'escape' && h.actor.traits?.behavior === 'flee' && !h.actor.post && sim.area === sim.world) due.push({ region: h.actor.region, at: sim.time + AFTER, as: 'flee' })
    },
    step(sim) {
      if (!due.length || due[0].at > sim.time || sim.banished) return
      const { region, as } = due.shift()!, { w } = sim.world
      scatter(sim, as, 1, 6, 0, (x, y) => sim.world.region[y * w + x] === region && Math.hypot(x - sim.player.x, y - sim.player.y) > AWAY)
    },
  }
}

import type { Sim } from '../sim.ts'
import { tileAt } from '../area.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { type Collector, collectorOf } from '../trade/collectors.ts'
import type { System } from './system.ts'

/** What the screen is told that they are swapped with on. */
export interface Swapping { who: string; town: number; day: number; region: number }
export interface Collectors extends System {
  /** The one who is about, if the player is in a town that has one; and the day on which each last swapped, as they do so once a day. */
  here: { who: Actor; is: Collector } | null
  swapped: Map<string, number>
}
export const collectorsOf = (sim: Sim): Collectors => sim.system<Collectors>('collectors')

/** Where they stand, by the square: the first of these that is free. */
const SPOTS = [[24.2, 16.6], [15.6, 16.6], [20.9, 12.6], [18.6, 19.6], [25.4, 14.6], [14.4, 14.6]]

/** Those of the townsfolk who collect, out in the square with their folder. */
export function collectors(): Collectors {
  const me: Collectors = {
    name: 'collectors', here: null, swapped: new Map(),
    entered(sim, area) {
      me.here = null
      const town = sim.town
      if (area.kind !== 'town' || !town) return
      const is = collectorOf(sim.world, sim.home, town), there = is && sim.actors.find(a => a.name === is.name)
      if (!is) return
      if (there) { me.here = { who: there, is }; return }
      const [x, y] = SPOTS.find(([x, y]) => !area.blocked[tileAt(area, x, y)] && sim.actors.every(a => Math.hypot(a.x - x, a.y - y) > 1.3)) ?? SPOTS[0]
      const who = Object.assign(actor(sim, 'villager', town.region, is.name, null, x, y), { variant: is.variant, size: is.size ?? 1, facing: Math.PI / 2, stays: Math.PI / 2, lines: is.hello[0] })
      sim.actors.push(who)
      me.here = { who, is }
    },
    step(sim) {
      const who = me.here?.who
      if (!who?.said) return
      who.said = 0
      // They have been spoken to, and didn't only call something out themselves (hats).
      if (sim.sinceReach > 0.1) return
      sim.speech = null
      sim.wants.push({ kind: 'open', screen: 'collector', with: { who: me.here!.is.key, town: sim.town!.id, day: sim.day, region: sim.town!.region } satisfies Swapping })
    },
    prompt: sim => (me.here && sim.target === me.here.who ? `Swap cards with ${me.here.is.name}` : null),
    save: () => (me.swapped.size ? { swapped: [...me.swapped] } : undefined),
    load(_, saved) { me.swapped = new Map((saved as { swapped: [string, number][] }).swapped) },
  }
  return me
}

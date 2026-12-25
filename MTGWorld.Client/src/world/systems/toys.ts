import type { Area } from '../area.ts'
import { standScarecrows } from '../toys/roadside.ts'
import { townToys } from '../toys/town.ts'
import type { System } from './system.ts'

/** Sees that the small things stand where they do, each time the player comes to a town. They are there before it is drawn. */
export function toys(): System {
  const done = new WeakSet<Area>()
  return {
    name: 'toys',
    begin(sim) { standScarecrows(sim) },
    entered(sim, area) { if (area.kind === 'town' && !done.has(area)) { done.add(area); townToys(sim, area) } },
  }
}

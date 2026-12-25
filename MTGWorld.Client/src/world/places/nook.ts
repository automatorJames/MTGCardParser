import { goInside } from '../sim/places.ts'
import { nookOf } from '../nooks/lay.ts'
import type { Place } from './place.ts'
import { nooksOn } from '../systems/nooks.ts'

/** A small place that is on the way to nowhere (world/nooks). Three of them go in somewhere; what the rest are for is seen to by the system of that name. It is on no map until it has been found. */
export const nook: Place = {
  kind: 'nook', near: 0, letters: 15, click: 1.4,
  prompt: (sim, s) => nooksOn(sim).ask(sim, nookOf(s).key),
  enter(sim, s) { if (!nooksOn(sim).use(sim, nookOf(s).key, s)) goInside(sim, s) },
}

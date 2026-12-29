import { FULL } from '../season.ts'
import { turnOver } from '../sim/people.ts'
import type { System } from './system.ts'

/** What share of those who roam have gone elsewhere by the morning, and others come: more of them while a set is new. */
const NEW = 0.3, USUAL = 0.07

/** The creatures of the sets come and go (world/season.ts): some of them every night, and never where the player would see it. */
export const seasons = (): System => ({
  name: 'seasons',
  dawn(sim, day) { turnOver(sim, day - sim.season.since <= FULL + 1 ? NEW : USUAL) },
  save: sim => ({ since: sim.season.since }),
  // (Who roams is settled before anything is loaded, so the world looks at this by itself as it begins: Sim.)
})

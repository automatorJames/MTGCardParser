import type { Site } from '../area.ts'
import { DAY, dawnsBy, hourAt } from '../day.ts'
import type { Sim } from '../sim.ts'
import { move } from '../sim/places.ts'
import type { Night } from '../systems/night.ts'

// What a night's sleep does. The inns (world/rooms/inn.ts, ui/screens/inn.tsx) see to the bed and what it costs.

/** At this hour one is up again. */
export const UP = 7

/** It is the next morning, wherever the player is, and they are none the worse for the night. */
export function morning(sim: Sim) {
  const hour = hourAt(sim.time)
  sim.time += (((UP - hour + 24) % 24 || 24) / 24) * DAY
  const night = sim.system<Night>('night')
  night.clear(sim)
  if (dawnsBy(sim.time) > sim.day) night.hearts = night.most
  sim.grace = Math.max(sim.grace, 2)
}

/** Has slept at an inn, which is where they will be brought if anything should happen to them. */
export function slept(sim: Sim) {
  const night = sim.system<Night>('night')
  if (sim.town) night.inn = sim.town.id
  morning(sim)
}

/** The town where they are known at an inn: the last they slept in, or the one they set out from. */
export function lastInn(sim: Sim): Site {
  const towns = sim.world.sites.filter(s => s.kind === 'town'), night = sim.system<Night>('night')
  return towns.find(s => s.id === night.inn) ?? towns.sort((a, b) => Math.hypot(a.x - sim.home.x, a.y - sim.home.y) - Math.hypot(b.x - sim.home.x, b.y - sim.home.y))[0]
}

/** Carried off to that inn, to wake there in the morning. */
export function carriedHome(sim: Sim): Site {
  const inn = lastInn(sim)
  morning(sim)
  move(sim, sim.world, inn.ex, inn.ey + 0.9)
  return inn
}

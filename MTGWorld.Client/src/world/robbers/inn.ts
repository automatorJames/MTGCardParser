import type { Site } from '../area.ts'
import { DAY, dawnsBy, hourAt } from '../day.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { move } from '../sim/places.ts'
import type { Night } from '../systems/night.ts'

// A bed for the night: what an inn does, for whoever keeps one. Coins are for the game's server to take (ui/asks/night.ts).

/** What a bed costs (MTGWorld.Server/Night has the same); without so much one sleeps in the stable, for nothing. */
export const BED = 8
/** From this hour on there are beds to be had, and at this hour one is up again. */
const FROM = 17, UP = 7

/** Whether it is late enough for bed. */
export const bedtime = (sim: Sim): boolean => sim.hour >= FROM || sim.hour < 6

/**
 * Asks for a bed at the inn of the town the player is in. This is all an inn has to call: the coins are paid, the night goes by in
 * the dark of a screen, and it is morning, with every heart whole. By day it says to come back later.
 */
export function askForBed(sim: Sim) {
  if (!bedtime(sim)) { sim.notice = 'The beds are being aired. Come back this evening.'; return }
  sim.wants.push({ kind: 'ask', ask: 'bed' })
}

/** It is the next morning, wherever the player is, and they are none the worse for the night. */
export function morning(sim: Sim) {
  const hour = hourAt(sim.time)
  sim.time += (((UP - hour + 24) % 24) / 24) * DAY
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

/** Toward evening somebody from the inn stands in the street with a lantern, near where one comes in, until the towns have inns with rooms of their own. */
export function innkeeper(sim: Sim) {
  const town = sim.town, { area } = sim
  if (area.kind !== 'town' || !town || sim.actors.some(a => a.name === KEEPER)) return
  let x = area.start.x + 1.6, y = area.start.y - 1.2
  for (const [u, v] of [[1.6, -1.2], [-1.6, -1.2], [2.6, -1.2], [-2.6, -1.2], [1.6, -3], [-1.6, -3]]) if (!area.blocked[Math.floor(area.start.y + v) * area.w + Math.floor(area.start.x + u)]) { x = area.start.x + u; y = area.start.y + v; break }
  const bed: Site = { id: 990, kind: 'thing', name: KEEPER, region: town.region, x, y, ex: x, ey: y + 0.7, v: 0, reach: 1.5, tall: 2.1, prompt: `Sleep till morning (${BED} coins)`, act: askForBed }
  area.sites.push(bed)
  const who = actor(sim, 'villager', town.region, KEEPER, null, x, y)
  sim.actors.push(Object.assign(who, { variant: 7 + town.id, stays: Math.PI / 2, facing: Math.PI / 2, serves: bed }))
}
const KEEPER = 'The Innkeeper'

/** In the morning they go in again. */
export function innkeeperGone(sim: Sim) {
  if (sim.area.kind !== 'town') return
  const i = sim.actors.findIndex(a => a.name === KEEPER), k = sim.area.sites.findIndex(s => s.id === 990)
  if (i >= 0) sim.actors.splice(i, 1)
  if (k >= 0) sim.area.sites.splice(k, 1)
}

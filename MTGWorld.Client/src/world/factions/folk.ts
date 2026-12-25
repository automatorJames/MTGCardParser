import { isNeutral, type Territory, tileAt } from '../area.ts'
import { ROSTER, rollMob } from '../mobs.ts'
import type { Rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { hardnessAt, spawn } from '../sim/people.ts'
import { remove } from '../sim/blow.ts'
import type { Actor } from '../sim/types.ts'

// Who lives in a territory, and whose side they are on.

/** Those who are abroad for their side, on ground that isn't its own. */
const sworn = new WeakMap<Actor, number>()
/** It is there for that side, whoever's land it is. */
export const swear = (a: Actor, side: number) => { sworn.set(a, side) }
export const abroadFor = (a: Actor): number | undefined => sworn.get(a)

const homes = new Map(ROSTER.map(k => [k.name, k.home[0]]))
/** Whose creature this is: that of the land it roams, unless it was sent there, and on nobody's ground that of its kind's first home. */
export const sideOf = (a: Actor): number => sworn.get(a) ?? (isNeutral(a.region) ? (homes.get(a.traits?.deck ?? a.name) ?? a.region) : a.region)

/** Puts so many creatures of a side into a territory, out of the player's sight, harder by so much than is usual there. */
export function send(sim: Sim, id: number, side: number, count: number, harder: number, away = 24) {
  if (sim.banished) return
  const { world } = sim, t = world.territories![id - 1], r: Rng = sim.random, reach = Math.sqrt(t.size) * 1.1
  for (let tries = 0, n = 0; tries < 4000 && n < count; tries++) {
    const x = Math.floor(t.x + (r() - 0.5) * 2 * reach), y = Math.floor(t.y + (r() - 0.5) * 2 * reach), k = y * world.w + x
    if (x < 0 || y < 0 || x >= world.w || y >= world.h || world.territory![k] !== id || world.blocked[k] || world.hurdle[k] || !sim.reached[k]) continue
    if ((sim.area === world && Math.hypot(x - sim.player.x, y - sim.player.y) < away) || world.sites.some(s => Math.hypot(s.x - x, s.y - y) < 5) || sim.mobs.some(m => Math.hypot(m.x - x, m.y - y) < 5)) continue
    const region = world.region[k], strength = Math.min(5, hardnessAt(sim, x, y) + harder)
    const a = spawn(sim, 'roam', x + 0.5, y + 0.5, strength, region, side === region ? undefined : rollMob('roam', side, strength, r, 0, sim.released))
    if (side !== region) sworn.set(a, side)
    n++
  }
}

/** Those who roam a territory. */
export const roamers = (sim: Sim, id: number): Actor[] => sim.mobs.filter(a => a.traits?.behavior === 'roam' && !a.post && !a.mind && sim.world.territory![tileAt(sim.world, a.hx, a.hy)] === id)

/** Sends off whoever roams a territory, but for those the player could see go. Says whether any are left. */
export function empty(sim: Sim, id: number, away = 24): boolean {
  let left = false
  for (const a of roamers(sim, id)) if (sim.area !== sim.world || Math.hypot(a.x - sim.player.x, a.y - sim.player.y) > away) remove(sim, a); else left = true
  return left
}

/** How many roam a territory. */
export const crowdOf = (t: Territory): number => Math.max(3, Math.round(t.size / 300))

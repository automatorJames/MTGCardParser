import type { Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { ambusher, threatened } from '../sim/blow.ts'
import { stop } from '../sim/walk.ts'
import { type Hears, NOTHING, spotNear, wayTo } from '../wild/told.ts'
import { chartOf } from './chart.ts'
import { besideHide } from '../nooks/heard.ts'

/** Where a torn map leads, by whose doorstep it goes, and how often it has been dug there. */
export interface Dig { x: number; y: number; from: string; way: string; paces: number; dug: number }
export interface Maps extends Hears { at: Map<number, Dig> }

/** How far off it may lie, how many digs it takes, how near one must stand, and how long one takes. */
const NEAR = 38, OFF = 95, DIGS = 3, REACH = 1.5, EVERY = 0.45
/** What a way is told from; and no name will do that two places have. */
const KNOWN = new Set(['town', 'castle', 'keep', 'shrine'])
const told = (sites: readonly Site[]) => sites.filter(s => KNOWN.has(s.kind) && !sites.some(o => o !== s && o.name === s.name))

/** Torn maps: each has a spot of its own in the land the player was in when it was found, where there is something in the ground. */
export function maps(): Maps {
  let since = 9, wait = 0
  const here = (sim: Sim): [number, Dig] | null => {
    if (sim.area !== sim.world || sim.encounter) return null
    for (const x of me.told.scraps) { const at = me.at.get(x.id); if (at && Math.hypot(at.x - sim.player.x, at.y - sim.player.y) < REACH) return [x.id, at] }
    return null
  }
  const me: Maps = {
    name: 'maps', told: NOTHING, at: new Map(),
    step(sim, dt) {
      since += dt
      if (sim.area !== sim.world || (wait -= dt) > 0) return
      wait = 0.5
      for (const id of me.at.keys()) if (!me.told.scraps.some(x => x.id === id)) me.at.delete(id)
      for (const { id } of me.told.scraps) {
        if (me.at.has(id)) continue
        // Now and then whoever drew it had hidden something else close by.
        const at = (id % 3 === 0 && besideHide(sim, sim.player, NEAR, OFF)) || spotNear(sim, sim.player, NEAR, OFF)
        if (!at) continue
        // It is told from a place the player has seen, if there is one at all near.
        const far = (s: Site) => Math.hypot(s.x - at.x, s.y - at.y) * (chartOf(sim).has(s.x, s.y) ? 1 : 3)
        const from = told(sim.world.sites).sort((a, b) => far(a) - far(b))[0]
        me.at.set(id, { ...at, from: from?.name ?? 'where you began', way: wayTo(from ?? sim.home, at), paces: Math.round(Math.hypot((from ?? sim.home).x - at.x, (from ?? sim.home).y - at.y)), dug: 0 })
      }
    },
    prompt: sim => (!threatened(sim) && here(sim) ? 'Dig' : null),
    act(sim) {
      if (threatened(sim) || ambusher(sim)) return false
      const found = here(sim)
      if (!found) return false
      const [id, at] = found
      if (since < EVERY || at.dug >= DIGS) return true
      since = 0
      stop(sim)
      sim.sinceReach = 0
      sim.reachedTo = Math.atan2(at.y - sim.player.y, at.x - sim.player.x)
      at.dug++
      sim.happenAt(at.dug < DIGS ? 'dig' : 'clunk', { x: at.x, y: at.y, region: sim.regionHere })
      if (at.dug === DIGS) sim.wants.push({ kind: 'ask', ask: 'dig', with: id })
      return true
    },
    save: () => [...me.at],
    // One that had been dug but not had, as when the server was asleep, is dug once more.
    load(_, saved) { me.at = new Map((saved as [number, Dig][]).map(([id, d]) => [id, { ...d, dug: Math.min(d.dug, DIGS - 1) }])) },
  }
  return me
}

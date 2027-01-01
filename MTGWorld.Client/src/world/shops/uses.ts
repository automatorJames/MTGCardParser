import type { Site } from '../area.ts'
import type { Furniture } from '../rooms/plan.ts'
import type { Sim } from '../sim.ts'
import { landsOpen } from '../systems/links.ts'
import { overCounter } from '../systems/voices.ts'
import { keeperOf, ownWays, storeOf } from './stores.ts'

// What one does with the things in a store.

type Use = NonNullable<Furniture['use']>
/** What there is to do in a store past buying and selling: ui/shop has a screen for each. */
export type Way = 'auction' | 'tray' | 'dice' | 'grade' | 'mystery' | 'cabinet'
/** What the server wants to know of where and when it is, for its prices: the day, and the towns nearby one can get to. */
export interface When { day: number; near: { id: number; name: string }[] }
/** What a stall's screen is told. */
export interface Stall extends When { way: Way; shop: number; grade: 0 | 1 | 2; land: number; name: string; keeper: string; look: string; says: string; folk: { name: string; region: number; variant: number }[] }

/** The counter, where cards change hands, which is for the screens to see to. */
export const counter = (name: string, from: [number, number], reach: number): Use => ({
  name, from, reach, tall: 2.35, lines: [], act: trade, prompt: (sim, s) => `${s.verb ?? 'Trade'} ${s.verb ? `the ${s.name.replace(/^The /, '').toLowerCase()}` : `with ${keeperOf(sim).name}`}`,
})
export const look = (name: string, from: [number, number], reach: number, tall: number, lines: string[], prompt?: string): Use => ({ name, from, reach, tall, lines, prompt })
export const stall = (way: Way, name: string, verb: string, from: [number, number], reach: number, tall: number): Use => ({
  name, verb, from, reach, tall, lines: [], act: sim => openStall(sim, way),
})
export function openStall(sim: Sim, way: Way) { sim.wants.push({ kind: 'open', screen: 'stall', with: { way, ...about(sim), folk: sim.actors.filter(a => !a.serves && a.look === 'villager').map(a => ({ name: a.name.split(' ')[0], region: a.region, variant: a.variant })) } satisfies Stall }) }

/** How many towns nearby a keeper hears from. */
const HEARD = 4
export function when(sim: Sim): When {
  const { sites, cell, w } = sim.world, here = sim.town!, open = landsOpen(sim), far = (s: Site) => Math.hypot(s.x - here.x, s.y - here.y)
  const near = sites.filter(s => s.kind === 'town' && s !== here && ownWays(s.region) && (!cell || open.has(cell[Math.floor(s.ey) * w + Math.floor(s.ex)]))).sort((a, b) => far(a) - far(b)).slice(0, HEARD)
  return { day: sim.day, near: near.map(s => ({ id: s.id, name: s.name })) }
}

/** Which store the player is in, and what its keeper has to say. */
export function about(sim: Sim) {
  const { id, region } = sim.town!, { name, look } = keeperOf(sim)
  return { shop: id, grade: sim.shops.get(id) ?? 0, land: region, name: storeOf(sim.world, sim.town!).name, keeper: name, look, says: overCounter(sim, 'store'), ...when(sim) }
}
function trade(sim: Sim, _: Site) {
  const all = about(sim), { shop, grade, name, keeper, says } = all
  sim.wants.push(ownWays(all.land) ? { kind: 'trade', ...all } : { kind: 'trade', shop, grade, name, keeper, says })
}

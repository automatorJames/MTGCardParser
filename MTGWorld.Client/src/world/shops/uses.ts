import type { Site } from '../area.ts'
import type { Furniture } from '../rooms/plan.ts'
import type { Sim } from '../sim.ts'
import { keeperOf, storeOf } from './stores.ts'

// What one does with the things in a store.

type Use = NonNullable<Furniture['use']>
/** What there is to do in a store past buying and selling: ui/shop has a screen for each. */
export type Way = 'auction' | 'tray' | 'dice' | 'grade' | 'mystery'
/** What a stall's screen is told. */
export interface Stall { way: Way; shop: number; grade: 0 | 1 | 2; land: number; name: string; keeper: string; look: string; says: string; folk: string[] }

/** The counter, where cards change hands, which is for the screens to see to. */
export const counter = (name: string, from: [number, number], reach: number): Use => ({
  name, from, reach, tall: 2.35, lines: [], act: trade, prompt: (sim, s) => `${s.verb ?? 'Trade'} ${s.verb ? `the ${s.name.replace(/^The /, '').toLowerCase()}` : `with ${keeperOf(sim).name}`}`,
})
export const look = (name: string, from: [number, number], reach: number, tall: number, lines: string[]): Use => ({ name, from, reach, tall, lines })
export const stall = (way: Way, name: string, verb: string, from: [number, number], reach: number, tall: number): Use => ({
  name, verb, from, reach, tall, lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'stall', with: { way, ...about(sim), folk: sim.actors.filter(a => !a.serves).map(a => a.name.split(' ')[0]) } satisfies Stall }) },
})

/** Which store the player is in, and one of its keeper's lines. */
export function about(sim: Sim) {
  const { id, region } = sim.town!, { name, look, lines } = keeperOf(sim)
  return { shop: id, grade: sim.shops.get(id) ?? 0, land: region, name: storeOf(sim.world, sim.town!).name, keeper: name, look, says: lines[Math.floor(sim.random() * lines.length)] }
}
function trade(sim: Sim, _: Site) { sim.wants.push({ kind: 'trade', ...about(sim) }) }

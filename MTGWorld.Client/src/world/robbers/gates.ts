import type { Area, Site } from '../area.ts'
import { firstTown } from '../first/ground.ts'
import { windOf } from '../market/ground.ts'
import { posted } from '../people.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { linksOf } from '../systems/links.ts'

// What the towns do with whoever comes to them after dark. Some let in anybody, some for a few coins, and some nobody: there no
// lantern is lit, and the robbers walk right up to the wall. Whoever is let in has the night behind them.

export type Gate = 'free' | 'toll' | 'shut'
/** What is paid to be let in where it isn't for nothing, in coins, as the server has it (InnModule.Toll). */
export const TOLL = 8
/** How many of a hundred towns would shut their gates, and how many more take something. */
const SHUT = 34, TAKE = 34

const known = new WeakMap<Area, Map<number, Gate>>()

/** How each town keeps its gate at night, which is always the same. The one nearest to one that is shut is not, nor is the first town. */
function gates(sim: Sim): Map<number, Gate> {
  let all = known.get(sim.world)
  if (all) return all
  known.set(sim.world, (all = new Map()))
  const towns = sim.world.sites.filter(s => s.kind === 'town'), first = firstTown(sim), lot = (s: Site) => hash2(s.id, 4177, sim.world.seed) * 100
  for (const s of [...towns].sort((a, b) => lot(a) - lot(b))) {
    const by = towns.filter(o => o !== s).sort((a, b) => Math.hypot(a.x - s.x, a.y - s.y) - Math.hypot(b.x - s.x, b.y - s.y))[0]
    // Nor is one shut that another counts on.
    const counted = towns.some(o => all!.get(o.id) === 'shut' && nearest(towns, o) === s)
    all.set(s.id, s === first ? 'free' : lot(s) < SHUT && by && all.get(by.id) !== 'shut' && !counted ? 'shut' : lot(s) < SHUT + TAKE ? 'toll' : 'free')
  }
  return all
}
const nearest = (towns: Site[], s: Site): Site | undefined => towns.filter(o => o !== s).sort((a, b) => Math.hypot(a.x - s.x, a.y - s.y) - Math.hypot(b.x - s.x, b.y - s.y))[0]

/** A town that has the player for a friend lets them in at any hour, for nothing. */
export const gateOf = (sim: Sim, town: { id: number }): Gate => (linksOf(sim).towns.has(town.id) ? 'free' : gates(sim).get(town.id) ?? 'free')

/** The nearest town that lets one in at night, and the way there, in a word. */
export function openTown(sim: Sim, from: { x: number; y: number }): { town: Site; way: string; gate: Gate } | null {
  const town = sim.world.sites.filter(s => s.kind === 'town' && gateOf(sim, s) !== 'shut').sort((a, b) => Math.hypot(a.x - from.x, a.y - from.y) - Math.hypot(b.x - from.x, b.y - from.y))[0]
  return town ? { town, way: windOf(from, town), gate: gateOf(sim, town) } : null
}

/** What the screen at the gate has to know (ui/screens/gate.tsx). */
export interface AtGate { town: Site; toll: number }

/** Before a town's gate after dark: the watch comes out, or calls down that there is no coming in. */
export function atGate(sim: Sim, town: Site) {
  const gate = gateOf(sim, town)
  if (gate !== 'shut') { sim.wants.push({ kind: 'open', screen: 'gate', with: { town, toll: gate === 'toll' ? TOLL : 0 } satisfies AtGate }); return }
  const other = openTown(sim, town), to = other ? ` ${other.town.name}, ${other.way} of here, does${other.gate === 'toll' ? `, for ${TOLL} coins` : ''}.` : ''
  sim.happenAt('barred', town)
  sim.notice = `The watch calls down from the wall: \u201cWe let nobody in at night!${to}\u201d`
}

export interface Watch { name: string; look: string }
/** Who keeps the gate of a town. */
const WATCH = { m: ['Wilmot', 'Corbin', 'Barnaby', 'Tam', 'Godric', 'Humbert', 'Lewin', 'Ned'], f: ['Hesper', 'Lettice', 'Ysolde', 'Maud'] }
export function watchOf({ id }: { id: number }): Watch { const { first, variant } = posted(id, 2, WATCH); return { name: `${first} of the Watch`, look: `watch/${variant}` } }

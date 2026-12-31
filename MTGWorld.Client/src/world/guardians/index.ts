import { type Area, Colorless, COLORS, type Site } from '../area.ts'
import { KEEPS } from './keeps.ts'
import { LODGERS } from './lodgers.ts'
import { PASSES } from './passes.ts'
import type { Guardian } from './types.ts'

// Who holds what: a guardian for each of the eight passes, and a lord for each of the six keeps.

export type { Guardian }
export const GUARDIANS: readonly Guardian[] = [...PASSES, ...KEEPS]
/** By their key, those who lodge in the keeps among them, who are none of the fourteen. */
export const guardianOf = (key: string): Guardian | undefined => GUARDIANS.find(g => g.key === key) ?? LODGERS.find(g => g.key === key)

/** What one of them is remembered by (Actor.post), and whose name it is. */
export const postOf = (g: Guardian): string => `guardian/${g.key}`
export const heldBy = (post: string | undefined | null): Guardian | null => (post?.startsWith('guardian/') && guardianOf(post.slice(9))) || null

/** The lord of the keep of a land. */
export const lordOf = (region: number): Guardian => KEEPS.find(g => (region === Colorless ? !g.colors.length : g.colors[0] === region))!
/** And who lodges there, of whom its lord doesn't speak. */
export const lodgerOf = (region: number): Guardian => LODGERS.find(g => (region === Colorless ? !g.colors.length : g.colors[0] === region))!

/** How ill a color suits a land: none for its own, some for an ally's, more for an enemy's. */
const strange = (color: number, land: number) => { const d = Math.abs(color - land); return d === 0 ? 0 : d === 1 || d === COLORS - 1 ? 1 : 3 }

/** Who holds which pass. A gate between two colored lands has the guardian of those two colors. The three to the middle join a land that isn't the same in every world, and the three guardians of one color share them out as best they suit. */
export function holders(world: Area): Map<Site, Guardian> {
  const held = new Map<Site, Guardian>(), gates = world.sites.filter(s => s.pass), middle: Site[] = []
  for (const s of gates) {
    const { joins } = s.pass!, g = PASSES.find(o => o.colors.length === 2 && o.colors.every(c => joins.includes(c)))
    if (g) held.set(s, g)
    else middle.push(s)
  }
  const spare = PASSES.filter(g => g.colors.length === 1), land = (s: Site) => s.pass!.joins.find(j => j !== Colorless)!
  let best: readonly Guardian[] = spare, least = Infinity
  for (const [a, b, c] of [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]]) {
    const way = [spare[a], spare[b], spare[c]], cost = middle.reduce((n, s, i) => n + strange(way[i].colors[0], land(s)), 0)
    if (cost < least) { least = cost; best = way }
  }
  middle.forEach((s, i) => held.set(s, best[i]))
  return held
}

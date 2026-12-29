import { FREE, type Player } from './world.ts'

// Whether a card that is offered somewhere is one the player has yet to get: what the box on it says (Owned.tsx), and anything else
// that wants to know.

/** none: the player has not one of that name. set: they have it, but not from that set, so that its pocket in the album is empty. */
export type Need = 'none' | 'set'

/** The printings that go in the pockets of another: the server's calendar has the same (AlbumSet.also). */
const SAME: Record<string, string> = { leb: 'lea', '2ed': 'lea' }
export const pocketOf = (set: string): string => SAME[set] ?? set

const seen = new WeakMap<object, Map<string, { id: number; set: string }[]>>()
function having(player: Player) {
  let all = seen.get(player.cards)
  if (!all) seen.set(player.cards, (all = new Map(player.cards.map(p => [p.name, p.copies.map(c => ({ id: c.id, set: pocketOf(c.set) }))]))))
  return all
}

/** What is missing of a card from that set, or from any if it isn't said which; null if nothing is. A copy that has only just come doesn't count: but is its number. */
export function need(player: Player | null, name: string, set?: string | null, but?: number | null): Need | null {
  if (!player || FREE.has(name)) return null
  const copies = (having(player).get(name) ?? []).filter(c => c.id !== but)
  return !copies.length ? 'none' : !set || copies.some(c => c.set === pocketOf(set)) ? null : 'set'
}

/** How many of a card the player has, from whichever set. */
export const owned = (player: Player | null, name: string, but?: number | null): number => (player ? (having(player).get(name) ?? []).filter(c => c.id !== but).length : 0)

/** The one card the player wishes for (the server's Wish.cs), and once it has come, which copy it is. */
export interface Wish { name: string; set: string; copy: number | null }
export const wishOf = (player: Player | null): Wish | null => (player?.parts?.wish as Wish | null | undefined) ?? null
/** Whether that is the card wished for, and still is. */
export const wished = (player: Player | null, name: string, set?: string | null): boolean => { const w = wishOf(player); return !!w && w.copy === null && w.name === name && (!set || pocketOf(set) === w.set) }

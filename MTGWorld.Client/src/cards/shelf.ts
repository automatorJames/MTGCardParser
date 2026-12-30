import type { Mine } from './hooks.ts'
import type { Copy } from './world.ts'

// The player's own cards as they are laid out over a shop's counter: which of them, and in what order. Nothing here knows how it is drawn.

export const KINDS = ['Creature', 'Instant', 'Sorcery', 'Enchantment', 'Artifact', 'Land', 'Planeswalker'] as const
/** C is for a card of no color. */
export const HUES = ['W', 'U', 'B', 'R', 'G', 'C'] as const

/** What is asked for. Within a group one of what is chosen is enough, and nothing chosen is anything. */
export interface Sift { /** Cards that a deck needs are shown as well. */ inDecks: boolean; set: string | null; rarities: readonly number[]; kinds: readonly string[]; hues: readonly string[]; order: 'worth' | 'name' }
export const ALL: Sift = { inDecks: false, set: null, rarities: [], kinds: [], hues: [], order: 'worth' }
/** Whether anything is left out besides what the decks need. */
export const sifted = (s: Sift): boolean => s.set !== null || !!(s.rarities.length || s.kinds.length || s.hues.length)
/** The same filters with one of a group switched on, or off again. */
export const flip = <T,>(all: readonly T[], one: T): T[] => (all.includes(one) ? all.filter(x => x !== one) : [...all, one])

/** One pile on the counter: the card, and those copies of it that are up for sale, the one that will be missed least first. */
export interface Pile { card: Mine; copies: Copy[]; low: Copy }
/** What the decks need of a card. Where those aren't asked to be shown it is what any one of them needs, and otherwise only what the shop holds to: the deck that is carried. */
export const kept = (c: Pick<Mine, 'carried' | 'used'>, s: Pick<Sift, 'inDecks'>): number => (s.inDecks ? c.carried : c.used)

/**
 * The piles that are laid out. hand gives those of a card's copies that are here and can be sold at all, the one that is missed least first, and brings what is
 * paid for one. Without the cards of the decks, of a card there are as many as no deck needs.
 */
export function layOut(mine: readonly Mine[], s: Sift, hand: (copies: Copy[]) => Copy[], brings: (c: Copy) => number, found: (c: Mine) => boolean): Pile[] {
  const piles: Pile[] = []
  for (const card of mine) {
    if (s.rarities.length && !s.rarities.includes(card.rarity)) continue
    if (s.kinds.length && !s.kinds.some(k => card.types.includes(k))) continue
    if (s.hues.length && !s.hues.some(h => (h === 'C' ? !card.colors.length : card.colors.includes(h)))) continue
    if (!found(card)) continue
    const all = hand(card.copies), some = s.set === null ? all : all.filter(c => c.set === s.set), copies = s.inDecks ? some : some.slice(0, Math.max(0, all.length - card.used))
    if (copies.length) piles.push({ card, copies, low: copies[0] })
  }
  const name = (a: Pile, b: Pile) => (a.card.name < b.card.name ? -1 : 1)
  return piles.sort(s.order === 'name' ? name : (a, b) => brings(b.low) - brings(a.low) || name(a, b))
}

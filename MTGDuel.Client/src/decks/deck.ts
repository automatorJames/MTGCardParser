import type { Pool, PoolCard } from './pool'

// A deck being built, and what can be done to it. Immutable updates, so the builder can keep an undo history.

export interface DeckEntry { name: string; count: number }

export interface Deck {
  /** The saved deck's id; null until it's first saved. */
  id: string | null
  name: string
  main: DeckEntry[]
  sideboard: DeckEntry[]
  notes: string
}

export type Board = 'main' | 'sideboard'

export const emptyDeck = (): Deck => ({ id: null, name: 'New deck', main: [], sideboard: [], notes: '' })

export const countOf = (entries: DeckEntry[], name: string) => entries.find((x) => x.name === name)?.count ?? 0
export const total = (entries: DeckEntry[]) => entries.reduce((n, x) => n + x.count, 0)

/** How many copies of a card the deck holds, main deck and sideboard together. */
export const copies = (deck: Deck, name: string) => countOf(deck.main, name) + countOf(deck.sideboard, name)

function change(entries: DeckEntry[], name: string, by: number): DeckEntry[] {
  const at = entries.findIndex((x) => x.name === name)
  if (at < 0) return by > 0 ? [...entries, { name, count: by }] : entries
  const count = entries[at].count + by
  return count > 0 ? entries.map((x, i) => (i === at ? { ...x, count } : x)) : entries.filter((_, i) => i !== at)
}

/** One more (or <paramref name="n"/> more) of a card, unless that breaks its copy limit: returns null then. */
export function add(deck: Deck, card: PoolCard, board: Board = 'main', n = 1): Deck | null {
  if (card.limit != null && copies(deck, card.name) + n > card.limit) return null
  return { ...deck, [board]: change(deck[board], card.name, n) }
}

export function remove(deck: Deck, name: string, board: Board = 'main', n = 1): Deck {
  return { ...deck, [board]: change(deck[board], name, -n) }
}

/** A copy from one board to the other. */
export function move(deck: Deck, name: string, from: Board): Deck {
  if (countOf(deck[from], name) === 0) return deck
  const to: Board = from === 'main' ? 'sideboard' : 'main'
  return { ...deck, [from]: change(deck[from], name, -1), [to]: change(deck[to], name, 1) }
}

/** The cards over their copy limit or not in the pool, as the server would report them. */
export function problems(deck: Deck, pool: Pool): string[] {
  const out: string[] = []
  const names = new Set([...deck.main, ...deck.sideboard].map((x) => x.name))
  for (const name of names) {
    const card = pool.byName.get(name)
    const n = copies(deck, name)
    if (!card) out.push(`${name}: not a card the engine can run`)
    else if (card.limit != null && n > card.limit) out.push(`${name}: ${n} copies (at most ${card.limit})`)
  }
  if (total(deck.main) === 0) out.push('The main deck is empty')
  return out
}

/** The groups a deck list shows, in order; a card goes in the first that fits. */
export const GROUPS = ['Creature', 'Planeswalker', 'Battle', 'Instant', 'Sorcery', 'Artifact', 'Enchantment', 'Land', 'Other'] as const
export const GROUP_LABELS: Record<(typeof GROUPS)[number], string> = {
  Creature: 'Creatures', Planeswalker: 'Planeswalkers', Battle: 'Battles', Instant: 'Instants', Sorcery: 'Sorceries', Artifact: 'Artifacts', Enchantment: 'Enchantments', Land: 'Lands', Other: 'Other',
}

export function groupOf(card: PoolCard | undefined): (typeof GROUPS)[number] {
  if (!card) return 'Other'
  // A land that's also a creature (Dryad Arbor) is a land; otherwise the first type in the list's order.
  if (card.types.includes('Land')) return 'Land'
  return GROUPS.find((g) => card.types.includes(g)) ?? 'Other'
}

/** Nonland cards of the main deck by mana value, 0 through 7+. */
export function curve(deck: Deck, pool: Pool): number[] {
  const bins = [0, 0, 0, 0, 0, 0, 0, 0]
  for (const x of deck.main) {
    const card = pool.byName.get(x.name)
    if (!card || card.types.includes('Land')) continue
    bins[Math.min(7, Math.floor(card.manaValue))] += x.count
  }
  return bins
}

/** The deck as text: "4 Name" lines, then "Sideboard" and its lines (what the importer and most tools read). */
export function toText(deck: Deck): string {
  const lines = deck.main.map((x) => `${x.count} ${x.name}`)
  if (deck.sideboard.length > 0) lines.push('', 'Sideboard', ...deck.sideboard.map((x) => `${x.count} ${x.name}`))
  return lines.join('\n') + '\n'
}

/** Adds one list's entries to another's. */
export function merge(into: DeckEntry[], from: DeckEntry[]): DeckEntry[] {
  let out = into
  for (const x of from) out = change(out, x.name, x.count)
  return out
}

export function sameCards(a: Deck, b: Deck) {
  const key = (d: Deck) => JSON.stringify([d.name, d.notes, [...d.main].sort(byName), [...d.sideboard].sort(byName)])
  return key(a) === key(b)
}

const byName = (a: DeckEntry, b: DeckEntry) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0)

/** A card the pool doesn't have (a saved deck from an older corpus): shown by name, still removable. */
export function unknownCard(name: string): PoolCard {
  return { name, faces: [name], manaCost: '', manaValue: 0, colors: [], identity: [], typeLine: '', types: [], rarity: 'common', set: '', sets: [], scan: null, art: null, limit: 4 }
}

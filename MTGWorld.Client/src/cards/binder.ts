// How a collection lies in its binder: nine pockets to a page, two pages open at a time, a divider for each kind of
// card. Nothing here knows how it is drawn.

export const POCKETS = 9
export const SECTIONS = ['White', 'Blue', 'Black', 'Red', 'Green', 'Gold', 'Artifacts', 'Lands'] as const
export type Order = 'name' | 'cost' | 'worth' | 'newest'

/** What the binder has to know of a card to put it in its place. */
export interface Kept { name: string; count: number; colors: string[]; types: string[]; manaValue: number; price: number; rarity: number; /** How long ago it was got: 0 is the newest. */ age: number }

/** Which divider a card goes behind. */
export function sectionOf(c: Pick<Kept, 'colors' | 'types'>): number {
  if (c.types.includes('Land')) return 7
  if (c.colors.length > 1) return 5
  return c.colors.length ? 'WUBRG'.indexOf(c.colors[0]) : 6
}

const BY: Record<Order, (a: Kept, b: Kept) => number> = {
  name: () => 0,
  cost: (a, b) => a.manaValue - b.manaValue,
  worth: (a, b) => b.price - a.price,
  newest: (a, b) => a.age - b.age,
}

export interface Page { section: number; cards: (Kept | null)[] }

/**
 * The binder's pages. In order of name or cost each section begins on a page of its own; in order of worth or of
 * getting, the point is to see the best or the newest first, so there are no sections. There is always a page, and an
 * even number of them.
 */
export function pages(cards: Kept[], order: Order): Page[] {
  const sorted = [...cards].sort((a, b) => BY[order](a, b) || (a.name < b.name ? -1 : 1)), out: Page[] = []
  const lay = (section: number, some: Kept[]) => {
    for (let i = 0; i < some.length; i += POCKETS) out.push({ section, cards: Array.from({ length: POCKETS }, (_, n) => some[i + n] ?? null) })
  }
  if (order === 'name' || order === 'cost') SECTIONS.forEach((_, s) => lay(s, sorted.filter(c => sectionOf(c) === s)))
  else lay(-1, sorted)
  while (!out.length || out.length % 2) out.push({ section: out.at(-1)?.section ?? -1, cards: Array(POCKETS).fill(null) })
  return out
}

/** The pair of pages a section begins on, as the number of the left one's opening, or null if there is nothing in it. */
export function openingOf(all: Page[], section: number): number | null {
  const at = all.findIndex(p => p.section === section)
  return at < 0 ? null : at >> 1
}

const fold = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/['\u2019]/g, '').replace(/[^a-z0-9]+/g, ' ')

/** Whether a card is one looked for: every word begins a word of its name, its types or its rarity. */
export function sought(words: string, name: string, typeLine: string, rarity: string): boolean {
  const all = ` ${fold(`${name} ${typeLine} ${rarity}`)}`
  return fold(words).split(' ').filter(Boolean).every(w => all.includes(` ${w}`))
}

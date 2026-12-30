import type { DeckEntry } from './types'

// Sideboarding, apart from how it looks: what kind a card is, in which pile it lies, and moving copies between the deck and the sideboard.

/** A deck's cards by kind, in the order they are told in. A creature that is something else besides is a creature. */
export const KINDS = [['creature', 'creatures'], ['instant', 'instants'], ['sorcery', 'sorceries'], ['artifact', 'artifacts'], ['enchantment', 'enchantments'], ['planeswalker', 'planeswalkers'], ['battle', 'battles'], ['land', 'lands']] as const
export const kindOf = (types: readonly string[]): number => {
  const has = (x: string) => types.some((t) => t.toLowerCase() === x)
  // (A land that is a creature too is a land to whoever counts lands.)
  if (has('land')) return KINDS.length - 1
  const i = KINDS.findIndex(([one]) => has(one))
  return i < 0 ? 3 : i
}
/** How many there are of each kind, in words, those there are none of left out: "14 creatures", "1 instant". */
export function kindsOf(cards: readonly { types: readonly string[]; count?: number }[]): string[] {
  const n = KINDS.map(() => 0)
  for (const c of cards) n[kindOf(c.types)] += c.count ?? 1
  return n.flatMap((x, i) => (x ? [`${x} ${KINDS[i][x === 1 ? 0 : 1]}`] : []))
}

/** The types on a type line, supertypes among them: those of the front, of a card with two faces. */
export const typesOf = (typeLine: string | undefined): string[] => (typeLine ?? '').split(' // ')[0].split('\u2014')[0].trim().split(/\s+/).filter(Boolean)

/** What a mana cost comes to: X is nothing, a hybrid symbol its dearer half. */
export const manaValue = (cost: string | undefined): number => [...(cost ?? '').split(' // ')[0].matchAll(/\{([^}]+)\}/g)].reduce((sum, [, s]) => {
  const parts = s.split('/').map((p) => (/^\d+$/.test(p) ? Number(p) : /^[XYZ]$/.test(p) ? 0 : 1))
  return sum + Math.max(...parts)
}, 0)

export const BASICS = new Set(['Plains', 'Island', 'Swamp', 'Mountain', 'Forest', 'Wastes', 'Snow-Covered Plains', 'Snow-Covered Island', 'Snow-Covered Swamp', 'Snow-Covered Mountain', 'Snow-Covered Forest'])

/** By what they cost: 0 and 1, 2, 3, 4, 5, 6 and more, and lands. */
export const COSTS = ['0–1', '2', '3', '4', '5', '6+', 'Lands']
export const pileOf = (types: readonly string[], value: number): number => (kindOf(types) === KINDS.length - 1 ? 6 : Math.max(0, Math.min(5, Math.ceil(value) - 1)))

export const total = (list: readonly DeckEntry[]): number => list.reduce((n, x) => n + x.count, 0)
export const countOf = (list: readonly DeckEntry[], name: string): number => list.reduce((n, x) => n + (x.name === name ? x.count : 0), 0)

/** One copy taken out of one list and put into the other: both lists anew, or as they were if there is none to take. */
export function moved(name: string, from: readonly DeckEntry[], to: readonly DeckEntry[]): [DeckEntry[], DeckEntry[]] {
  if (countOf(from, name) < 1) return [[...from], [...to]]
  let taken = false
  const left = from.flatMap((x) => { if (taken || x.name !== name) return [x]; taken = true; return x.count > 1 ? [{ ...x, count: x.count - 1 }] : [] })
  return [left, to.some((x) => x.name === name) ? to.map((x) => (x.name === name ? { ...x, count: x.count + 1 } : x)) : [...to, { name, count: 1 }]]
}

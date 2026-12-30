import { sectionOf } from '../cards/binder.ts'
import { hash2 } from '../world/rng.ts'

// What was drafted, laid out and made a deck of; and which sets a town drafts today. Nothing here knows how it is drawn.

export const BASICS = ['Plains', 'Island', 'Swamp', 'Mountain', 'Forest'] as const
export const DECK = 40

/** What there is to know of a card to lay it in its pile. at is its place in the pool, which tells one copy from another. */
export interface Laid { at: number; name: string; colors: string[]; types: string[]; manaValue: number }

const byCostAndName = (a: Laid, b: Laid) => a.manaValue - b.manaValue || (a.name < b.name ? -1 : a.name > b.name ? 1 : a.at - b.at)

/** A pile for each color, then those of several, artifacts and lands; the cheapest first in each, and no empty ones. section is as in the binder. */
export function byColor<T extends Laid>(cards: readonly T[]): { section: number; cards: T[] }[] {
  const piles: T[][] = Array.from({ length: 8 }, () => [])
  for (const c of cards) piles[sectionOf(c)].push(c)
  return piles.map((some, section) => ({ section, cards: some.sort(byCostAndName) })).filter(p => p.cards.length)
}

/** Piles for a deck: what costs 0 or 1, 2, 3, 4, 5, and 6 or more, creatures first; and lands. */
export function byCost<T extends Laid>(cards: readonly T[]): T[][] {
  const piles: T[][] = Array.from({ length: 7 }, () => []), creature = (c: T) => (c.types.includes('Creature') ? 0 : 1)
  for (const c of cards) piles[c.types.includes('Land') ? 6 : Math.max(0, Math.min(5, Math.ceil(c.manaValue) - 1))].push(c)
  return piles.map(p => p.sort((a, b) => creature(a) - creature(b) || byCostAndName(a, b)))
}

/** Basic lands for these mana costs, so many of them altogether, by how often each color is asked for; every color asked for has one at least, if there are enough. */
export function landsFor(costs: readonly string[], count: number): number[] {
  const asked = [...'WUBRG'].map(c => costs.reduce((n, cost) => n + (cost.match(/\{[^}]+\}/g) ?? []).filter(s => s.includes(c)).length, 0)), all = asked.reduce((a, b) => a + b, 0)
  if (count <= 0) return [0, 0, 0, 0, 0]
  if (!all) return [count, 0, 0, 0, 0]
  const lands = asked.map(n => (n ? Math.max(1, Math.floor(count * n / all)) : 0)), sum = () => lands.reduce((a, b) => a + b, 0), short = (i: number) => (asked[i] ? count * asked[i] / all - lands[i] : -Infinity)
  while (sum() < count) lands[[0, 1, 2, 3, 4].reduce((a, b) => (short(b) > short(a) ? b : a))]++
  while (sum() > count) lands[lands.indexOf(Math.max(...lands))]--
  return lands
}

export interface Entry { name: string; count: number }
/** A deck in the making: which cards of the pool are in it, by their places, and how many of each basic land. */
export interface Making { chosen: ReadonlySet<number>; lands: readonly number[] }

export function made(pool: readonly { name: string }[], entries: readonly Entry[]): Making {
  const left = new Map(entries.map(e => [e.name, e.count])), chosen = new Set<number>()
  pool.forEach(({ name }, at) => { const n = left.get(name) ?? 0; if (n > 0) { chosen.add(at); left.set(name, n - 1) } })
  return { chosen, lands: BASICS.map(b => left.get(b) ?? 0) }
}
export function entries(pool: readonly { name: string }[], { chosen, lands }: Making): Entry[] {
  const counts = new Map<string, number>()
  for (const at of chosen) counts.set(pool[at].name, (counts.get(pool[at].name) ?? 0) + 1)
  BASICS.forEach((b, i) => { if (lands[i]) counts.set(b, (counts.get(b) ?? 0) + lands[i]) })
  return [...counts].map(([name, count]) => ({ name, count }))
}
export const size = ({ chosen, lands }: Making): number => chosen.size + lands.reduce((a, b) => a + b, 0)

/** The sets a town has packs on the table for today: always the newest, and two others that change from day to day and town to town. */
export function today<T>(newestFirst: readonly T[], town: number, day: number, most = 3): T[] {
  const left = newestFirst.slice(1), out = newestFirst.slice(0, 1)
  for (let n = 1; out.length < most && left.length; n++) out.push(...left.splice(Math.floor(hash2(town * 7 + n, day, 4099) * left.length), 1))
  return out
}

import { ROSTER, SET_NAMES } from '../world/mobs.ts'

// What the field guide and the records say, out of the duels as the game's server has them (Books/BooksModule.cs).

export interface DuelRow { creature: string; foe: string | null; strength: number; won: boolean | null; turns: number | null; deck: string | null; place: string | null; card: string | null; at: string }
export interface SeenDeck { creature: string; name: string; of: number; cards: { name: string; count: number }[] }
export interface Guide {
  began: string
  duels: DuelRow[]
  decks: SeenDeck[]
  coins: { kind: string; came: number; went: number }[]
  counts: { kind: string; times: number }[]
  drafts: { set: string; place: number }[]
  /** The shops' constructed tournaments, in the same way. */
  cups?: { set: string; place: number }[]
  /** By which ways cards came (Copy.how), how many of them shone, the packs opened, the drafts sat down to, and the cards that went over a counter. */
  hoard: { came: { kind: string; times: number }[]; foils: number; packs: number; drafts: number; sold: number }
}

export type Creature = (typeof ROSTER)[number]
/** A creature's pages in the guide. One whose deck is known may still not have been met: others play it too. */
export interface Entry { creature: Creature; no: number; met: number; won: number; lost: number; first: string | null; took: Map<string, number>; gave: Map<string, number>; deck: SeenDeck | null }

/** Whether it was the creature itself, and not a guard or an ambusher who plays its deck: those go by other names. Legends go by the first part of theirs. */
const itself = ({ creature, foe }: DuelRow) => { const name = foe?.replace(/^the /i, ''); return !name || name.includes(creature) || creature.startsWith(`${name}, `) }

export function entries(guide: Guide, released: number): Entry[] {
  const all = ROSTER.filter(k => SET_NAMES.indexOf(k.set) <= released).map((creature, i): Entry => ({ creature, no: i + 1, met: 0, won: 0, lost: 0, first: null, took: new Map(), gave: new Map(), deck: guide.decks.find(d => d.creature === creature.name) ?? null }))
  const by = new Map(all.map(e => [e.creature.name, e]))
  for (const d of guide.duels) {
    const e = by.get(d.creature)
    if (!e || !itself(d)) continue
    e.met++
    e.first ??= d.at
    if (d.won) e.won++
    if (d.won === false) e.lost++
    const pile = d.won ? e.took : e.gave
    if (d.card && d.won !== null) pile.set(d.card, (pile.get(d.card) ?? 0) + 1)
  }
  return all
}

/** Which creatures have been seen with a card in their decks. */
export function carriers(guide: Guide): Map<string, string[]> {
  const out = new Map<string, string[]>()
  for (const d of guide.decks) for (const c of d.cards) out.set(c.name, [...(out.get(c.name) ?? []), d.creature])
  return out
}

const between = (n: number, words: [number, string][]) => words.find(([most]) => n < most)![1]
/** How it gets about, in a few words, from the numbers the world moves it by. */
export function gait(k: Creature): string {
  const pace = (k.pace[0] + k.pace[1]) / 2
  const words = [between(pace, [[0.75, 'Slow'], [0.95, 'In no hurry'], [1.05, 'About as fast as you'], [1.12, 'Faster than you'], [Infinity, 'Much faster than you']])]
  if (k.jumps) words.push('leaps over what you\u2019d jump')
  if (k.still) words.push('stands like a stone until it notices you')
  if (k.poise >= 0.5) words.push('hard to knock back')
  if (k.wind && k.wind < 8) words.push('soon out of breath')
  return `${words.join(', ')}.`
}

/** Won, out of how many that somebody won. */
export type Share = [won: number, of: number]
export interface Summary { duels: number; won: number; lost: number; drawn: number; /** How many of the latest were won in a row, and the most that ever were. */ streak: number; longest: number; colors: Map<number, Share>; strengths: Share[]; best: DuelRow | null }

const HOMES = new Map(ROSTER.map(k => [k.name, k.home]))
export function summary(duels: readonly DuelRow[]): Summary {
  const s: Summary = { duels: duels.length, won: 0, lost: 0, drawn: 0, streak: 0, longest: 0, colors: new Map([0, 1, 2, 3, 4, 8].map(c => [c, [0, 0]])), strengths: Array.from({ length: 5 }, () => [0, 0]), best: null }
  for (const d of duels) {
    if (d.won === null) { s.drawn++; continue }
    if (d.won) { s.won++; s.longest = Math.max(s.longest, ++s.streak) } else { s.lost++; s.streak = 0 }
    const shares = [...(HOMES.get(d.creature) ?? []).map(c => s.colors.get(c)), s.strengths[d.strength - 1]]
    for (const share of shares) if (share) { share[0] += Number(d.won); share[1]++ }
    // The best is over the strongest, and of those the quickest.
    if (d.won && (!s.best || d.strength > s.best.strength || (d.strength === s.best.strength && (d.turns ?? 99) < (s.best.turns ?? 99)))) s.best = d
  }
  return s
}

/** So many tiles in words, a tile being about a yard. */
export function distance(tiles: number): string {
  if (tiles < 880) return `${Math.round(tiles).toLocaleString('en-US')} yards`
  const miles = tiles / 1760
  return `${miles < 10 ? miles.toFixed(1) : Math.round(miles).toLocaleString('en-US')} miles`
}

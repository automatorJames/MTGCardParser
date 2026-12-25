import type { Copy } from '../cards/world.ts'
import { POCKETS, sectionOf } from '../cards/binder.ts'

// How the album is laid out, and what in it is full. The sets, the order of their cards and the prizes come from the game's
// server (Books/Album.cs). Nothing here knows how a page is drawn.

export interface Promised { key: string; coins: number; packs: number; shines: string | null }
export interface AlbumSet { key: string; name: string; code: string; also: string[]; released: string; cards: { name: string; rarity: number }[]; prizes: Promised[] }
/** The sets that are out, and how many are yet to come. */
export interface Album { sets: AlbumSet[]; more: number }

/** A card's place in the album: which set it is for, its number there, and the copies that lie in it, none if it is missing. A loose one belongs to no set. */
export interface Slot { set: AlbumSet | null; no: number; name: string; rarity: number; copies: Copy[]; /** Copies one has that are from elsewhere. */ other: Copy[] }

export type Leaf =
  | { kind: 'front' }
  | { kind: 'contents' }
  | { kind: 'title'; set: AlbumSet }
  /** n is which of its set's pages it is, from 1. */
  | { kind: 'pockets'; set: AlbumSet | null; n: number; slots: (Slot | null)[] }
  | { kind: 'blank'; set: AlbumSet | null }

type Piles = readonly { name: string; copies: Copy[] }[]
/** One that isn't real fits like any other. That it doesn't count, the player hears as they ask for the prize. */
const fits = (set: AlbumSet, c: Copy) => (c.set === set.code || set.also.includes(c.set))

/** Every pocket of every set, and after them whatever fits in none. */
export function slots(album: Album, piles: Piles): { sets: Slot[][]; loose: Slot[] } {
  const mine = new Map(piles.map(p => [p.name, p.copies])), left = new Map(piles.map(p => [p.name, new Set(p.copies)]))
  const sets = album.sets.map(set => set.cards.map((c, i): Slot => {
    const all = mine.get(c.name) ?? [], copies = all.filter(x => fits(set, x))
    for (const x of copies) left.get(c.name)!.delete(x)
    return { set, no: i + 1, ...c, copies, other: all.filter(x => !copies.includes(x)) }
  }))
  const loose = [...left].flatMap(([name, copies]): Slot[] => (copies.size ? [{ set: null, no: 0, name, rarity: 0, copies: [...copies], other: [] }] : []))
  return { sets, loose }
}

/** How many of some pockets are full, and of how many. */
export const filled = (some: readonly Slot[]): [number, number] => [some.filter(s => s.copies.length).length, some.length]

const chunks = <T>(all: readonly T[]): (T | null)[][] =>
  Array.from({ length: Math.ceil(all.length / POCKETS) }, (_, p) => Array.from({ length: POCKETS }, (_, i) => all[p * POCKETS + i] ?? null))

/** Pages of pockets with nothing between them, of whichever were looked for: always one, and an even number. */
export function plain(some: readonly Slot[]): Leaf[] {
  const out: Leaf[] = chunks(some).map((slots, i) => ({ kind: 'pockets', set: null, n: i + 1, slots }))
  while (!out.length || out.length % 2) out.push({ kind: 'blank', set: null })
  return out
}

/** The whole album, page by page: what is in it, then each set, whose title is always on the left, and what is loose. */
export function leaves(sets: readonly Slot[][], loose: readonly Slot[]): Leaf[] {
  const out: Leaf[] = [{ kind: 'front' }, { kind: 'contents' }]
  for (const all of sets) {
    const { set } = all[0]
    out.push({ kind: 'title', set: set! }, ...chunks(all).map((slots, i): Leaf => ({ kind: 'pockets', set, n: i + 1, slots })))
    if (out.length % 2) out.push({ kind: 'blank', set })
  }
  if (loose.length) out.push(...plain(loose))
  return out
}

/** The slots a prize is for: a page's, a rarity's, or all of them. */
export function needed(prize: Promised, all: readonly Slot[]): readonly Slot[] {
  const [what, , n] = prize.key.split('/'), rarity = ['commons', 'uncommons', 'rares'].indexOf(what)
  return what === 'page' ? all.slice((Number(n) - 1) * POCKETS, Number(n) * POCKETS) : rarity >= 0 ? all.filter(s => s.rarity === rarity) : all
}

/** The prizes that have been earned and not been fetched yet, in the order of the album. */
export const waiting = (sets: readonly Slot[][], had: ReadonlySet<string>): Promised[] =>
  sets.flatMap(all => all[0].set!.prizes.filter(p => !had.has(p.key) && needed(p, all).every(s => s.copies.length)))

/** The page a prize is fetched on. */
export const pageOf = (all: readonly Leaf[], prize: Promised): number => {
  const [what, set, n] = prize.key.split('/')
  return all.findIndex(l => (what === 'page' ? l.kind === 'pockets' && l.set?.key === set && l.n === Number(n) : l.kind === 'title' && l.set.key === set))
}

/** For each kind of card, the page it begins on within a set, or null: what the tabs at the side open. */
export function tabs(all: readonly Leaf[], set: AlbumSet, card: (name: string) => { colors: string[]; types: string[] } | undefined): (number | null)[] {
  const out: (number | null)[] = Array(8).fill(null)
  all.forEach((l, i) => {
    if (l.kind !== 'pockets' || l.set !== set) return
    for (const s of l.slots) { const c = s && card(s.name); if (c) out[sectionOf(c)] ??= i }
  })
  return out
}

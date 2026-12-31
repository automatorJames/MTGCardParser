import type { Copy } from '../cards/world.ts'
import { POCKETS, sectionOf } from '../cards/binder.ts'

// How the album is laid out, and what in it is full. The sets, the order of their cards and the prizes come from the game's
// server (Books/Album.cs). Nothing here knows how a page is drawn.

export interface Promised { key: string; coins: number; packs: number; /** A card's name, or uncommon or rare for any of those. */ card: string | null }
export interface AlbumSet { key: string; name: string; code: string; also: string[]; released: string; cards: { name: string; rarity: number }[]; prizes: Promised[] }
/** What a page may be filled with once it has been full: clean copies, ones won in duels, or foils, if the server says there are any. Percent is what a page pays of its first prize, and allPacks is for the whole set of them. */
export interface Round { key: 'clean' | 'won' | 'foil'; percent: number; packs: number; allPacks: number }
/** The sets that are out, and how many are yet to come; the rounds a page goes; and how many copies are pressed into a foil, 0 while there are none. */
export interface Album { sets: AlbumSet[]; more: number; rounds: Round[]; press: number }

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


/** Whether a copy will do for a prize: any does for a first one, and only its own sort for a round's. The server holds to the same (Album.Counts). */
export const does = (what: string, c: Copy): boolean => (what === 'clean' ? c.wear < 15 : what === 'won' ? c.how === 'won' : what === 'foil' ? c.foil : true)

/** The slots a prize is for: a page's, a rarity's, or all of them. */
export function needed(prize: Promised, all: readonly Slot[]): readonly Slot[] {
  const [what, , n] = prize.key.split('/'), rarity = ['commons', 'uncommons', 'rares'].indexOf(what)
  return what === 'page' || Number(n) ? all.slice((Number(n) - 1) * POCKETS, Number(n) * POCKETS) : rarity >= 0 ? all.filter(s => s.rarity === rarity) : all
}
/** How much there is of what a prize is for, and how much it takes. */
export const toward = (prize: Promised, all: readonly Slot[]): [number, number] => { const what = prize.key.split('/')[0], some = needed(prize, all); return [some.filter(s => s.copies.some(c => does(what, c))).length, some.length] }

/** What there is for filling a page again, or with no page the whole set, once its first prize has been had. */
export function again(album: Album, set: AlbumSet, had: ReadonlySet<string>, n?: number): Promised[] {
  const first = set.prizes.find(p => p.key === (n ? `page/${set.key}/${n}` : `set/${set.key}`)), card = set.prizes.find(p => p.key.startsWith('rares/'))?.card ?? null
  if (!first || !had.has(first.key)) return []
  return album.rounds.map(r => (n ? { key: `${r.key}/${set.key}/${n}`, coins: Math.floor((first.coins * r.percent) / 100), packs: r.packs, card: null } : { key: `${r.key}/${set.key}/all`, coins: 0, packs: r.allPacks, card }))
}

/** The prizes that have been earned and not been fetched yet, in the order of the album; the second time round after the first. */
export function waiting(album: Album, sets: readonly Slot[][], had: ReadonlySet<string>): Promised[] {
  const due = (all: readonly Slot[], some: Promised[]) => some.filter(p => { if (had.has(p.key)) return false; const [have, of] = toward(p, all); return have === of })
  return [...sets.flatMap(all => due(all, all[0].set!.prizes)), ...sets.flatMap(all => { const set = all[0].set!; return due(all, [...set.prizes.filter(p => p.key.startsWith('page/')).flatMap((_, i) => again(album, set, had, i + 1)), ...again(album, set, had)]) })]
}

/** The page a prize is fetched on. */
export const pageOf = (all: readonly Leaf[], prize: Promised): number => {
  const [what, set, n] = prize.key.split('/')
  return all.findIndex(l => (what === 'page' || Number(n) ? l.kind === 'pockets' && l.set?.key === set && l.n === Number(n) : l.kind === 'title' && l.set.key === set))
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

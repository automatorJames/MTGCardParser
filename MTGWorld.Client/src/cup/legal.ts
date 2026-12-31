import type { Entry } from '../cards/world.ts'

// Which cards and decks are allowed in the shops' tournaments. The server knows the rules (its Cup/Formats.cs) and says which cards are legal
// while one set is the latest that is out; here a deck is held to them as it is built. Both sides judge the same decks (MTGWorld.Tests/legality.json).

export interface AllowedSet { code: string; name: string; /** One of the game's own sets, or null for a core set. */ key: string | null }
/** As the server sends it. */
export interface FormatView { released: number; name: string; word: string; sets: AllowedSet[]; legal: string[]; banned: string[]; restricted: string[]; legends: string[]; past: string[] }
export interface Format { released: number; name: string; word: string; sets: AllowedSet[]; legal: Set<string>; banned: Set<string>; restricted: Set<string>; legends: Set<string>; past: Set<string> }
export const formatOf = (v: FormatView): Format => ({ ...v, legal: new Set(v.legal), banned: new Set(v.banned), restricted: new Set(v.restricted), legends: new Set(v.legends), past: new Set(v.past) })

/** The fewest cards of a tournament deck, and the most of its sideboard and of one card. */
export const LEAST = 60, SIDE = 15, FOUR = 4

/** Why there may be fewer of a card than of others, or none: it is banned, its sets have left, it isn't out yet; or there may be only one. */
export type Why = 'banned' | 'past' | 'early' | 'restricted' | 'legend'
/** What is wrong with a card in a deck: that, or there are more than four, or more than the player has to play with. */
export type Blame = Why | 'many' | 'lacks'

const BASIC = /^(Snow-Covered )?(Plains|Island|Swamp|Mountain|Forest|Wastes)$/

/** How many of a card a deck may have, and why if that isn't four. */
export function stands(f: Format, name: string): { most: number; why: Why | null } {
  if (BASIC.test(name)) return { most: Infinity, why: null }
  if (f.restricted.has(name)) return { most: 1, why: 'restricted' }
  if (f.legends.has(name)) return { most: 1, why: 'legend' }
  if (f.legal.has(name)) return { most: FOUR, why: null }
  return { most: 0, why: f.banned.has(name) ? 'banned' : f.past.has(name) ? 'past' : 'early' }
}

/** In a sentence, for whoever points at a card. */
export const WORDS: Record<Blame, string> = {
  banned: 'Not legal in tournaments: it is banned.',
  past: 'Not legal in tournaments: the sets it is in aren\u2019t allowed any more.',
  early: 'Not legal in tournaments: it hasn\u2019t come out yet.',
  restricted: 'Restricted: a tournament deck may have only one of it.',
  legend: 'A tournament deck may have only one of each legendary card.',
  many: 'A tournament deck may have only four of a card.',
  lacks: 'You don\u2019t have that many with you that are fit to play.',
}
export const legalWords = (f: Format, name: string): string => { const { why } = stands(f, name); return why ? WORDS[why] : 'Legal in tournaments.' }

export interface Verdict { legal: boolean; /** In a few words each. */ troubles: string[]; /** The cards that are to blame. */ cards: Map<string, Blame> }
const total = (e: readonly Entry[]) => e.reduce((n, x) => n + x.count, 0), cards = (n: number) => (n === 1 ? '1 card' : `${n} cards`)

/** What a tournament would say to a deck; fit is how many of a card the player has to play with, if that matters. */
export function judge(f: Format, main: readonly Entry[], side: readonly Entry[], fit?: (name: string) => number): Verdict {
  const counts = new Map<string, number>(), blame = new Map<string, Blame>(), troubles: string[] = [], size = total(main), beside = total(side)
  let not = 0, over = 0, lacks = 0
  for (const x of [...main, ...side]) counts.set(x.name, (counts.get(x.name) ?? 0) + x.count)
  for (const [name, n] of counts) {
    const { most, why } = stands(f, name)
    if (!most) { not++; blame.set(name, why!) }
    else if (n > most) { over++; blame.set(name, why ?? 'many') }
    else if (fit && most < Infinity && fit(name) < n) { lacks++; blame.set(name, 'lacks') }
  }
  if (size < LEAST) troubles.push(`${cards(size)}; needs ${LEAST}`)
  if (not) troubles.push(`${cards(not)} not legal`)
  if (over) troubles.push(`too many of ${cards(over)}`)
  if (lacks) troubles.push(`${cards(lacks)} missing or worn`)
  if (beside > SIDE) troubles.push(`${beside} in the sideboard; ${SIDE} at most`)
  return { legal: !troubles.length, troubles, cards: blame }
}

/** What a change of the rules does to a player: the cards that may not be played any more, those of which there may be only one now, and the decks that were legal and aren't. still: how many decks were legal and are. */
export function struck<D extends { id: number; name: string; main: readonly Entry[]; sideboard: readonly Entry[] }>(was: Format, is: Format, has: readonly string[], decks: readonly D[], fit?: (name: string) => number) {
  const out = has.filter(n => stands(was, n).most && !stands(is, n).most), one = has.filter(n => stands(was, n).most > 1 && stands(is, n).most === 1)
  const were = decks.filter(d => judge(was, d.main, d.sideboard, fit).legal).map(d => ({ id: d.id, name: d.name, ...judge(is, d.main, d.sideboard, fit) })), lost = were.filter(d => !d.legal)
  return { out, one, decks: lost, still: were.length - lost.length }
}

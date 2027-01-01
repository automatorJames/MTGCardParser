import { ask, type Entry } from '../cards/world.ts'
import type { PackCard, StandingView } from './api.ts'

// What the player has drafted so far, in all of their games and from the menu (MTGWorld.Server/Draft/Records.cs), and what it comes to.

export interface GameRecord { id: number; game: number; won: boolean | null; reason: string; turns: number; at: string; replay: boolean }
export interface MatchRecord { round: number; for: string; foe: string; colors: string; won: boolean | null; gamesWon: number; gamesLost: number; how: string | null; games: GameRecord[] }
export interface DraftRecord {
  id: number; set: string; name: string; number: number; menu: boolean; game: string | null; town: string; began: string; changed: string
  phase: 'picking' | 'building' | 'playing' | 'over'; over: boolean; place: number | null; bestOf: number; lent: boolean; colors: string; matches: MatchRecord[]
}
export interface DraftDetail { draft: DraftRecord; pool: PackCard[]; deck: Entry[]; standings: StandingView[] }

export const records = {
  /** Whom one drafts as from the menu: a player in no game. */
  practice: async () => (await ask<{ id: number }>('practice', 'POST')).id,
  all: () => ask<DraftRecord[]>('drafts'),
  one: (id: number) => ask<DraftDetail>(`drafts/${id}`),
  replay: <T>(game: number, reveal: boolean) => ask<T>(`drafts/games/${game}?reveal=${reveal}`),
}

/** What is to be seen of them; an empty word is everything. */
export interface Filter { where: '' | 'menu' | 'world'; set: string; color: string; bestOf: '' | '1' | '3'; result: '' | 'won' | 'top' | 'bottom' | 'left' | 'going'; days: number }
export const ALL: Filter = { where: '', set: '', color: '', bestOf: '', result: '', days: 0 }

const RESULTS: Record<Exclude<Filter['result'], ''>, (d: DraftRecord) => boolean> = {
  won: d => d.place === 1, top: d => d.place !== null && d.place <= 4, bottom: d => d.place !== null && d.place > 4,
  left: d => d.over && d.place === null, going: d => !d.over,
}

/** @param now in ms. */
export function seen(all: readonly DraftRecord[], f: Filter, now: number): DraftRecord[] {
  return all.filter(d => (!f.where || d.menu === (f.where === 'menu')) && (!f.set || d.set === f.set) && (!f.color || d.colors.includes(f.color)) && (!f.bestOf || String(d.bestOf) === f.bestOf)
    && (!f.result || RESULTS[f.result](d)) && (!f.days || now - Date.parse(d.began) < f.days * 86400000))
}

export interface Tally { drafts: number; /** Those with a place. */ finished: number; firsts: number; /** The mean place, or null without any. */ place: number | null; matches: [won: number, lost: number]; games: [won: number, lost: number] }

export function tally(all: readonly DraftRecord[]): Tally {
  const placed = all.filter(d => d.place !== null), matches = all.flatMap(d => d.matches).filter(m => m.won !== null)
  return {
    drafts: all.length, finished: placed.length, firsts: placed.filter(d => d.place === 1).length,
    place: placed.length ? placed.reduce((n, d) => n + d.place!, 0) / placed.length : null,
    matches: [matches.filter(m => m.won).length, matches.filter(m => !m.won).length],
    games: [matches.reduce((n, m) => n + m.gamesWon, 0), matches.reduce((n, m) => n + m.gamesLost, 0)],
  }
}

/** So many of a hundred, or a dash where there is nothing to go by. */
export const share = ([won, lost]: readonly [number, number]): string => (won + lost ? `${Math.round((100 * won) / (won + lost))}%` : '\u2013')

/** How often each place from the first to the eighth was theirs. */
export const places = (all: readonly DraftRecord[]): number[] => Array.from({ length: 8 }, (_, i) => all.filter(d => d.place === i + 1).length)

/** The same by set or by color of the deck, those most often drafted first. A deck of two colors counts for both. */
export function by(all: readonly DraftRecord[], what: 'set' | 'color'): { key: string; name: string; tally: Tally }[] {
  const groups = new Map<string, DraftRecord[]>()
  for (const d of all) for (const key of what === 'set' ? [d.set] : d.colors) groups.set(key, [...(groups.get(key) ?? []), d])
  return [...groups].map(([key, own]) => ({ key, name: what === 'set' ? own[0].name : key, tally: tally(own) })).sort((a, b) => b.tally.drafts - a.tally.drafts || a.name.localeCompare(b.name))
}

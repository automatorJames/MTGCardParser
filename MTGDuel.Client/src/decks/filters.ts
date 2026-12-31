import { fold, type Pool, type PoolCard } from './pool'

// What the collection shows: the search and filters the player set, applied to the pool. Pure functions, so the
// shipped builder (and any test) can reuse them.

export const COLORS = ['W', 'U', 'B', 'R', 'G', 'C'] as const
export type ColorChoice = (typeof COLORS)[number]
export const COLOR_NAMES: Record<ColorChoice, string> = { W: 'White', U: 'Blue', B: 'Black', R: 'Red', G: 'Green', C: 'Colorless' }

/** How chosen colors match: any one of them; all of them (and maybe more); exactly them; only them (or fewer). */
export type ColorMode = 'any' | 'all' | 'exact' | 'within'

export const TYPES = ['Creature', 'Instant', 'Sorcery', 'Artifact', 'Enchantment', 'Planeswalker', 'Land', 'Battle', 'Kindred'] as const
export const SUPERTYPES = ['Legendary', 'Basic', 'Snow'] as const
export const RARITIES = ['common', 'uncommon', 'rare', 'mythic', 'special'] as const
export const MANA_VALUES = [0, 1, 2, 3, 4, 5, 6, 7] as const

export type SortKey = 'name' | 'manaValue' | 'color' | 'rarity' | 'newest' | 'oldest'

export interface Filters {
  text: string
  colors: ColorChoice[]
  colorMode: ColorMode
  types: string[]
  supertypes: string[]
  rarities: string[]
  /** 7 means seven or more. */
  manaValues: number[]
  /** Set codes: a card printed in any of them. */
  sets: string[]
  sort: SortKey
  /** Only cards the player has, in a game where cards are had. */
  mine?: boolean
  /** Only cards that pass what the game asks besides. */
  only?: boolean
}

export const NO_FILTERS: Filters = { text: '', colors: [], colorMode: 'any', types: [], supertypes: [], rarities: [], manaValues: [], sets: [], sort: 'name' }

export function isFiltered(f: Filters) {
  return f.text.trim() !== '' || f.colors.length > 0 || f.types.length > 0 || f.supertypes.length > 0 || f.rarities.length > 0 || f.manaValues.length > 0 || f.sets.length > 0
}

const RARITY_ORDER: Record<string, number> = { common: 0, uncommon: 1, rare: 2, mythic: 3, special: 4, bonus: 4 }

/** The cards the filters let through, sorted. */
export function applyFilters(pool: Pool, f: Filters, has?: (name: string) => boolean, passes?: (name: string) => boolean): PoolCard[] {
  const words = fold(f.text).split(' ').filter(Boolean)
  const wanted = new Set<string>(f.colors)
  const out: number[] = []
  for (let i = 0; i < pool.cards.length; i++) {
    const card = pool.cards[i]
    if (f.mine && has && !has(card.name)) continue
    if (f.only && passes && !passes(card.name)) continue
    if (words.length > 0) {
      const key = pool.keys[i]
      // Every word must start a word of the name ("light bol" finds Lightning Bolt).
      if (!words.every((w) => key.includes(' ' + w))) continue
    }
    if (wanted.size > 0 && !colorsMatch(card, wanted, f.colorMode)) continue
    if (f.types.length > 0 && !f.types.some((t) => card.types.includes(t))) continue
    if (f.supertypes.length > 0 && !f.supertypes.every((t) => card.types.includes(t))) continue
    if (f.rarities.length > 0 && !f.rarities.includes(card.rarity === 'bonus' ? 'special' : card.rarity)) continue
    if (f.manaValues.length > 0 && !f.manaValues.includes(Math.min(7, Math.floor(card.manaValue)))) continue
    if (f.sets.length > 0 && !f.sets.some((s) => card.sets.includes(s))) continue
    out.push(i)
  }
  const cmp = comparer(pool, f.sort)
  out.sort(cmp)
  return out.map((i) => pool.cards[i])
}

/** Filters as stored by an older builder (one set, as `set`), brought up to date. */
export function upgradeFilters(f: Partial<Filters> & { set?: string }): Filters {
  const { set, ...rest } = f
  const sets = Array.isArray(rest.sets) ? rest.sets : set ? [set] : []
  return { ...NO_FILTERS, ...rest, sets }
}

function colorsMatch(card: PoolCard, wanted: Set<string>, mode: ColorMode) {
  const has = card.colors.length === 0 ? new Set(['C']) : new Set(card.colors)
  switch (mode) {
    case 'any': return [...has].some((c) => wanted.has(c))
    case 'all': return [...wanted].every((c) => has.has(c))
    case 'exact': return has.size === wanted.size && [...wanted].every((c) => has.has(c))
    case 'within': return [...has].every((c) => wanted.has(c))
  }
}

/** WUBRG, then multicolored, then colorless, then lands. */
export function colorRank(card: PoolCard) {
  if (card.types.includes('Land')) return 8
  if (card.colors.length === 0) return 7
  if (card.colors.length > 1) return 6
  return 'WUBRG'.indexOf(card.colors[0])
}

function comparer(pool: Pool, sort: SortKey) {
  const name = (a: number, b: number) => (pool.cards[a].name < pool.cards[b].name ? -1 : pool.cards[a].name > pool.cards[b].name ? 1 : 0)
  switch (sort) {
    case 'manaValue': return (a: number, b: number) => pool.cards[a].manaValue - pool.cards[b].manaValue || name(a, b)
    case 'color': return (a: number, b: number) => colorRank(pool.cards[a]) - colorRank(pool.cards[b]) || pool.cards[a].manaValue - pool.cards[b].manaValue || name(a, b)
    case 'rarity': return (a: number, b: number) => (RARITY_ORDER[pool.cards[b].rarity] ?? 0) - (RARITY_ORDER[pool.cards[a].rarity] ?? 0) || name(a, b)
    case 'newest': return (a: number, b: number) => (pool.firstReleased[a] < pool.firstReleased[b] ? 1 : pool.firstReleased[a] > pool.firstReleased[b] ? -1 : name(a, b))
    case 'oldest': return (a: number, b: number) => (pool.firstReleased[a] < pool.firstReleased[b] ? -1 : pool.firstReleased[a] > pool.firstReleased[b] ? 1 : name(a, b))
    default: return name
  }
}

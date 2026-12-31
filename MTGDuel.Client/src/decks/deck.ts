import type { Pool, PoolCard } from './pool'

// A deck being built, and what can be done to it. Immutable updates, so the builder can keep an undo history.

/** A card in a deck; `printing` ("m10:146") is the printing whose art it shows, absent for the card's default art. */
export interface DeckEntry { name: string; count: number; printing?: string | null }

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

function change(entries: DeckEntry[], name: string, by: number, printing?: string | null): DeckEntry[] {
  const at = entries.findIndex((x) => x.name === name)
  if (at < 0) return by > 0 ? [...entries, printing ? { name, count: by, printing } : { name, count: by }] : entries
  const count = entries[at].count + by
  return count > 0 ? entries.map((x, i) => (i === at ? { ...x, count } : x)) : entries.filter((_, i) => i !== at)
}

/**
 * One more (or n more) of a card, unless that breaks its copy limit: returns null then. A card new to the board
 * takes the printing given (the art it was shown with); one already there keeps its own.
 */
export function add(deck: Deck, card: PoolCard, board: Board = 'main', n = 1, printing?: string | null): Deck | null {
  if (card.limit != null && copies(deck, card.name) + n > card.limit) return null
  const other: Board = board === 'main' ? 'sideboard' : 'main'
  return { ...deck, [board]: change(deck[board], card.name, n, printing ?? deck[other].find((x) => x.name === card.name)?.printing) }
}

/** The art a card shows in the deck: a printing ("m10:146"), or null for its default; both boards follow it. */
export function setPrinting(deck: Deck, name: string, printing: string | null): Deck {
  const set = (entries: DeckEntry[]) => entries.map((x) => {
    if (x.name !== name) return x
    const { printing: _, ...rest } = x
    return printing ? { ...rest, printing } : rest
  })
  return { ...deck, main: set(deck.main), sideboard: set(deck.sideboard) }
}

/** The printing a deck shows a card in, if it chose one. */
export const printingIn = (deck: Deck, name: string) => deck.main.find((x) => x.name === name)?.printing ?? deck.sideboard.find((x) => x.name === name)?.printing ?? null

export function remove(deck: Deck, name: string, board: Board = 'main', n = 1): Deck {
  return { ...deck, [board]: change(deck[board], name, -n) }
}

/** A copy from one board to the other. */
export function move(deck: Deck, name: string, from: Board): Deck {
  if (countOf(deck[from], name) === 0) return deck
  const to: Board = from === 'main' ? 'sideboard' : 'main'
  return { ...deck, [from]: change(deck[from], name, -1), [to]: change(deck[to], name, 1, printingIn(deck, name)) }
}

/** What a change comes to where one copy of a card has to stay in the main deck: were the last one gone from there, it stays, and only the rest is done. The deck as it was where nothing is left to do. */
export function hold(before: Deck, after: Deck, name: string): Deck {
  const at = before.main.findIndex((x) => x.name === name)
  if (at < 0 || countOf(after.main, name) > 0) return after
  // One that went to the sideboard comes back from there.
  const sideboard = countOf(after.sideboard, name) > countOf(before.sideboard, name) ? change(after.sideboard, name, -1) : after.sideboard
  const held = { ...after, main: [...after.main.slice(0, at), { ...before.main[at], count: 1 }, ...after.main.slice(at)], sideboard }
  return sameCards(before, held) ? before : held
}

/** The cards over their copy limit or not in the pool, as the server would report them. */
export function problems(deck: Deck, pool: Pool, owned?: (name: string) => number): string[] {
  const out: string[] = []
  const names = new Set([...deck.main, ...deck.sideboard].map((x) => x.name))
  for (const name of names) {
    const card = pool.byName.get(name)
    const n = copies(deck, name)
    if (!card) out.push(`${name}: not a card the engine can run`)
    else if (card.limit != null && n > card.limit) out.push(`${name}: ${n} copies (at most ${card.limit})`)
    else if (owned && n > owned(name)) out.push(`${name}: ${n} in the deck, and you have ${owned(name)}`)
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

/**
 * The deck as text: "4 Name" lines, then "Sideboard" and its lines (what the importer and most tools read). A chosen
 * printing follows its name as Arena writes it, "4 Lightning Bolt (M10) 146", which the importer reads back.
 */
export function toText(deck: Deck): string {
  const line = (x: DeckEntry) => {
    const [set, number] = x.printing?.split(':') ?? []
    return set && number ? `${x.count} ${x.name} (${set.toUpperCase()}) ${number}` : `${x.count} ${x.name}`
  }
  const lines = deck.main.map(line)
  if (deck.sideboard.length > 0) lines.push('', 'Sideboard', ...deck.sideboard.map(line))
  return lines.join('\n') + '\n'
}

/** Adds one list's entries to another's. */
export function merge(into: DeckEntry[], from: DeckEntry[]): DeckEntry[] {
  let out = into
  for (const x of from) out = change(out, x.name, x.count, x.printing)
  return out
}

export function sameCards(a: Deck, b: Deck) {
  const entries = (list: DeckEntry[]) => [...list].sort(byName).map((x) => [x.name, x.count, x.printing ?? null])
  const key = (d: Deck) => JSON.stringify([d.name, d.notes, entries(d.main), entries(d.sideboard)])
  return key(a) === key(b)
}

const byName = (a: DeckEntry, b: DeckEntry) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0)

/** A card the pool doesn't have (a saved deck from an older corpus): shown by name, still removable. */
export function unknownCard(name: string): PoolCard {
  return { name, faces: [name], manaCost: '', manaValue: 0, colors: [], identity: [], typeLine: '', types: [], rarity: 'common', set: '', sets: [], scan: null, art: null, limit: 4 }
}

/** The basic land for each color, and for colorless mana. */
export const BASIC_FOR: Record<string, string> = { W: 'Plains', U: 'Island', B: 'Swamp', R: 'Mountain', G: 'Forest', C: 'Wastes' }
const PLAIN_BASICS = new Set(Object.values(BASIC_FOR))

/**
 * Colored mana symbols in a cost, by color. A hybrid symbol counts a share for each of its colors ({W/U} is half
 * white, half blue); {2/W} and Phyrexian {R/P} count as their color. Generic, X and snow count for nothing.
 */
export function pips(manaCost: string): Record<string, number> {
  const out: Record<string, number> = {}
  for (const [, symbol] of manaCost.matchAll(/\{([^}]+)\}/g)) {
    const colors = symbol.toUpperCase().split('/').filter((x) => 'WUBRG'.includes(x) && x.length === 1)
    for (const c of colors) out[c] = (out[c] ?? 0) + 1 / colors.length
  }
  return out
}

export interface LandPlan {
  /** The main deck with its basic lands replaced. */
  main: DeckEntry[]
  /** The basics it now holds. */
  basics: DeckEntry[]
  /** Lands in all, basics and others. */
  lands: number
  spells: number
  averageManaValue: number
  /** Colored symbols across the spells' costs, by color. */
  pips: Record<string, number>
}

/**
 * Basic lands to suit the deck, as MTGO's auto-land does: how many from how costly the spells are (a land share of
 * 28% plus 4.5 points per mana of average mana value, kept within 33-45%, so 20-21 lands for 40 cheap spells, 24-25 for
 * 36 midrange ones, 16-17 for a 23-spell limited deck); which ones from the colored symbols in the spells' costs,
 * shared out in proportion with every color used getting at least one. Lands other than the five plain basics (and
 * Wastes) stay and count toward the total. Returns why not when it can't.
 */
export function planLands(deck: Deck, pool: Pool): LandPlan | string {
  let spells = 0
  let manaValue = 0
  let otherLands = 0
  const symbols: Record<string, number> = {}
  for (const x of deck.main) {
    const card = pool.byName.get(x.name)
    if (!card) continue
    if (card.types.includes('Land')) {
      if (!PLAIN_BASICS.has(card.name)) otherLands += x.count
      continue
    }
    spells += x.count
    manaValue += card.manaValue * x.count
    for (const [c, n] of Object.entries(pips(card.manaCost))) symbols[c] = (symbols[c] ?? 0) + n * x.count
  }
  if (spells === 0) return 'Add some spells first: the lands follow their colors and costs'
  const average = manaValue / spells
  const share = Math.min(0.45, Math.max(0.33, 0.28 + 0.045 * average))
  const lands = Math.round((spells * share) / (1 - share))
  const wanted = Math.max(0, lands - otherLands)
  const colors = Object.keys(symbols).filter((c) => symbols[c] > 0).sort((a, b) => 'WUBRG'.indexOf(a) - 'WUBRG'.indexOf(b))
  const counts: Record<string, number> = {}
  if (wanted > 0 && colors.length === 0) counts.C = wanted
  else if (wanted > 0) {
    // Largest remainders: each color its whole share, then the leftovers to the biggest fractions.
    const sum = colors.reduce((n, c) => n + symbols[c], 0)
    const exact = colors.map((c) => ({ c, v: (symbols[c] / sum) * wanted }))
    for (const { c, v } of exact) counts[c] = Math.floor(v)
    let left = wanted - colors.reduce((n, c) => n + counts[c], 0)
    for (const { c } of [...exact].sort((a, b) => (b.v - Math.floor(b.v)) - (a.v - Math.floor(a.v)))) {
      if (left-- <= 0) break
      counts[c]++
    }
    // A splash still gets its land, taken from the color with the most.
    for (const c of colors) {
      if (counts[c] > 0) continue
      const most = colors.reduce((a, b) => (counts[b] > counts[a] ? b : a))
      if (counts[most] <= 1) break
      counts[most]--
      counts[c] = 1
    }
  }
  const basics: DeckEntry[] = []
  for (const c of [...'WUBRG', 'C']) {
    if (!counts[c]) continue
    const name = BASIC_FOR[c]
    if (!pool.byName.has(name)) return `${name} isn't a card the engine can run`
    basics.push({ name, count: counts[c] })
  }
  const kept = deck.main.filter((x) => !PLAIN_BASICS.has(x.name))
  return { main: [...kept, ...basics], basics, lands: otherLands + wanted, spells, averageManaValue: average, pips: symbols }
}

/**
 * The basics a land plan adds, in the art to show them in: <paramref name="pick"/>'s choice for each (the newest
 * printing among the sets filtered for, say), else the art the deck already showed that basic in, else the default.
 */
export function withLandArt(plan: LandPlan, before: Deck, pick: (name: string) => string | null | undefined): DeckEntry[] {
  const basics = new Set(plan.basics.map((x) => x.name))
  return plan.main.map((x) => {
    if (!basics.has(x.name)) return x
    const printing = pick(x.name) ?? printingIn(before, x.name)
    return printing ? { ...x, printing } : x
  })
}

/** A batch of edits from cards picked together: one copy each taken out, moved to the other board, or added. */
export type Batch = 'remove' | 'move' | 'add'
export interface Pick { name: string; board: Board }

/** <paramref name="kind"/> for every pick at once; the cards that couldn't be added (a deck's limit reached) named. */
export function applyBatch(deck: Deck, kind: Batch, picks: Pick[], pool: Pool): { deck: Deck; refused: string[] } {
  let d = deck
  const refused: string[] = []
  if (kind === 'add') {
    // One more of each card picked, however many copies of it were picked.
    const seen = new Set<string>()
    for (const p of picks) {
      if (seen.has(`${p.board}|${p.name}`)) continue
      seen.add(`${p.board}|${p.name}`)
      const card = pool.byName.get(p.name)
      const next = card ? add(d, card, p.board) : null
      if (next) d = next
      else refused.push(p.name)
    }
  } else {
    for (const p of picks) d = kind === 'remove' ? remove(d, p.name, p.board) : move(d, p.name, p.board)
  }
  return { deck: d, refused }
}

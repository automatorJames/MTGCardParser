import { useSyncExternalStore } from 'react'
import type { BuilderGame } from '@duel/decks/DeckBuilder'

// The game's server (MTGWorld.Server): who is playing, what they have, and the shops. What it last said the player has
// is kept here, for every part of the screen to read.

export interface Pile { name: string; count: number }
export interface Entry { name: string; count: number }
export interface SavedDeck { id: number; name: string; notes: string; modified: string; main: Entry[]; sideboard: Entry[]; problems: string[] }
export interface Player { id: number; color: number; seed: number; coins: number; worth: number; deckId: number | null; cards: Pile[]; decks: SavedDeck[]; extras?: string[] | null; duel?: Duel | null }
export interface Summary { id: number; color: number; seed: number; coins: number; cards: number; worth: number; played: string }
export interface Ware { name: string; count: number; price: number }
export interface Shop { id: number; grade: number; kind: string; cards: Ware[]; minutesLeft: number; needs: number | null }
/** A duel for a card out of each deck: the match, as the duel hub knows it, against whom, and how many lands the player's deck had to be made up with. */
export interface Duel { id: number; match: string; foe: string; deckName: string; yours: string; theirs: string; lands: number; land: string | null }
/** How a duel went, or null if nobody won it, and the card that changed hands. */
export interface Outcome { won: boolean | null; card: string | null }
/** What a card is worth, and how rare it is, from 0 to 3. */
export interface Value { rarity: number; price: number }

export const RARITY = ['common', 'uncommon', 'rare', 'mythic'] as const
/** The basic lands, which every shop gives away. */
export const FREE = new Set(['Plains', 'Island', 'Swamp', 'Mountain', 'Forest', 'Wastes'].flatMap(x => [x, `Snow-Covered ${x}`]))
/** What a shop gives for a card, of what it asks. The server holds to the same (Market.Gives). */
export const gives = (price: number): number => Math.max(1, Math.floor(price / 2))

let player: Player | null = null
const heard = new Set<() => void>()
function have(p: Player | null) { player = p; for (const f of heard) f() }
export const current = (): Player | null => player
export const usePlayer = (): Player | null => useSyncExternalStore(f => { heard.add(f); return () => { heard.delete(f) } }, current)

async function ask<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  let answer: Response
  try { answer = await fetch(`/api/world/${path}`, { method, headers: body ? { 'Content-Type': 'application/json' } : undefined, body: body ? JSON.stringify(body) : undefined }) } catch { throw new Error(ASLEEP) }
  if (answer.status === 409) throw new Error(((await answer.json()) as { error: string }).error)
  // The proxy answers for a server that isn't there.
  if (!answer.ok) throw new Error(answer.status >= 500 ? ASLEEP : `The game\u2019s server said no (${answer.status}).`)
  return (answer.status === 204 ? undefined : await answer.json()) as T
}
export const ASLEEP = 'The game\u2019s server isn\u2019t answering.'

const mine = (rest: string) => { if (!player) throw new Error('No game is open.'); return `players/${player.id}${rest}` }
const keep = (p: Player): Player => { have(p); return p }

export const world = {
  players: () => ask<Summary[]>('players'),
  begin: async (color: number, seed: number) => keep(await ask<Player>('players', 'POST', { color, seed })),
  open: async (id: number) => keep(await ask<Player>(`players/${id}`)),
  forget: (id: number) => ask<void>(`players/${id}`, 'DELETE'),
  close: () => have(null),
  /** A card found: null where it had been taken before. */
  async find(rarity: number, place: string | null): Promise<{ card: string; coins: number } | null> {
    const f = await ask<{ card: string | null; coins: number; player: Player }>(mine('/found'), 'POST', { rarity, place })
    keep(f.player)
    return f.card ? { card: f.card, coins: f.coins } : null
  },
  /** Sits down to a duel with whoever plays that deck. */
  duel: (foe: { deck: string; foe: string; strength: number; life: number }) => ask<Duel>(mine('/duels'), 'POST', { rival: foe.deck, foe: foe.foe, strength: foe.strength, life: foe.life }),
  /** Gets up from a duel, which loses it unless it is over. */
  async leave(duel: number): Promise<Outcome> {
    const { won, card, player } = await ask<Outcome & { player: Player }>(mine(`/duels/${duel}/leave`), 'POST')
    keep(player)
    return { won, card }
  },
  grant: async () => keep(await ask<Player>(mine('/coins'), 'POST')),
  shop: (id: number, grade: number) => ask<Shop>(mine(`/shops/${id}?grade=${grade}`)),
  async trade(id: number, way: 'buy' | 'sell', name: string, price: number, count = 1): Promise<Shop> {
    const t = await ask<{ player: Player; shop: Shop }>(mine(`/shops/${id}/${way}`), 'POST', { name, count, price })
    keep(t.player)
    return t.shop
  },
  async carry(deck: number) { await ask<void>(mine(`/decks/${deck}/carry`), 'POST'); if (player) have({ ...player, deckId: deck }) },
}

let values: Promise<Map<string, Value>> | null = null
export const loadValues = (): Promise<Map<string, Value>> =>
  (values ??= ask<[string, number, number][]>('values').then(all => new Map(all.map(([name, rarity, price]) => [name, { rarity, price }]))).catch(e => { values = null; throw e }))

const toDeck = (d: SavedDeck) => ({ deck: { id: String(d.id), name: d.name, main: d.main, sideboard: d.sideboard, notes: d.notes }, problems: d.problems })
const refresh = async () => { const decks = await ask<SavedDeck[]>(mine('/decks')); if (player) have({ ...player, decks, deckId: decks.some(d => d.id === player!.deckId) ? player.deckId : null }); return decks }
const size = (e: Entry[]) => e.reduce((n, x) => n + x.count, 0)

/** The player's decks, as the deck builder deals with them. */
export const decks: BuilderGame['decks'] = {
  list: async () => (await refresh()).map(d => ({ id: String(d.id), name: d.name, mainCount: size(d.main), sideboardCount: size(d.sideboard), problems: d.problems })),
  async get(id) { const d = (await refresh()).find(x => String(x.id) === id); if (!d) throw new Error('That deck is gone.'); return toDeck(d) },
  async save(deck) {
    const saved = await ask<SavedDeck>(mine(deck.id ? `/decks/${deck.id}` : '/decks'), deck.id ? 'PUT' : 'POST', { name: deck.name, main: deck.main, sideboard: deck.sideboard, notes: deck.notes })
    await refresh()
    return toDeck(saved)
  },
  async remove(id) { await ask<void>(mine(`/decks/${id}`), 'DELETE'); await refresh() },
}

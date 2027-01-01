import { useSyncExternalStore } from 'react'
import type { BuilderGame } from '@duel/decks/DeckBuilder'
import { settings } from '../settings.ts'

// The game's server (MTGWorld.Server): who is playing, what they have, and the shops. What it last said the player has
// is kept here, for every part of the screen to read.

/**
 * One copy of a card. Wear goes from 0 to 100, and grade says it in words; worth is what a shop would ask for it. Sleeve is
 * 0 for none, then penny, good and fine and the painted ones in their order, and sleeveLeft how many duels it lasts yet. A stored one was left at an inn. How it was got is
 * starter, won, found, bought, drafted or forged, and from says from whom or where. A flaw is something wrong with its picture (copies/flaws.ts).
 */
export interface Copy { id: number; set: string; foil: boolean; flaw: string | null; wear: number; grade: string; worth: number; stored: boolean; sleeve: number; sleeveLeft: number; how: string; from: string | null; got: string; played: number; won: number }
export interface Pile { name: string; count: number; copies: Copy[] }
export interface Entry { name: string; count: number }
export interface SavedDeck { id: number; name: string; notes: string; modified: string; main: Entry[]; sideboard: Entry[]; problems: string[] }
export interface Player { id: number; color: number; seed: number; coins: number; worth: number; deckId: number | null; cards: Pile[]; decks: SavedDeck[]; extras?: string[] | null; duel?: Duel | null
  /** The latest set that is out, by its place in the order: 0 is Alpha. */
  released: number
  /** What the player looks like: a man (0) or a woman (1). */
  figure?: number
  /** Whoever the visitor drafts as from the menu, in no game (ui/room). */
  practice?: boolean
  /** What the parts of the game that stand on their own have to say, by their keys (the server's IWorldModule). */
  parts: Record<string, unknown>
  /** What was kept for this game with world.save, by key. */
  state?: Record<string, unknown> | null
  /** How the latest duel that is over went, as a game is opened: with whom (Actor.post, if they are one of a kind), and the card that changed hands. */
  last?: { id: number; post: string | null; won: boolean | null; card: string | null; foe: string | null } | null
}
export interface Summary { id: number; color: number; seed: number; coins: number; cards: number; worth: number; played: string }
export interface Ware { id: number; name: string; count: number; price: number; set: string; foil: boolean; wear: number; grade: string; flaw?: string | null }
/** Sleeves for a whole deck. */
export interface Sleeves { kind: number; name: string; price: number; duels: number }
export interface Shop { id: number; grade: number; kind: string; cards: Ware[]; minutesLeft: number; needs: number | null; sleeves: Sleeves[] }
/** A duel for a card out of each deck: the match, as the duel hub knows it, against whom, how many lands the player's deck had to be made up with, and which cards were too worn to be in it. */
export interface Duel { id: number; match: string; foe: string; deckName: string; yours: string; theirs: string; lands: number; land: string | null; worn?: string[] | null; copy?: number | null
  /** The set their card is from, if it is of their own. */
  theirSet?: string | null
  /** What each side begins with. */
  you?: SideView | null; them?: SideView | null }
export interface SideView { life: number; lands: number; cards: number; inPlay: string[] }
/** By what a part of the game knows whom it is with (Actor.post), where one does. */
export interface Duel { key?: string | null
  /** Whether a creature plays its second deck, with cards of later sets than its own (world/learned.ts). */
  learned?: boolean
  /** It isn't the duel that was asked for, but one with somebody else that the player was still in the middle of. */
  older?: boolean
  /** It is for no ante (Fennel's cousin): the stakes are two free lands, which nobody can win or lose. */
  fun?: boolean
  /** What the player can pay not to have to play it, if that can be done, and how often they have done so within a day. */
  payOff?: { price: number; times: number } | null
  /** How often each stake can be drawn anew, by what the player wears, and what of that is of use in this duel, by key (world/gear/goods.ts). */
  rolls?: Rolls | null; gear?: string[] | null
  /** Whom it is with, for as long as the player hasn't sat down to it: until then the ante is on the screen, also after the page was loaded anew. */
  waiting?: { deck: string; strength: number; life: number } | null }
export interface Rolls { yours: number; theirs: number }
/** What is staked now that one was drawn anew: the same as in the duel. */
export type Rolled = Pick<Duel, 'yours' | 'theirs' | 'copy' | 'theirSet' | 'rolls'>
/** How a duel went, or null if nobody won it, and the card that changed hands. */
export interface Outcome { won: boolean | null; card: string | null }
/** What a card is worth, and how rare it is, from 0 to 3. */
export interface Value { rarity: number; price: number }

export const RARITY = ['common', 'uncommon', 'rare', 'mythic'] as const
/** The basic lands, which every shop gives away. */
export const FREE = new Set(['Plains', 'Island', 'Swamp', 'Mountain', 'Forest', 'Wastes'].flatMap(x => [x, `Snow-Covered ${x}`]))
/** Whether a basic land is to be had yet, by how many sets are out: there is no snow before Ice Age, and no Wastes in any of these sets. */
export const landOut = (name: string, released: number): boolean => !name.endsWith('Wastes') && (released >= 6 || !name.startsWith('Snow-Covered'))
/** What a shop gives for a card, of what it asks. The server holds to the same (Market.Gives). */
export const gives = (price: number): number => Math.max(1, Math.floor(price / 2))

let player: Player | null = null
// Were this file changed under an open game, the new one would know no player, and the world would begin anew and be kept so.
import.meta.hot?.accept(() => location.reload())
const heard = new Set<() => void>()
function have(p: Player | null) { player = p; for (const f of heard) f() }
export const current = (): Player | null => player
export const usePlayer = (): Player | null => useSyncExternalStore(f => { heard.add(f); return () => { heard.delete(f) } }, current)

export async function ask<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  let answer: Response
  try { answer = await fetch(`/api/world/${path}`, { method, headers: body !== undefined ? { 'Content-Type': 'application/json' } : undefined, body: body !== undefined ? JSON.stringify(body) : undefined }) } catch { throw new Error(ASLEEP) }
  // No longer among the users: loaded again, the page says so.
  if (answer.status === 401 && typeof location !== 'undefined') location.reload()
  if (answer.status === 409) throw new Error(((await answer.json()) as { error: string }).error)
  // The proxy answers for a server that isn't there.
  if (!answer.ok) throw new Error(answer.status >= 500 ? ASLEEP : `The game\u2019s server said no (${answer.status}).`)
  return (answer.status === 204 ? undefined : await answer.json()) as T
}
export const ASLEEP = 'The game\u2019s server isn\u2019t answering.'

export const mine = (rest: string) => { if (!player) throw new Error('No game is open.'); return `players/${player.id}${rest}` }
// The state comes only as a game is opened, and is the same until this page changes it.
export const keep = (p: Player): Player => { const state = p.state ?? (player?.id === p.id ? player.state : null); have({ ...p, state }); return p }

/** For the parts of the game that stand on their own: asks something at an address of this player's, and takes in what the player has now, if that is the answer. */
export const theirs = { ask: <T>(path: string, method?: string, body?: unknown) => ask<T>(mine(path), method, body), have: keep }

let lately: { card: string; coins: number; copy: number | null } | null = null

/** Lets the server know whether duels on the road are to begin with lands in play, as it is set now: as a game is opened, as that is changed, and before every duel. */
async function lay(): Promise<void> {
  const want = settings.get().lands ? 2 : 0
  if (player?.state && !player.practice && (player.state.lands ?? 2) !== want) await world.save('lands', want)
}
settings.subscribe(() => void lay().catch(() => {}))

export const world = {
  players: () => ask<Summary[]>('players'),
  begin: async (color: number, seed: number, figure = 0) => keep(await ask<Player>('players', 'POST', { color, seed, figure })),
  open: async (id: number) => keep(await ask<Player>(`players/${id}`)),
  forget: (id: number) => ask<void>(`players/${id}`, 'DELETE'),
  close: () => have(null),
  /** What was found last, for whoever speaks of it. */
  get lately() { return lately },
  /** A card found: null where it had been taken before. */
  async find(rarity: number, place: string | null): Promise<{ card: string; coins: number; copy: number | null } | null> {
    const f = await ask<{ card: string | null; coins: number; copy: number | null; player: Player }>(mine('/found'), 'POST', { rarity, place })
    lately = f.card ? { card: f.card, coins: f.coins, copy: f.copy } : null
    keep(f.player)
    return lately
  },
  /** Sits down to a duel with whoever plays that deck. */
  duel: (foe: { deck: string; foe: string; strength: number; life: number; place?: string; by?: string }) => lay().then(() => ask<Duel>(mine(foe.by ?? '/duels'), 'POST', { rival: foe.deck, foe: foe.foe, strength: foe.strength, life: foe.life, place: foe.place })),
  /** Gets up from a duel, which loses it unless it is over. */
  async leave(duel: number): Promise<Outcome> {
    const { won, card, player } = await ask<Outcome & { player: Player }>(mine(`/duels/${duel}/leave`), 'POST')
    keep(player)
    return { won, card }
  },
  /** Pays to be let off a duel that hasn't begun (Duel.payOff). */
  payOff: async (duel: number) => keep(await ask<Player>(mine(`/duels/${duel}/payoff`), 'POST')),
  /** Has one of the two stakes drawn anew before the duel, theirs or the player's own. */
  reroll: (duel: number, theirs: boolean) => ask<Rolled>(mine(`/duels/${duel}/reroll`), 'POST', { theirs }),
  /** The deck was changed at the ante: the match is made anew with it. Answers with the duel as it is now. */
  refit: (duel: number) => ask<Duel>(mine(`/duels/${duel}/refit`), 'POST'),
  grant: async () => keep(await ask<Player>(mine('/coins'), 'POST')),
  shop: (id: number, grade: number) => ask<Shop>(mine(`/shops/${id}?grade=${grade}`)),
  /** Buys or sells for the price of them all: that ware, or those copies. */
  async trade(id: number, way: 'buy' | 'sell' | 'sleeves', deal: { name: string; price: number; count?: number; ware?: number; copies?: number[]; where?: string } | { kind: number }): Promise<Shop> {
    const t = await ask<{ player: Player; shop: Shop }>(mine(`/shops/${id}/${way}`), 'POST', 'kind' in deal ? deal : { count: 1, ...deal })
    keep(t.player)
    return t.shop
  },
  /** Asks one of the parts of the game that stand on their own for something: under this player's address, and what comes back. */
  ask: <T,>(path: string, body?: unknown) => ask<T>(mine(path), body === undefined ? 'GET' : 'POST', body),
  /** What the player has now, as a part of the game has answered. */
  has: (p: Player) => { keep(p) },
  /** Asks something of a part of the game that stands on its own (the server's IWorldModule), which answers with all the player has now. */
  change: async (path: string, method = 'POST', body?: unknown) => keep(await ask<Player>(mine(path), method, body)),
  /** Asks something of one of the server's modules that changes what the player has, at an address of theirs, and keeps what they have now. */
  async post<T extends { player: Player }>(path: string, body: unknown = {}): Promise<T> { const answer = await ask<T>(mine(path), 'POST', body); keep(answer.player); return answer },
  /** Brings the next set out. */
  release: async () => keep(await ask<Player>(mine('/release'), 'POST')),
  /** Keeps something for this game on the server, in place of what was under that key (a to z and dashes): it is in the player's state when the game is opened again. */
  async save(key: string, value: unknown) { await ask<void>(mine(`/state/${key}`), 'PUT', value); if (player) have({ ...player, state: { ...player.state, [key]: value } }) },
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
/** For the parts of the game that have addresses of their own: asks the server, says where the open game's things are, and keeps what it now says the player has. */
export { ask as call }

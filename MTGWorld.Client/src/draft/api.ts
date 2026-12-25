import { ask, current, type Entry, mine, type Player, world } from '../cards/world.ts'

// Packs and drafts at the game's server: MTGWorld.Server/Draft/Shapes.cs says what each thing is.

/** Rarity: 0 common, 1 uncommon, 2 rare. */
export interface PackCard { name: string; set: string; rarity: number; foil: boolean }
export interface PackOffer { set: string; name: string; released: string; price: number; cards: number; loosePrice: number; looseCards: number }
export interface SealedView { id: number; set: string; name: string; count: number }
export interface PacksView { coins: number; shelf: PackOffer[]; sealed: SealedView[] }
export interface OpenedView { set: string; name: string; cards: PackCard[]; worth: number; new: string[]; packs: PacksView; /** What the player had before these came. */ had?: Player | null }
export interface Prize { place: number; packs: number; coins: number; words: string; free: number }
export interface OfferView { set: string; name: string; fee: number; packs: string[]; prizes: Prize[]; lent: { fee: number; keep: number; prizes: Prize[] } }
export interface DrafterView { seat: number; name: string; you: boolean; habit: string | null; picks: number; mood: number }
export interface PairingView { a: number; b: number; nameA: string; nameB: string; winsA: number; winsB: number; winner: number | null; how: string | null; for: string }
export interface StandingView { seat: number; name: string; you: boolean; won: number; lost: number; best: number; worst: number }
export interface DraftView {
  id: number; phase: 'picking' | 'building' | 'playing' | 'over'; town: string; set: string; name: string; games: number; packs: string[]
  round: number; pick: number; left: boolean; pack: PackCard[]; pool: PackCard[]; table: DrafterView[]
  deck: Entry[] | null; rounds: { number: number; tables: PairingView[] }[]; standings: StandingView[]
  foe: string | null; match: string | null; canPlay: boolean; othersPlaying: boolean; place: number | null; prize: Prize | null; coins: number
  lent: boolean; keep: { count: number; free: number; worth: number[] } | null
}
/** The part of the player that is about these (Player.parts.drafts). */
export interface DraftsPart { sealed: number; phase: DraftView['phase'] | null; set: string | null; town: string | null; match: boolean; choosing: boolean }
export const draftsPart = (): DraftsPart | null => (current()?.parts?.drafts as DraftsPart | undefined) ?? null

/** Asks for something that changes what the player has, and then for what they have. */
async function changing<T>(path: string, body: unknown = {}): Promise<T> {
  const answer = await ask<T>(mine(path), 'POST', body)
  await world.open(current()!.id)
  return answer
}

const opening = async (path: string, body?: unknown): Promise<OpenedView> => { const had = current(); return { ...(await changing<OpenedView>(path, body)), had } }

export const hall = {
  packs: () => ask<PacksView>(mine('/packs')),
  buy: (set: string, price: number) => changing<PacksView>('/packs/buy', { set, price }),
  loose: (set: string, price: number) => opening('/packs/loose', { set, price }),
  open: (pack: number) => opening(`/packs/${pack}/open`),
  offers: () => ask<OfferView[]>(mine('/draft/offers')),
  current: async () => (await ask<DraftView | undefined>(mine('/draft'))) ?? null,
  signUp: (town: string, set: string, games: number, lent: boolean) => changing<DraftView>('/draft', { town, set, games, lent }),
  /** Only the last pick changes what the player has. */
  pick: (v: DraftView, name: string) => { const body = { round: v.round, pick: v.pick, name }; return v.round === 3 && v.pack.length === 1 ? changing<DraftView>('/draft/pick', body) : ask<DraftView>(mine('/draft/pick'), 'POST', body) },
  suggest: async () => (await ask<{ main: Entry[] }>(mine('/draft/suggest'))).main,
  deck: (main: Entry[]) => changing<DraftView>('/draft/deck', { main }),
  play: () => ask<DraftView>(mine('/draft/match'), 'POST', {}),
  getUp: () => changing<DraftView>('/draft/match/leave'),
  keep: (cards: number[]) => changing<DraftView>('/draft/keep', { cards }),
  async leave() { await changing<void>('/draft/leave'); return hall.current() },
}

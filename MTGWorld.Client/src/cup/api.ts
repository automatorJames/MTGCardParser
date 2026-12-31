import { ask, current, type Entry, mine, type Player, world } from '../cards/world.ts'
import type { DraftView, Prize } from '../draft/api.ts'
import { introduce } from '../draft/cast.ts'
import type { Sim } from '../world/sim.ts'
import { soulsIn } from '../world/talk/who.ts'

// The shops' tournaments and ready made decks at the game's server: MTGWorld.Server/Cup/Cups.cs and Precons.cs say what each thing is.

/** Which town's sign or shelf it is, and on what day: with this both screens are opened. */
export interface At { town: string; id: number; day: number }
export interface Entered extends At { grade: number; locals: { name: string; region: number; variant: number }[] }
export interface CupSeat { seat: number; name: string; you: boolean; habit: string | null; region: number; variant: number; deck: string | null }
export interface CupOffer { released: number; format: string; set: string; setName: string; fee: number; prizes: Prize[]; keepsakes: number; field: CupSeat[]; entered: boolean; busy: boolean }
/** What a tournament and a draft have in common is called the same in both. */
export interface CupView extends Pick<DraftView, 'id' | 'town' | 'set' | 'name' | 'games' | 'rounds' | 'standings' | 'foe' | 'match' | 'canPlay' | 'othersPlaying' | 'place' | 'prize' | 'coins'> {
  phase: 'playing' | 'over'; townId: number; released: number; format: string; table: CupSeat[]; deckName: string; main: Entry[]; side: Entry[]; keepsakes: string[] | null; chosen: string | null
}
/** The part of the player that is about these (Player.parts.cup). */
export interface CupPart { phase: CupView['phase']; town: string; match: boolean; choosing: boolean }
export const cupPart = (): CupPart | null => (current()?.parts?.cup as CupPart | undefined) ?? null

export interface Precon { name: string; kind: 'theme' | 'tuned'; word: string; colors: string; set: string; price: number; /** What its cards cost one by one. */ alone: number; until: string | null; main: Entry[]; side: Entry[]; had: boolean }
export interface PreconShelf { coins: number; decks: Precon[] }
export interface FormatChange { came: { code: string; name: string }[]; left: { code: string; name: string }[]; banned: string[]; restricted: string[]; gone: string[]; back: string[] }

/** The same from what a shop says of itself (about, world/shops/uses.ts), which has the town's number as its own. */
export const placed = (sim: Sim, w: At | { shop: number; day: number }): At => { const id = 'id' in w ? w.id : w.shop; return { id, day: w.day, town: sim.world.sites.find(s => s.id === id)?.name ?? 'the shop' } }
/** Those who have to stay where they are. */
const BUSY = new Set(['Innkeeper', 'Shopkeeper', 'Marshal', 'Auctioneer'])
/** How good the shop is, and who of the town would come: grown people without a counter to stand behind. */
export const entered = (sim: Sim, at: At): Entered => ({
  ...at, grade: sim.shops.get(at.id) ?? 0,
  locals: soulsIn(sim.world, at.id).filter(s => s.look === 'villager' && !s.child && !BUSY.has(s.trade)).slice(0, 12).map(s => ({ name: s.name, region: s.town.region, variant: s.variant })),
})

/** Whoever isn't known everywhere has their looks from their town. */
const met = <T extends CupView | CupOffer | null>(v: T): T => { if (v) introduce(('table' in v ? v.table : v.field).filter(x => !x.you && !x.habit)); return v }
/** Asks for something that changes what the player has, and then for what they have. */
async function changing<T>(path: string, body: unknown = {}): Promise<T> {
  const answer = await ask<T>(mine(path), 'POST', body)
  await world.open(current()!.id)
  return answer
}

export const cup = {
  offer: async (at: Entered) => met(await ask<CupOffer>(mine('/cup/offer'), 'POST', at)),
  current: async () => met((await ask<CupView | undefined>(mine('/cup'))) ?? null),
  signUp: async (at: Entered, deck: number) => met(await changing<CupView>('/cup', { ...at, deck })),
  play: async () => met(await ask<CupView>(mine('/cup/match'), 'POST', {})),
  getUp: async () => met(await changing<CupView>('/cup/match/leave')),
  choose: async (name: string) => met(await changing<CupView>('/cup/keepsake', { name })),
  async leave() { await changing<void>('/cup/leave'); return null },
}

export const precons = {
  shelf: ({ id, day, grade }: Entered) => ask<PreconShelf>(mine(`/precons?town=${id}&day=${day}&grade=${grade}`)),
  buy: ({ town, id, day, grade }: Entered, { name, price }: Precon) => world.post<{ player: Player; shelf: PreconShelf; deck: number; name: string }>('/precons', { name, price, town: id, day, grade, where: town }),
}

export const changeOf = async (released: number, since: number) => (await ask<FormatChange | undefined>(`formats/${released}/change?since=${since}`)) ?? null

import { ask, keep, mine, type Player, type Sleeves, type Ware } from '../../cards/world.ts'
import type { When } from '../../world/shops/uses.ts'
import type { Missing, Sign, Talk } from '../../world/trade/words.ts'

// The stores of the lands as the server tells of them (MTGWorld.Server/Shops), and what can be done there.

export interface Lot { name: string; set: string; foil: boolean; worth: number; bid: number; next: number; /** Who of the four has bid most, -1 for the player. */ leader: number | null; won: boolean | null }
/** Wear and flaw are of the very copy that is on the tray, for whoever looks closely. */
export interface Doubt { id: number; name: string; set: string; price: number; wear: number; flaw: string | null }
export interface Thrown { prize: string; stake: number; yours: number[] }
export interface Store {
  id: number; grade: number; land: number; kind: string; percent: number; taste: string; cards: Ware[]
  /** What is given for each copy, by its id (at the treehouses, what it counts for), and for each of four alike. */
  gives: Record<number, number>; fours: Record<number, number>
  minutesLeft: number; needs: number | null; sleeves: Sleeves[]; lots: Lot[]; tray: Doubt[]
  dice: { prizes: { key: string; name: string; stake: number }[]; now: Thrown | null } | null
  slip: number; mystery: number
  /** Which prices stand out, by the ware and by the player's copy; the card the keeper is missing; the one in the cabinet, with a price if it is for sale; and what there is to tell. */
  signs: { wares: Record<number, Sign>; copies: Record<number, Sign> }; missing: Missing | null
  glass: { name: string; set: string; foil: boolean; price: number | null; sold: boolean } | null
  talk: Talk
}
export interface Won { name: string; set: string; foil: boolean; copy: number }
export interface Answer {
  player: Player; store: Store
  said?: { who: number; bid: number }[] | null; cards?: Won[] | null; yours?: number[] | null; theirs?: number[] | null; won?: boolean | null
  score?: number | null; fake?: boolean | null; coins?: number | null; odd?: string | null
}
export type Deed = 'buy' | 'sell' | 'swap' | 'sleeves' | 'bid' | 'tray' | 'dice' | 'grade' | 'mystery' | 'missing' | 'cabinet'

export const enter = (at: When & { shop: number; grade: number; land: number }): Promise<Store> => ask<Store>(mine(`/stores/${at.shop}?grade=${at.grade}&land=${at.land}&day=${at.day}${at.near.map(t => `&near=${t.id}`).join('')}`))
export async function act(id: number, deed: Deed, what: object): Promise<Answer> {
  const a = await ask<Answer>(mine(`/stores/${id}/${deed}`), 'POST', what)
  keep(a.player)
  return a
}
/** The grades the machine has given, by copy. */
export const slips = (p: Player | null): Record<number, number> => (p?.parts.stores as { slips: Record<number, number> } | undefined)?.slips ?? {}

import { ask, keep, mine, type Player, type Sleeves, type Ware } from '../../cards/world.ts'

// The stores of the lands as the server tells of them (MTGWorld.Server/Shops), and what can be done there.

export interface Lot { name: string; set: string; foil: boolean; worth: number; bid: number; next: number; /** Who of the four has bid most, -1 for the player. */ leader: number | null; won: boolean | null }
export interface Doubt { id: number; name: string; set: string; price: number }
export interface Thrown { prize: string; stake: number; yours: number[] }
export interface Store {
  id: number; grade: number; land: number; kind: string; percent: number; taste: string; cards: Ware[]
  /** What is given for each copy, by its id (at the treehouses, what it counts for), and for each of four alike. */
  gives: Record<number, number>; fours: Record<number, number>
  minutesLeft: number; needs: number | null; sleeves: Sleeves[]; lots: Lot[]; tray: Doubt[]
  dice: { prizes: { key: string; name: string; stake: number }[]; now: Thrown | null } | null
  slip: number; mystery: number
}
export interface Won { name: string; set: string; foil: boolean; copy: number }
export interface Answer {
  player: Player; store: Store
  said?: { who: number; bid: number }[] | null; cards?: Won[] | null; yours?: number[] | null; theirs?: number[] | null; won?: boolean | null
  score?: number | null; fake?: boolean | null; coins?: number | null; odd?: string | null
}
export type Deed = 'buy' | 'sell' | 'swap' | 'sleeves' | 'bid' | 'tray' | 'dice' | 'grade' | 'mystery'

export const enter = (id: number, grade: number, land: number): Promise<Store> => ask<Store>(mine(`/stores/${id}?grade=${grade}&land=${land}`))
export async function act(id: number, deed: Deed, what: object): Promise<Answer> {
  const a = await ask<Answer>(mine(`/stores/${id}/${deed}`), 'POST', what)
  keep(a.player)
  return a
}
/** The grades the machine has given, by copy. */
export const slips = (p: Player | null): Record<number, number> => (p?.parts.stores as { slips: Record<number, number> } | undefined)?.slips ?? {}

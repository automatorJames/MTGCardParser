import { current, type Player, usePlayer, world } from '../../cards/world.ts'
import type { OwnPart, OwnRate, OwnShop } from '../../world/ownshop/types.ts'

// What the player's shop asks of the server (MTGWorld.Server/OwnShop).

export const ownPart = (p: Player | null): OwnPart | null => (p?.parts?.ownshop as OwnPart | undefined) ?? null
export const useOwn = (): OwnPart | null => ownPart(usePlayer())
export const ownShopNow = (): OwnShop | null => ownPart(current())?.shop ?? null
/** said is how it went, and coins for how many it was settled, if it was. */
interface Said { player: Player; said: string; coins: number | null; card: string | null }

const post = (what: string, body?: unknown) => world.post<Said>(`/ownshop/${what}`, body)
export const own = {
  open: (town: number, townName: string, land: number, name: string, day: number) => post('open', { town, townName, land, name, day }),
  enter: (day: number) => post('enter', { day }),
  /** What each copy goes for in the shop's town, by its id. */
  rates: () => world.ask<Record<number, OwnRate>>('/ownshop/rates'),
  read: () => post('read'),
  lay: (cards: { copy: number; price: number; label?: number }[]) => post('lay', { cards }),
  take: (copies: number[]) => post('take', { copies }),
  till: () => post('till'),
  furnish: (what: Pick<OwnShop, 'name' | 'emblem' | 'paint' | 'paper' | 'mat' | 'trophies'>) => post('furnish', what),
  fit: (what: string) => post('fit', { what }),
  next: () => post('next'),
  say: (move: 'take' | 'firm' | 'half' | 'pack' | 'no') => post('say', { move }),
}

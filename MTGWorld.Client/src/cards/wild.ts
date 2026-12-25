import { loadPool } from '@duel/decks/pool'
import { NOTHING, type Wild } from '../world/wild/told.ts'
import { pixels } from './PixelCard.tsx'
import { type Player, world } from './world.ts'

// What the page has from the game's server about the surprises on the road, and asks of it (MTGWorld.Server/Wild).

export const wildOf = (player: Player | null): Wild => (player?.parts?.wild as Wild | undefined) ?? NOTHING

/** What was dug up, sung for or brought: a card, or coins, or neither. */
export interface Wonder { card: string | null; coins: number; copy: number | null; player: Player }
const got = async (path: string, body: unknown = {}): Promise<Wonder> => { const w = await world.ask<Wonder>(`/wild/${path}`, body); world.has(w.player); return w }
export const dig = (scrap: number) => got(`dig/${scrap}`)
export const sung = (ring: number) => got(`stones/${ring}`)
export const pet = (cat: { key: string; name: string; coat: number; place: string }) => got('pet', cat)
export const decline = async (dare: number) => { world.has(await world.ask<Player>(`/wild/dare/${dare}/no`, {})) }

const pictures = new Map<string, HTMLImageElement>()
/** A card's painting, in pixels, for what is drawn by hand: not there yet the first time it is asked for. */
export function picture(card: string): HTMLImageElement | null {
  const known = pictures.get(card)
  if (known) return known.complete && known.naturalWidth > 0 ? known : null
  const img = new Image()
  pictures.set(card, img)
  loadPool().then(pool => { const art = pool.byName.get(card)?.art; if (art) img.src = `/assets/${pixels(art)}` }, () => pictures.delete(card))
  return null
}

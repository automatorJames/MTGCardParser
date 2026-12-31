import type { Album } from '../../books/album.ts'
import type { Guide } from '../../books/creatures.ts'
import { ask, keep, mine, type Player } from '../../cards/world.ts'

/** A prize handed over: which copy of which card came with it, if one did. */
export interface Handed { key: string; coins: number; packs: number; set: string; card: string | null; copy: number | null }

export const loadAlbum = () => ask<Album>(mine('/books/album'))
export const loadGuide = () => ask<Guide>(mine('/books/guide'))
export async function fetchPrize(key: string): Promise<Handed> {
  const { player, ...handed } = await ask<Handed & { player: Player }>(mine('/books/prize'), 'POST', { key })
  keep(player)
  return handed
}
/** Presses copies of a card into a foil, and says which. (Not while there are none: album.press is 0.) */
export async function press(name: string, set: string): Promise<number> { const { player, copy } = await ask<{ copy: number; player: Player }>(mine('/books/press'), 'POST', { name, set }); keep(player); return copy }
/** Pins the one card that is wished for, or takes the pin out. */
export const wish = async (what: { name: string; set: string } | null, day: number) => { keep(await ask<Player>(mine('/wish'), 'POST', { name: what?.name ?? null, set: what?.set ?? null, day })) }
/** The keys of the prizes the player has had. */
export const prizesHad = (player: Player | null): string[] => (player?.parts?.books as { prizes: string[] } | undefined)?.prizes ?? []

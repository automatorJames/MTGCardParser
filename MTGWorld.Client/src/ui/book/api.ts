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
/** The keys of the prizes the player has had. */
export const prizesHad = (player: Player | null): string[] => (player?.parts?.books as { prizes: string[] } | undefined)?.prizes ?? []

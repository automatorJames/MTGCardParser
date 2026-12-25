import type { CatIs } from '../../world/wild/cats.ts'
import { dig, pet, sung } from '../../cards/wild.ts'
import { current } from '../../cards/world.ts'
import type { Ask } from './index.ts'

export const WILD: Record<string, Ask> = {
  /** Has what a torn map led to. */
  async dig(scrap, { found }) { const { card, coins } = await dig(scrap as number); if (card) found(card, coins) },
  /** A ring of stones has been answered. */
  async stones(ring, { found, say }) { const { card, coins } = await sung(ring as number); if (card) found(card, coins, 'You played the stones\u2019 tune right. There was a card under the flat one!'); else say('You played the tune right, but you have had what was under these stones already.') },
  /** A card is the player's again, or one that was wished for has come. */
  async returned(with_, { found }) { const { card, line } = with_ as { card: string; line: string }; found(card, 0, line) },
  /** A cat has been petted. In a world without its server that is all there is to it. */
  async pet(cat, { found, say }) {
    if (!current()) return
    const { card, coins } = await pet(cat as CatIs)
    if (card) found(card, coins); else if (coins) say(`${(cat as CatIs).name} was lying on ${coins} coins. They are for you.`)
  },
}

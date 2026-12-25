import { current } from '../../cards/world.ts'
import { own, ownShopNow } from '../ownshop/api.ts'
import type { Ask } from './index.ts'

export const OWN_SHOP: Record<string, Ask> = {
  /** The player comes into their shop: what happened meanwhile? */
  async 'ownshop-enter'(_, { game, open }) {
    if (!current()) return
    await own.enter(game.sim.day)
    if (ownShopNow()?.news.length) open('ownnews')
  },
  /** They stand behind the counter: does anybody come? */
  async 'ownshop-next'() { if (current()) await own.next() },
}

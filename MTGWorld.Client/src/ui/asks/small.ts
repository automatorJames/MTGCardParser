import { served, small } from '../../cards/small.ts'
import { fishingOn } from '../../world/systems/fishing.ts'
import type { Ask } from './index.ts'

/** What the small things have to ask of the game's server. */
export const SMALL_ASKS: Record<string, Ask> = {
  /** One of the eighteen sights has been walked to. */
  async sight(which, { say, found }) {
    if (!served()) return
    const c = await small.sight(which as number)
    if (!c.first) return
    say(c.card ? `All eighteen sights! The Society of Eighteen Sights sends ${c.coins} coins, and its only member shakes your hand.` : `${c.seen} of the eighteen sights. There were ${c.coins} coins behind it.`)
    if (c.card) found(c.card, 0)
  },
  /** Something is on the hook: what? */
  async fish(_, { game, found }) {
    if (!served()) return fishingOn(game.sim).land(game.sim, { kind: 'fish', name: 'A Small Fish', says: 'It has the look of somebody who has left the stove on.', inches: 5, record: false, coins: 0, card: null })
    const c = await small.fish()
    fishingOn(game.sim).land(game.sim, c)
    if (c.card) found(c.card, 0)
  },
}

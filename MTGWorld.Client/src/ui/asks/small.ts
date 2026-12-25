import { served, small } from '../../cards/small.ts'
import { fishingOn } from '../../world/systems/fishing.ts'
import type { Ask } from './index.ts'

/** What the small things have to ask of the game's server. */
export const SMALL_ASKS: Record<string, Ask> = {
  /** Something is on the hook: what? */
  async fish(_, { game, found }) {
    if (!served()) return fishingOn(game.sim).land(game.sim, { kind: 'fish', name: 'A Small Fish', says: 'It has the look of somebody who has left the stove on.', inches: 5, record: false, coins: 0, card: null })
    const c = await small.fish()
    fishingOn(game.sim).land(game.sim, c)
    if (c.card) found(c.card, 0)
  },
}

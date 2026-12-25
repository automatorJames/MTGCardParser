import { current, keep, mine, type Player, ask } from '../../cards/world.ts'
import { hatsOn } from '../../world/systems/hats.ts'
import type { Ask } from './index.ts'

/** What the sundial does to whoever hurries it: a beard, which goes with the hats, and is on already. */
export const beard: Ask = async (_, { game, say }) => {
  if (current()) keep(await ask<Player>(mine('/hats/grown'), 'POST'))
  hatsOn(game.sim).wear(game.sim, 'beard')
  say('You have grown a long beard! Eleven years of it, at a guess. To take it off, press Mirror at the top of the screen.')
}

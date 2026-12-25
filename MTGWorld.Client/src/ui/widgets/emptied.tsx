import { memo, useEffect } from 'react'
import type { Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { nooksOn } from '../../world/systems/nooks.ts'
import type { Widget } from './index.ts'

/** Tells the world which hiding places the game's server knows to be empty, should the page have been closed before it had remembered that itself. */
const Emptied = memo(function Emptied({ game, player }: { game: Game; player: Player | null }) {
  const taken = (player?.parts?.caches as { taken: string[] } | undefined)?.taken.join()
  useEffect(() => { if (taken) for (const id of taken.split(',')) nooksOn(game.sim).taken.add(id) }, [game, taken])
  return null
})
export const emptied: Widget = { name: 'emptied', component: ({ game, player }) => <Emptied game={game} player={player} /> }

import { memo, useEffect, useRef } from 'react'
import { wildOf } from '../../cards/wild.ts'
import type { Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { tell } from '../../world/wild/told.ts'
import type { Widget } from './index.ts'

/** Tells the world what the game's server says there is on the road, and says so when there is news. */
const Road = memo(function Road({ game, player }: { game: Game; player: Player | null }) {
  const wild = wildOf(player), known = useRef<typeof wild | null>(null)
  useEffect(() => {
    tell(game.sim, wild)
    const was = known.current
    known.current = wild
    if (!was || !player) return
    if (wild.scraps.some(x => !was.scraps.some(y => y.id === x.id))) game.onSay('A torn bit of card, and somebody has drawn a map on the back of it.')
    const back = was.away.filter(x => !wild.away.some(y => y.id === x.id)), cards = back.flatMap(x => x.cards)
    if (cards.length) game.onSay(cards.length === 1 ? `Your ${cards[0].name}, back where it belongs.` : `Yours again: ${cards.map(c => c.name).join(', ')}.`)
  }, [game, player, wild])
  // It waits until one has seen what one has won, and chosen where there is something to choose.
  const { dare } = wild, choosing = (player?.parts?.pay as { picks?: unknown[] } | undefined)?.picks?.length, asked = choosing ? undefined : dare?.id
  useEffect(() => { if (asked === undefined) return; const t = setTimeout(() => game.sim.wants.push({ kind: 'open', screen: 'dare' }), 2600); return () => clearTimeout(t) }, [game, asked])
  return null
})

export const wild: Widget = { name: 'wild', component: ({ game, player }) => <Road game={game} player={player} /> }

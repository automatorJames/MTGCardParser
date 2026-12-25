import { memo, useEffect, useRef } from 'react'
import { wildOf } from '../../cards/wild.ts'
import type { Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { namesOf, tell } from '../../world/wild/told.ts'
import { Edge } from '../Edge.tsx'
import type { Widget } from './index.ts'

/** Tells the world what the game's server says there is on the road, and says so when there is news. */
const Road = memo(function Road({ game, player }: { game: Game; player: Player | null }) {
  const wild = wildOf(player), known = useRef<typeof wild | null>(null)
  useEffect(() => {
    tell(game.sim, wild)
    const was = known.current
    known.current = wild
    if (!was || !player) return
    if (wild.scraps.some(x => !was.scraps.some(y => y.id === x.id))) game.onSay('A torn bit of card, and somebody has drawn a map on the back of it. It\u2019s under Torn map, up there.')
    const back = was.away.filter(x => !wild.away.some(y => y.id === x.id)), cards = back.flatMap(x => x.cards)
    if (cards.length) game.onSay(cards.length === 1 ? `Your ${cards[0].name}, back where it belongs.` : `Yours again: ${namesOf(cards)}.`)
  }, [game, player, wild])
  // It asks from the edge of the screen, and stays there until it has its answer: nothing opens over the world by itself.
  const { dare } = wild
  return dare ? <Edge side="right"><div className="wild-dare news" role="status"><p><b>{dare.foe}</b> wants to duel you again, double or nothing: your new {dare.card} against its {dare.theirs}.</p><button className="go" onClick={() => { if (!game.sim.encounter) game.sim.wants.push({ kind: 'open', screen: 'dare' }) }}>Look at the offer</button></div></Edge> : null
})

export const wild: Widget = { name: 'wild', component: ({ game, player }) => <Road game={game} player={player} /> }

import { memo, useEffect, useRef } from 'react'
import { wildOf } from '../../cards/wild.ts'
import { current, type Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { tell } from '../../world/wild/told.ts'
import { payOf, putOff, undecided } from '../bounties/api.ts'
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
    if (cards.length) game.onSay(cards.length === 1 ? `Your ${cards[0].name}, back where it belongs.` : `Yours again: ${cards.map(c => c.name).join(', ')}.`)
  }, [game, player, wild])
  const id = player?.id
  useEffect(() => { for (const p of payOf(current())?.picks ?? []) putOff.add(p.id) }, [id])
  // It waits until one has seen what one has won, and has chosen where there is something to choose, or put that off.
  const asked = wild.dare?.id
  useEffect(() => {
    if (asked === undefined) return
    let left = 4
    const t = setInterval(() => { if (undecided()) left = 4; else if (!--left) { clearInterval(t); game.sim.wants.push({ kind: 'open', screen: 'dare' }) } }, 650)
    return () => clearInterval(t)
  }, [game, asked])
  return null
})

export const wild: Widget = { name: 'wild', component: ({ game, player }) => <Road game={game} player={player} /> }

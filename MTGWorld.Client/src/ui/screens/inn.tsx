import { useEffect, useRef, useState } from 'react'
import { useEscape } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { type Player, ask, keep, mine, usePlayer } from '../../cards/world.ts'
import { overCounter } from '../../world/systems/voices.ts'
import { ROOM_COSTS, type Room } from '../../world/rooms/inn.ts'
import { slept as restAtInn } from '../../world/robbers/inn.ts'
import { Keeper } from '../shop/Keeper.tsx'
import type { Screen, ScreenProps } from './screen.ts'

/** A room for the night: five coins, or the hay for nothing. The night passes in the dark, and it is morning. */
function Inn({ with: at, onClose, open, game }: ScreenProps) {
  const { town, inn: name, region, look, keeper } = at as Room, player = usePlayer(), poor = !!player && player.coins < ROOM_COSTS
  const [says, setSays] = useState(''), [dark, setDark] = useState(false)
  // Once only, as whatever is said has been said.
  const begun = useRef(false)
  useEffect(() => { if (!begun.current) { begun.current = true; setSays(overCounter(game.sim, 'inn')) } }, [game])
  useEscape(() => { if (!dark) onClose() })
  const sleep = async () => {
    setDark(true)
    try {
      const [slept] = await Promise.all([player ? ask<{ player: Player; hay: boolean }>(mine('/inn'), 'POST', { where: `${name}, ${town}` }) : null, new Promise(f => setTimeout(f, 1700))])
      if (slept) keep(slept.player)
      restAtInn(game.sim)
      // Out of the dark straight into the morning.
      open('morning', { how: slept?.hay ? 'stable' : 'slept', town, coins: slept && !slept.hay ? ROOM_COSTS : 0, dark: true })
    } catch (e) { setDark(false); setSays((e as Error).message) }
  }
  if (dark) return <div className="nighttime" aria-live="polite">Z z z</div>
  return (
    <div className={`sheet store stall inn land-${region}`} role="dialog" aria-label={name}>
      <header><h2>{name}</h2><span className="quiet">{town}</span><span className="grow" />{player ? <Coins n={player.coins} /> : null}<button className="close" onClick={onClose}>Walk away</button></header>
      <div className="stall-body">
        <Keeper look={look} land={region} name={keeper} says={says} />
        <div className="calls">
          <p>{poor ? 'You can\u2019t pay for a bed. You can sleep in the hay for nothing.' : 'Sleep here, and it is morning at once. No robbers, no walking in the dark.'}</p>
          <div className="moves">
            <button className="go" onClick={sleep}>{poor ? 'Sleep in the hay' : <>Sleep till morning for <Coins n={ROOM_COSTS} /></>}</button>
            <button onClick={() => setSays(overCounter(game.sim, 'inn'))}>Talk</button>
          </div>
        </div>
      </div>
    </div>
  )
}

export const inn: Screen = { name: 'inn', show: () => true, component: Inn }

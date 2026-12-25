import { useState } from 'react'
import { useEscape } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { type Player, ask, keep, mine, usePlayer } from '../../cards/world.ts'
import { HOST_SAYS, ROOM_COSTS, type Room, sleepTillMorning } from '../../world/rooms/inn.ts'
import { Keeper } from '../shop/Keeper.tsx'
import type { Screen, ScreenProps } from './screen.ts'

const WOKE = ['You wake to the smell of breakfast, and somebody singing at it.', 'You slept like a tapped land.', 'Morning. The cat is on your feet, and has been for hours.', 'You dreamed of a perfect opening hand. It\u2019s gone now.']
const HAY = ['You wake with straw in your sleeves. All of your sleeves.', 'The hay was warm. The goat was warmer.']
const any = (of: string[]) => of[Math.floor(Math.random() * of.length)]

/** A room for the night: five coins, or the hay for nothing. The night passes in the dark, and it is morning. */
function Inn({ with: at, onClose, say, game }: ScreenProps) {
  const { town, inn: name, region, look, keeper } = at as Room, player = usePlayer(), poor = !!player && player.coins < ROOM_COSTS
  const [says, setSays] = useState(() => any(HOST_SAYS)), [dark, setDark] = useState(false)
  useEscape(() => { if (!dark) onClose() })
  const sleep = async () => {
    setDark(true)
    try {
      const [slept] = await Promise.all([player ? ask<{ player: Player; hay: boolean }>(mine('/inn'), 'POST', { where: `${name}, ${town}` }) : null, new Promise(f => setTimeout(f, 1700))])
      if (slept) keep(slept.player)
      sleepTillMorning(game.sim)
      onClose(); say(any(slept?.hay ? HAY : WOKE))
    } catch (e) { setDark(false); setSays((e as Error).message) }
  }
  return (
    <div className={`sheet store stall inn land-${region}`} role="dialog" aria-label={name}>
      <header><h2>{name}</h2><span className="quiet">{town}</span><span className="grow" />{player ? <Coins n={player.coins} /> : null}<button className="close" disabled={dark} onClick={onClose}>Walk away</button></header>
      <div className="stall-body">
        <Keeper look={look} land={region} name={keeper} says={says} />
        <div className="calls">
          <p>{poor ? 'A room is more than you have. There is always the hay.' : 'A bed, a bowl of soup, and nobody to wake you before the sun does.'}</p>
          <div className="moves">
            <button className="go" disabled={dark} onClick={sleep}>{poor ? 'Sleep in the hay' : <>Sleep till morning for <Coins n={ROOM_COSTS} /></>}</button>
            <button disabled={dark} onClick={() => setSays(s => any(HOST_SAYS.filter(o => o !== s)))}>Talk</button>
          </div>
        </div>
      </div>
      {dark ? <div className="asleep" aria-live="polite">Z z z</div> : null}
    </div>
  )
}

export const inn: Screen = { name: 'inn', show: () => true, component: Inn }

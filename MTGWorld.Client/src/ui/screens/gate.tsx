import { useState } from 'react'
import { useEscape } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { type Player, ask, keep, mine, usePlayer } from '../../cards/world.ts'
import { type AtGate, watchOf } from '../../world/robbers/gates.ts'
import { slept } from '../../world/robbers/inn.ts'
import { Keeper } from '../shop/Keeper.tsx'
import type { Screen, ScreenProps } from './screen.ts'
import './night.css'

/** What is said to whoever comes after dark, by those who take nothing for it and those who do. */
const FREE = ['Quick, in with you, before one of them sees the light!', 'Out there at this hour? Come in, come in.', 'We let anyone in at night. Nobody should be out there.']
const TOLL = ['Who goes there? Oh, only you. We open for anyone at night, but it costs a little.', 'I have to undo four bolts to let you in, and four more after you. That\u2019s what the coins are for.', 'You can come in. The town takes a little for it after dark, for the lamp oil.']
const EXPLAINS = 'Nobody walks the streets at night, so you\u2019ll sit by the stove in the watchhouse until it\u2019s light. You needn\u2019t take a bed at the inn. I\u2019ll wake you at seven.'

/** At the gate of a town after dark. Going in takes the rest of the night, and one comes out into the streets in the morning. */
function Gate({ with: at, onClose, open, game }: ScreenProps) {
  const { town, toll } = at as AtGate, player = usePlayer(), who = watchOf(town), poor = !!player && player.coins < toll
  const [says, setSays] = useState(() => { const lines = toll ? TOLL : FREE; return `${lines[(town.id + game.sim.day) % lines.length]} ${EXPLAINS}` }), [dark, setDark] = useState(false)
  useEscape(() => { if (!dark) onClose() })
  const enter = async () => {
    setDark(true)
    try {
      const [let_] = await Promise.all([player ? ask<{ player: Player }>(mine('/gate'), 'POST', { where: town.name, toll: toll > 0 }) : null, new Promise(f => setTimeout(f, 1700))])
      if (let_) keep(let_.player)
      game.sim.enterTown(town)
      slept(game.sim)
      open('morning', { how: 'gate', town: town.name, coins: player ? toll : 0, dark: true })
    } catch (e) { setDark(false); setSays((e as Error).message) }
  }
  if (dark) return <div className="nighttime" aria-live="polite">Z z z</div>
  return (
    <div className={`sheet store stall inn land-${town.region}`} role="dialog" aria-label={`The gate of ${town.name}`}>
      <header><h2>The gate of {town.name}</h2><span className="quiet">After dark</span><span className="grow" />{player ? <Coins n={player.coins} /> : null}<button className="close" onClick={onClose}>Stay outside</button></header>
      <div className="stall-body">
        <Keeper look={who.look} land={town.region} name={who.name} says={says} />
        <div className="calls">
          <p>{poor ? 'You can\u2019t pay that. You will have to try another town, or stay out until morning.' : 'Once you are in, the night is over, and it is morning in the town.'}</p>
          <div className="moves"><button className="go" autoFocus disabled={poor} onClick={enter}>{toll ? <>Go in for <Coins n={toll} /></> : 'Go in'}</button></div>
        </div>
      </div>
    </div>
  )
}

export const gate: Screen = { name: 'gate', show: () => true, component: Gate }

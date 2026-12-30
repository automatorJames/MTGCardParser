import { useEffect, useRef } from 'react'
import { ask, keep, mine, type Player, usePlayer } from '../../cards/world.ts'
import { slept } from '../../world/robbers/inn.ts'
import type { Screen, ScreenProps } from './screen.ts'
import './night.css'

/** The player's own bed, in the house of their parents: it costs nothing, and one is up again in the morning. The shops are told of the night, as at an inn. */
function OwnBed({ game, open, say, onClose }: ScreenProps) {
  const player = usePlayer(), begun = useRef(false)
  useEffect(() => {
    if (begun.current) return
    begun.current = true
    void Promise.all([player ? ask<{ player: Player }>(mine('/gate'), 'POST', { where: 'Home', toll: false }) : null, new Promise(f => setTimeout(f, 1700))]).then(([night]) => {
      if (night) keep(night.player)
      slept(game.sim)
      open('morning', { how: 'home', town: 'your parents\u2019 house', coins: 0, dark: true })
    }, e => { say((e as Error).message); onClose() })
  }, []) // eslint-disable-line react-hooks/exhaustive-deps
  return <div className="nighttime" aria-live="polite">Z z z</div>
}
export const ownBed: Screen = { name: 'ownbed', show: () => true, ownEscape: true, component: OwnBed }

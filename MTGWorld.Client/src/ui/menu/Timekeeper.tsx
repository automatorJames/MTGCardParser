import { memo, useEffect, useRef } from 'react'
import { current } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import type { Widget } from '../widgets/index.ts'
import { note } from './api.ts'

/** Seconds between two notes, and after how many without a hand on the mouse nobody is taken to be playing. */
const EVERY = 30, AWAY = 120

/** Where the player is, as one would say it: the room and its town, the town, or the land. */
export function placeOf({ sim }: Game): string {
  const { area, town } = sim
  if (area.kind === 'world') {
    const near = area.sites.filter(s => s.kind === 'town').map(s => ({ s, d: Math.hypot(s.x - sim.player.x, s.y - sim.player.y) })).sort((a, b) => a.d - b.d)[0]
    return near && near.d < 22 ? `Near ${near.s.name}` : sim.placeName.replace(/^The /, 'the ').replace(/^(?=[A-Z])/, 'The ')
  }
  return town && area.name !== town.name ? `${area.name}, ${town.name}` : area.name
}

/** Shows nothing: it keeps count of the time that is played, duels and all, and of where, for the list on the menu. */
const Keeper = memo(function Keeper({ game }: { game: Game }) {
  const seconds = useRef(0)
  useEffect(() => {
    const id = current()?.id
    if (!id) return
    let last = performance.now(), hand = last
    const stir = () => { hand = performance.now() }
    const count = () => { const now = performance.now(); if (now - hand < AWAY * 1000) seconds.current += Math.min(5, (now - last) / 1000); last = now }
    const send = () => { count(); const more = Math.floor(seconds.current); seconds.current -= more; void note(id, placeOf(game), more).then(ok => { if (!ok) seconds.current += more }) }
    const hide = () => { if (document.hidden) send(); else last = performance.now() }
    const events = ['pointermove', 'pointerdown', 'keydown'] as const
    for (const e of events) addEventListener(e, stir, { passive: true, capture: true })
    document.addEventListener('visibilitychange', hide)
    const tick = setInterval(count, 1000), post = setInterval(send, EVERY * 1000), first = setTimeout(send, 1500)
    return () => { clearInterval(tick); clearInterval(post); clearTimeout(first); send(); document.removeEventListener('visibilitychange', hide); for (const e of events) removeEventListener(e, stir, { capture: true }) }
  }, [game])
  return null
})
export const timekeeper: Widget = { name: 'timekeeper', component: ({ game }) => <Keeper game={game} /> }

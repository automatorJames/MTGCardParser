import { useEffect, useRef } from 'react'
import { type Wish, wishOf } from '../../cards/lacks.ts'
import { world } from '../../cards/world.ts'
import { when } from '../../world/shops/uses.ts'
import { wishingOf } from '../../world/systems/wish.ts'
import type { Widget, WidgetProps } from './index.ts'

/** Tells the world of the player's wish, and where it is to be had; and the player, when it has come true. */
function Wished({ game, player }: WidgetProps) {
  const { sim } = game, w = wishOf(player), wanted = w && w.copy === null ? w.name : null, town = sim.town?.id ?? null, { day } = sim
  useEffect(() => {
    let live = true
    wishingOf(sim).heard(sim, wanted, null)
    if (wanted && town !== null) world.ask<{ town: number | null }>(`/wish/word?day=${day}${when(sim).near.map(t => `&near=${t.id}`).join('')}`).then(a => { if (live) wishingOf(sim).heard(sim, wanted, a.town) }, () => {})
    return () => { live = false }
  }, [sim, wanted, town, day])
  const was = useRef<Wish | null>(null)
  useEffect(() => { if (w?.copy && was.current?.copy === null && was.current.name === w.name) game.onWant({ kind: 'ask', ask: 'returned', with: { card: w.name, line: `Your wish came true: ${w.name} is yours now. You can make another wish.` } }); was.current = w }, [w, game])
  return null
}
export const wished: Widget = { name: 'wished', component: Wished }

import { useEffect, useRef, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { type Wish, wishOf } from '../../cards/lacks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { world } from '../../cards/world.ts'
import { when } from '../../world/shops/uses.ts'
import { wishingOf } from '../../world/systems/wish.ts'
import { Edge } from '../Edge.tsx'
import type { Widget, WidgetProps } from './index.ts'

/** How many seconds it is shown for. */
const SHOWN = 9

/** Tells the world of the player's wish, and where it is to be had; and the player, when it has come true. */
function Wished({ game, player }: WidgetProps) {
  const { sim } = game, w = wishOf(player), wanted = w && w.copy === null ? w.name : null, town = sim.town?.id ?? null, { day } = sim, { pool } = useCards()
  useEffect(() => {
    let live = true
    wishingOf(sim).heard(sim, wanted, null)
    if (wanted && town !== null) world.ask<{ town: number | null }>(`/wish/word?day=${day}${when(sim).near.map(t => `&near=${t.id}`).join('')}`).then(a => { if (live) wishingOf(sim).heard(sim, wanted, a.town) }, () => {})
    return () => { live = false }
  }, [sim, wanted, town, day])
  const was = useRef<Wish | null>(null), [came, setCame] = useState<Wish | null>(null)
  useEffect(() => { if (w?.copy && was.current?.copy === null && was.current.name === w.name) { setCame(w); sim.happen('newhat', sim.player) } was.current = w }, [w, sim])
  useEffect(() => { if (!came) return; const t = setTimeout(() => setCame(null), SHOWN * 1000); return () => clearTimeout(t) }, [came])
  const card = came && pool?.byName.get(came.name)
  return card ? <Edge side="right"><button className="wish-came news" role="status" onClick={() => setCame(null)}><PixelCard card={card} width={96} /><span><b>Your wish came true</b>{came.name} is yours. There is room for another wish now.</span></button></Edge> : null
}
export const wished: Widget = { name: 'wished', component: Wished }

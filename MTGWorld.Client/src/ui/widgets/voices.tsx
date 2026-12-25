import { useEffect } from 'react'
import { small } from '../../cards/small.ts'
import { SWAG } from '../../art/swag/index.ts'
import { voicesOf } from '../../world/systems/voices.ts'
import { laid } from '../swag/swag.ts'
import type { Widget, WidgetProps } from './index.ts'

/** Tells the townsfolk what only the game's server knows of the player, whenever they come into a town: which card changed hands, what was sold where, and how a draft went; and what they lay their cards out on. Nothing of it is seen. */
function Heard({ game, player }: WidgetProps) {
  const { sim } = game, town = sim.town?.id ?? null, id = player?.id
  useEffect(() => {
    if (town === null || id === undefined) return
    const voices = voicesOf(sim), mat = laid().mats
    voices.mat = SWAG.mats.find(m => m.key === mat)?.name ?? null
    let live = true
    small.news().then(news => { if (live) voices.heard(sim, news) }, () => {})
    return () => { live = false }
  }, [sim, town, id])
  return null
}
export const heard: Widget = { name: 'heard', component: Heard }

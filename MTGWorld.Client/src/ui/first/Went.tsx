import { useEffect } from 'react'
import { firstOf, type Went } from '../../world/systems/first.ts'
import type { Widget, WidgetProps } from '../widgets/index.ts'

/** Tells the simulation how the duel with Fennel's cousin went, which only the server knows for sure. There is nothing to see of it. */
function Hearsay({ game: { sim }, player }: WidgetProps) {
  const went = (player?.parts?.first as Went | null | undefined) ?? null
  useEffect(() => firstOf(sim).went(went), [sim, went])
  return null
}
export const hearsay: Widget = { name: 'hearsay', component: Hearsay }

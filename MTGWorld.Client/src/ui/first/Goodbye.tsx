import { useEffect } from 'react'
import { firstOf } from '../../world/systems/first.ts'
import type { Widget, WidgetProps } from '../widgets/index.ts'
import { Edge } from '../Edge.tsx'
import './first.css'

/** While Fennel shows a new player about, a way to send her off. It also tells the simulation what the deck is made of, which is how it knows that a card has gone in. */
function Goodbye({ game: { sim }, player }: WidgetProps) {
  const first = firstOf(sim), { stage } = first, main = player?.decks.find(d => d.id === player.deckId)?.main, made = main && [...main].map(e => `${e.count} ${e.name}`).sort().join()
  useEffect(() => { if (made !== undefined) first.deck(made) }, [first, made])
  if (!stage || stage === 'over') return null
  return <Edge side="left"><button className="wave-off" onClick={e => { e.currentTarget.blur(); first.wave(sim) }}>I know my way about, Fennel (skip this)</button></Edge>
}
export const goodbye: Widget = { name: 'goodbye', component: Goodbye }

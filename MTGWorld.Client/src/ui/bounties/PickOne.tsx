import { useEffect } from 'react'
import { usePlayer } from '../../cards/world.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { picksOf, takePick } from './api.ts'
import { Three } from './Three.tsx'

/** The pick of one of three cards of someone beaten for the first time, where it wasn't made at the end of the duel (cards/Ending.tsx), as when the page was closed on it. There is no way round it. */
export function PickOne({ onClose, say }: ScreenProps) {
  const pick = picksOf(usePlayer()).at(-1)
  useEffect(() => { if (!pick) onClose() }, [pick, onClose])
  if (!pick) return null
  return (
    <div className="sheet pick-one" role="dialog" aria-label="Pick a card">
      <h2>You beat {pick.foe}</h2>
      <p>It is the first {pick.creature} you have beaten, so you may keep one of these cards from its deck.</p>
      <Three key={pick.id} cards={pick.cards} width={innerHeight > 640 ? 250 : 190} onTake={name => takePick(pick.id, name, say)} />
    </div>
  )
}

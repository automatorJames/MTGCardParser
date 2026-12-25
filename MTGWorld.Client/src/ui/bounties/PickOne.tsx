import { useEffect, useState } from 'react'
import type { ScreenProps } from '../screens/screen.ts'
import { type Pick, takePick, usePay } from './api.ts'
import { Three } from './Three.tsx'

/** The pick of one of three cards of someone beaten for the first time, for whoever put it off at the end of the duel (cards/Ending.tsx). */
export function PickOne({ onClose, say }: ScreenProps) {
  const pay = usePay(), [pick] = useState<Pick | undefined>(() => pay?.picks.at(-1))
  useEffect(() => { if (!pick) onClose() }, [pick, onClose])
  if (!pick) return null
  return (
    <div className="sheet pick-one" role="dialog" aria-label="Pick a card">
      <h2>You beat {pick.foe}</h2>
      <p>It is the first {pick.creature} you have beaten, so you may keep one of these cards from its deck.</p>
      <Three cards={pick.cards} width={innerHeight > 640 ? 250 : 190} onTake={name => { takePick(pick.id, name, say); onClose() }} later={<button className="later" onClick={onClose}>Decide later</button>} />
    </div>
  )
}

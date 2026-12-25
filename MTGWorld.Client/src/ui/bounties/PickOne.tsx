import { useEffect, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Mark } from '../../cards/Copies.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import type { ScreenProps } from '../screens/screen.ts'
import { choose, type Pick, putOff, usePay } from './api.ts'
import './bounties.css'

/** Three cards of the deck of someone beaten for the first time, face up, and one of them is the player's. */
export function PickOne({ onClose, say }: ScreenProps) {
  const pay = usePay(), { pool } = useCards(), [chosen, setChosen] = useState<string | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  // The one that was there as it was opened, which is gone from the player's part as soon as it is made.
  const [pick] = useState<Pick | undefined>(() => pay?.picks.at(-1)), last = pay?.last?.first && pay.last.creature === pick?.creature ? pay.last : null
  useEffect(() => { if (!pick) onClose(); else return () => { putOff.add(pick.id) } }, [pick, onClose])
  if (!pick) return null
  const take = async (name: string) => {
    if (chosen) return
    setChosen(name); setTrouble(null)
    try { await choose(pick.id, name); setTimeout(() => { say(`${name} is yours.`); onClose() }, 1100) } catch (e) { setTrouble((e as Error).message); setChosen(null) }
  }
  return (
    <div className="sheet pick-one" role="dialog" aria-label="Pick a card">
      <h2>You beat {pick.foe}</h2>
      <p>It is the first {pick.creature} you have beaten, so you may keep one of its cards.</p>
      <div className="pick-three">
        {pick.cards.map((c, i) => { const card = pool?.byName.get(c.name); return (
          <button key={c.name} className={`pocket${chosen ? chosen === c.name ? ' mine' : ' not' : ''}`} style={{ animationDelay: `${i * 110}ms` }} aria-label={c.name} disabled={!!chosen} onClick={() => void take(c.name)}>
            {card ? <><PixelCard card={card} width={250} offered={chosen ? undefined : c.set} /><Mark of={c} /></> : null}
          </button>
        ) })}
      </div>
      {trouble ? <p className="oops" role="alert">{trouble}</p> : null}
      {last ? <p>And <Coins n={last.coins} />{last.card ? `, and ${last.card}, which it had staked` : ''}.</p> : null}
      <button className="later" onClick={onClose} disabled={!!chosen}>Decide later</button>
    </div>
  )
}

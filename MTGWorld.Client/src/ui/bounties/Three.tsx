import { useState, useSyncExternalStore } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Mark } from '../../cards/Copies.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { settings } from '../../settings.ts'
import './bounties.css'

export interface Offered { name: string; set?: string; grade?: string; foil?: boolean; wear?: number; price?: number }

/**
 * Three cards face up, one of which is the player's. A click chooses one, and a second click on it or the button takes it, unless the player has set that one click is enough: onTake is called
 * in that same moment, and whoever shows this goes on at once, with the server asked behind it. later is what else there is to do.
 */
export function Three({ cards, width, onTake, later }: { cards: Offered[]; width: number; onTake: (name: string) => void; later?: React.ReactNode }) {
  const { pool } = useCards(), [chosen, setChosen] = useState<string | null>(null), [taken, setTaken] = useState(false), { oneClick } = useSyncExternalStore(settings.subscribe, settings.get)
  const take = (name: string) => { if (!taken) { setTaken(true); onTake(name) } }
  return (
    <>
      <div className="pick-three">
        {cards.map((c, i) => { const card = pool?.byName.get(c.name); return (
          <button key={c.name} className={`pocket${chosen ? chosen === c.name ? ' mine' : ' not' : ''}`} style={{ animationDelay: `${i * 110}ms`, width, minHeight: Math.round(width * 1.396) }} aria-label={c.name} aria-pressed={chosen === c.name} disabled={taken}
            onClick={() => { if (oneClick) setChosen(c.name); if (oneClick || chosen === c.name) take(c.name); else setChosen(c.name) }}>
            {card ? <PixelCard card={card} width={width} offered={c.set ?? true} /> : c.name}{card && c.grade ? <Mark of={{ grade: c.grade, foil: !!c.foil }} /> : null}{c.price ? <Coins n={c.price} /> : null}
          </button>
        ) })}
      </div>
      <div className="pick-take">
        {taken ? <p>{chosen} is yours.</p> : <><button className="go" disabled={!chosen} onClick={() => take(chosen!)}>{chosen ? `Take ${chosen}` : oneClick ? 'Click a card to take it' : 'Click a card to choose it'}</button>{later}</>}
      </div>
    </>
  )
}

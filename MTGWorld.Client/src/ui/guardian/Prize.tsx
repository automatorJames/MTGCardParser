import { useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { guardianOf } from '../../world/guardians/index.ts'
import type { Screen, ScreenProps } from '../screens/screen.ts'
import { choose, partOf } from './cards.ts'
import { Portrait } from './Portrait.tsx'
import './guardian.css'

/** What a beaten guardian owes: the coins are in the purse already, and one card of three is the player's to choose. */
function Prize({ with: w, onClose, say }: ScreenProps) {
  const g = guardianOf((w as { key: string }).key)!, { pool, values } = useCards(), part = partOf(usePlayer()), due = part?.beaten.find(b => b.key === g.key), fresh = due && due.set !== null && due.set === part!.news.set ? part!.news.name : null, [taken, setTaken] = useState<string | null>(null)
  const take = (card: string) => { setTaken(card); choose(g.key, card).then(() => { say(`${card} is yours.${fresh ? ' The pack is in your bag, under Packs.' : ''}`); onClose() }, e => { say((e as Error).message); onClose() }) }
  return (
    <div className="sheet guardian prize" role="dialog" aria-label={`What ${g.name} owes you`}>
      <Portrait look={g.look} />
      <h2>Pick one of these cards to keep.</h2>
      <p>{g.name} hands over {due ? <Coins n={due.coins} /> : 'a purse'}{fresh ? `, and a pack of ${fresh}, still warm` : ''}, and lays three cards on the ground. One of them is yours.</p>
      <div className="spread">
        {(due?.offer ?? []).map((name, i) => {
          const card = pool?.byName.get(name)
          return <button key={name} className={`pocket${taken && taken !== name ? ' left' : ''}`} style={{ animationDelay: `${i * 110}ms` }} disabled={!!taken} autoFocus={i === 0} onClick={() => take(name)} aria-label={`Take ${name}`}>{card ? <PixelCard card={card} width={250} offered={taken ? undefined : true} /> : name}{values?.get(name) ? <Coins n={values.get(name)!.price} /> : null}</button>
        })}
      </div>
    </div>
  )
}

export const prize: Screen = { name: 'prize', component: Prize, ownEscape: true }

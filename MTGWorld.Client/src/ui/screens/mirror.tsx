import { useState } from 'react'
import { nameOf } from '../../world/company/who.ts'
import { hatsOf } from '../../cards/small.ts'
import { usePlayer } from '../../cards/world.ts'
import { type HatWords, HAT_WORDS } from '../../world/hats/words.ts'
import { hatsOn } from '../../world/systems/hats.ts'
import { HatPicture, Hero, useClock } from '../small/Sprite.tsx'
import type { Screen, ScreenProps } from './screen.ts'

/** Where a hat that one hasn't got is to be looked for. */
const hint = ({ from, name }: HatWords) => from === 'shop' ? `${name}. The hatter has one.` : from === 'bounty' ? 'Last seen on somebody with a price on their head.' : from === 'night' ? 'Last seen after dark, on somebody who was running.' : `Last seen on ${nameOf(from)}.`

function Mirror({ onClose, game }: ScreenProps) {
  const player = usePlayer(), clock = useClock(), hats = hatsOn(game.sim), [worn, setWorn] = useState(hats.worn), [says, setSays] = useState<string | null>(null), mine = new Set(hatsOf(player).map(h => h.key))
  const put = (w: HatWords) => {
    if (!mine.has(w.key)) return setSays(hint(w))
    hats.wear(game.sim, worn === w.key ? null : w.key)
    setWorn(hats.worn)
    setSays(hats.worn ? `${w.name}. ${w.blurb}` : 'You feel a draft.')
  }
  return (
    <div className="sheet mirror" role="dialog" aria-label="The mirror">
      <header><h2>The mirror</h2><span className="quiet">{says ?? 'It has seen worse. It won\u2019t say when.'}</span><span className="grow" /><button className="close" onClick={onClose}>Stop looking</button></header>
      <div className="mirror-body">
        <div><div className="glass"><Hero region={game.sim.color} hat={worn} k={9} /></div></div>
        <div className="rack">
          <h3>Hats<small>{mine.size} of {HAT_WORDS.length}</small></h3>
          <div className="pegs">
            {HAT_WORDS.map(w => <button key={w.key} aria-pressed={worn === w.key} aria-label={mine.has(w.key) ? w.name : 'A hat you haven\u2019t got'} title={mine.has(w.key) ? w.name : hint(w)} onClick={() => put(w)}><HatPicture hat={w.key} k={3} dark={!mine.has(w.key)} clock={clock} /></button>)}
          </div>
        </div>
      </div>
    </div>
  )
}

/** The player as they look: their hats, their name, and who walks behind them. */
export const mirror: Screen = { name: 'mirror', button: { label: 'Mirror', order: 60 }, component: Mirror }

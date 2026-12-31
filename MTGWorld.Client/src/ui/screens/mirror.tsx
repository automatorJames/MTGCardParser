import { useState } from 'react'
import { beatenOf } from '../../cards/small.ts'
import { usePlayer, world } from '../../cards/world.ts'
import { lends } from '../../world/company/talents.ts'
import { calledFirst, HABITS, habitOf } from '../../world/company/habits.ts'
import { lookOf } from '../../world/company/who.ts'
import { companyOn } from '../../world/systems/company.ts'
import { Looks } from '../small/Looks.tsx'
import { Creature, Hero } from '../small/Sprite.tsx'
import type { Screen, ScreenProps } from './screen.ts'

function Mirror({ onClose, game }: ScreenProps) {
  const [figure, setFigure] = useState(game.sim.player.variant)
  const player = usePlayer(), [says, setSays] = useState<string | null>(null)
  // One that comes along keeps its habits to itself until it does.
  const along = companyOn(game.sim), [pet, setPet] = useState(along.look), [called, setCalled] = useState(along.called), { needs, kinds } = beatenOf(player)
  const known = kinds.flatMap(k => { const look = lookOf(k.creature); return look ? [{ ...k, look }] : [] })
  const take = (look: string, won: number, card: string) => {
    if (won < needs) return setSays(`Beat ${card} ${needs - won === 1 ? 'once more' : `${needs - won} times more`}, and it may come along with you.`)
    along.choose(game.sim, pet === look ? null : look)
    setPet(along.look); setCalled(along.called)
    setSays(along.look ? `${along.called} ${HABITS[habitOf(look)].is}. It ${lends(look)}.` : `${calledFirst(look)} says it had somewhere to be anyway.`)
  }
  return (
    <div className="sheet mirror" role="dialog" aria-label="Company">
      <header><h2>Company</h2><span className="quiet">{says ?? `Beat a creature ${needs} times, and a small one may take to you. It helps you in its own way.`}</span><span className="grow" /><button className="close" onClick={onClose}>Close</button></header>
      <div className="mirror-body">
        <div><div className="glass"><Hero region={game.sim.color} figure={figure} k={5} />{pet ? <div className="beside"><Creature look={pet} k={4} /></div> : null}</div>
          <div className="appearance"><Looks color={game.sim.color} figure={figure} onFigure={to => { game.sim.player.variant = to; setFigure(to); void world.change('/figure', 'POST', { figure: to }).catch(e => setSays((e as Error).message)) }} /></div>
          {pet ? <label className="name-tag">It answers to <input maxLength={20} value={called} onChange={e => { setCalled(e.target.value); if (e.target.value.trim()) along.call(e.target.value.trim()) }} onKeyDown={e => e.stopPropagation()} /><small className="lends">It {lends(pet)}.</small></label> : null}
        </div>
        <div className="rack">
          <h3>Who has taken to you{known.length ? <small>{known.filter(k => k.won >= needs).length} of {known.length} that you have beaten</small> : null}</h3>
          <div className="pegs beasts">
            {known.map(k => <button key={k.look} aria-pressed={pet === k.look} aria-label={k.creature} title={k.won < needs ? k.creature : `${k.creature}. It ${lends(k.look)}.`} onClick={() => take(k.look, k.won, k.creature)}><Creature look={k.look} k={2} still={pet !== k.look} dark={k.won < needs} />{k.won < needs ? <small>{k.won} of {needs}</small> : null}</button>)}
            {!known.length ? <p className="quiet">Nobody walks with you yet.</p> : null}
          </div>
        </div>
      </div>
    </div>
  )
}

/** The player as they look, and who walks behind them. What they wear is ui/screens/gear.tsx. */
export const mirror: Screen = { name: 'mirror', button: { label: 'Company', order: 60 }, component: Mirror }

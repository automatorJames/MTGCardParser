import { useState } from 'react'
import { beatenOf, hatsOf } from '../../cards/small.ts'
import { usePlayer } from '../../cards/world.ts'
import { type HatWords, HAT_WORDS } from '../../world/hats/words.ts'
import { lends } from '../../world/company/talents.ts'
import { calledFirst, HABITS, habitOf } from '../../world/company/habits.ts'
import { lookOf, nameOf } from '../../world/company/who.ts'
import { hatsOn } from '../../world/systems/hats.ts'
import { companyOn } from '../../world/systems/company.ts'
import { Creature, HatPicture, Hero, useClock } from '../small/Sprite.tsx'
import type { Screen, ScreenProps } from './screen.ts'

/** Where a hat that one hasn't got is to be looked for. */
const hint = ({ from, name }: HatWords) => from === 'shop' ? `${name}. The hatter has one.` : from === 'bounty' ? 'Beat the creature on a bounty, and it may leave this hat behind.' : from === 'night' ? 'Beat a robber after dark, and it may leave this hat behind.' : from === 'sundial' ? 'It takes eleven years to grow, or a sundial that has lost its patience.' : `Beat ${nameOf(from)} to get this hat.`

function Mirror({ onClose, game }: ScreenProps) {
  const player = usePlayer(), clock = useClock(), hats = hatsOn(game.sim), [worn, setWorn] = useState(hats.worn), [says, setSays] = useState<string | null>(null), mine = new Set(hatsOf(player).map(h => h.key))
  const put = (w: HatWords) => {
    if (!mine.has(w.key)) return setSays(hint(w))
    hats.wear(game.sim, worn === w.key ? null : w.key)
    setWorn(hats.worn)
    setSays(hats.worn ? `${w.name}. ${w.blurb}` : 'You are wearing no hat.')
  }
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
    <div className="sheet mirror" role="dialog" aria-label="The mirror">
      <header><h2>The mirror</h2><span className="quiet">{says ?? 'This is what you look like. Change your hat or your company here.'}</span><span className="grow" /><button className="close" onClick={onClose}>Stop looking</button></header>
      <div className="mirror-body">
        <div><div className="glass"><Hero region={game.sim.color} hat={worn} k={9} />{pet ? <div className="beside"><Creature look={pet} k={4} /></div> : null}</div>
          {pet ? <label className="name-tag">It answers to <input maxLength={20} value={called} onChange={e => { setCalled(e.target.value); if (e.target.value.trim()) along.call(e.target.value.trim()) }} onKeyDown={e => e.stopPropagation()} /><small className="lends">It {lends(pet)}.</small></label> : null}
        </div>
        <div className="rack">
          <h3>Hats<small>{mine.size} of {HAT_WORDS.length}</small></h3>
          <div className="pegs">
            {HAT_WORDS.map(w => <button key={w.key} aria-pressed={worn === w.key} aria-label={mine.has(w.key) ? w.name : 'A hat you haven\u2019t got'} title={mine.has(w.key) ? w.name : hint(w)} onClick={() => put(w)}><HatPicture hat={w.key} k={3} dark={!mine.has(w.key)} clock={clock} /></button>)}
          </div>
          <h3>Company<small>Beat a creature {needs} times, and a small one may take to you.</small></h3>
          <div className="pegs beasts">
            {known.map(k => <button key={k.look} aria-pressed={pet === k.look} aria-label={k.creature} title={k.won < needs ? k.creature : `${k.creature}. It ${lends(k.look)}.`} onClick={() => take(k.look, k.won, k.creature)}><Creature look={k.look} k={2} still={pet !== k.look} dark={k.won < needs} />{k.won < needs ? <small>{k.won} of {needs}</small> : null}</button>)}
            {!known.length ? <p className="quiet">Nobody walks with you yet.</p> : null}
          </div>
        </div>
      </div>
    </div>
  )
}

/** The player as they look: their hats, their name, and who walks behind them. */
export const mirror: Screen = { name: 'mirror', button: { label: 'Mirror', order: 60 }, component: Mirror }

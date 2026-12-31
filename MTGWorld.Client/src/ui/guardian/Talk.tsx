import { useEffect, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { guardianOf, lordOf } from '../../world/guardians/index.ts'
import { wordOn } from '../../world/talk/guardians.ts'
import { guardiansOf } from '../../world/systems/guardians.ts'
import type { Screen, ScreenProps } from '../screens/screen.ts'
import { meet, type Side, type Standing } from './cards.ts'
import { Portrait } from './Portrait.tsx'
import './guardian.css'

/** A guardian, face to face: what they have to say, how they mean to cheat, and what it is all for. */
function Talk({ with: w, onClose, game }: ScreenProps) {
  const g = guardianOf((w as { key: string }).key)!, player = usePlayer(), { pool } = useCards()
  const [line] = useState(() => g.lines.greet[Math.floor(Math.random() * g.lines.greet.length)]), [other] = useState(() => wordOn(game.sim, g, Math.floor(Math.random() * 4))), [it, setIt] = useState<Standing | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  useEffect(() => { if (player) meet(g.key).then(setIt, e => setTrouble((e as Error).message)) }, [g, player?.id]) // eslint-disable-line react-hooks/exhaustive-deps
  const { deep } = game.sim.area, inside = !!player && !!deep?.keep, done = inside && game.sim.beaten.has(deep.end)
  const duel = () => { onClose(); guardiansOf(game.sim).challenge(game.sim, g.key) }
  const shown = it ? [...it.them.inPlay.map(name => ({ name, how: 'In play already' })), ...it.house.map(name => ({ name, how: 'The rule of the house, for you both' }))] : []
  return (
    <div className="sheet guardian" role="dialog" aria-label={g.name} style={{ '--c': COLOR_ACCENT[g.colors[0] ?? 8], '--d': COLOR_ACCENT[g.colors[1] ?? g.colors[0] ?? 8] } as React.CSSProperties}>
      <Portrait look={g.look} />
      <div className="words">
        <h2>{g.name}</h2>
        <p className="styled">{g.title}</p>
        <blockquote>{line}</blockquote>
        {other && <blockquote>{other}</blockquote>}
        <blockquote className="cheat">{g.cheat[it?.stage ?? 0]}</blockquote>
        {it && (
          <div className="terms">
            <table>
              <tbody>
                <tr><th>You</th><td>{terms(it.you)}</td></tr>
                <tr><th>{g.name}</th><td>{terms(it.them)}, and plays “{it.deckName}”</td></tr>
              </tbody>
            </table>
            <ul>
              <li>You each stake a card, drawn at random from your decks. The winner keeps both. If you lose, you lose only that card, and you can try again.</li>
              {inside && <li>You play with the {it.you.life} life you have left in here. If you lose, you are put out at the door{done ? '' : ', and everything but the chests begins again'}.</li>}
              {g.home === 'lodging' ? <li>Win, and {g.name} is gone for good, and the trove behind them is yours: a card beyond price, two rare foil cards and packs of the oldest set. You don’t have to: this isn’t the way to {lordOf(g.colors[0] ?? 8).name}.</li> : <li>Win, and {g.home === 'pass' ? 'the gate opens' : 'you may walk about the keep as you like'}, {it.coming ? <>you are half the way to the next set, <b>{it.coming}</b></> : 'word of it goes round the whole land'}, and there are a pack of cards, <Coins n={it.coins} /> and a card of your choice out of three.</li>}
            </ul>
          </div>
        )}
        {trouble && <p className="trouble">{trouble}</p>}
        <div className="answers">
          <button className="go" autoFocus disabled={!!player && !it} onClick={duel}>Duel</button>
          <button onClick={onClose}>Not yet</button>
        </div>
      </div>
      {shown.length > 0 && pool && <div className="tricks">{shown.map(({ name, how }, i) => { const card = pool.byName.get(name); return card ? <figure key={i}><PixelCard card={card} width={170} /><figcaption>{how}</figcaption></figure> : null })}</div>}
    </div>
  )
}

const some = (n: number, one: string, more: string) => (n === 1 ? `one ${one}` : `${n} ${more}`)
/** What a side begins with, in words. */
function terms({ life, lands, cards, inPlay }: Side): string {
  const all = [`${life} life`]
  if (cards) all.push(`${some(cards, 'card', 'cards')} more in hand`)
  if (lands) all.push(`${some(lands, 'land', 'lands')} out already`)
  for (const name of new Set(inPlay)) { const n = inPlay.filter(x => x === name).length; all.push(n > 1 ? `${n} \u00d7 ${name} in play` : `${name} in play`) }
  return all.join(', ')
}

export const guardian: Screen = { name: 'guardian', component: Talk, show: () => true }

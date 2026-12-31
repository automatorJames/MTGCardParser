import { usePlayer } from '../../cards/world.ts'
import { seat } from '../../foe/sitters.ts'
import { tradersOf, tradingWith } from '../../world/systems/traders.ts'
import { deckOf, type HallGame, REGULARS, soulAt } from '../../world/rooms/regulars.ts'
import { Portrait } from '../shop/Keeper.tsx'
import type { Screen, ScreenProps } from './screen.ts'

/** Somebody at the tables of a card shop would leave off their game for one with the player. */
function Asked({ with: w, onClose, open, game }: ScreenProps) {
  const it = w as HallGame, r = REGULARS[it.regular], deck = deckOf(r), fared = (usePlayer()?.parts.pay as { fared: Record<string, number[]> } | undefined)?.fared[deck]
  const trades = tradersOf(game.sim).wants(soulAt(it))
  const play = () => {
    onClose()
    seat({ name: it.name, look: it.look as never, region: it.region, variant: it.variant })
    game.sim.wants.push({ kind: 'ante', foe: it.name, deck, strength: r.strength, life: 16, place: it.place, says: r.asks })
  }
  return (
    <div className="sheet ante rematch" role="dialog" aria-label={`${it.name} will duel you`}>
      <h2>A duel at the table</h2>
      <Portrait look={it.look} region={it.region} variant={it.variant} k={3} whole />
      <blockquote><b>{it.name}</b>“{r.asks}”</blockquote>
      <p>You and {it.name} each stake a card, drawn at random from your decks. The winner keeps both.{fared ? ` You have met this deck before: won ${fared[0]}, lost ${fared[1]}.` : ''}</p>
      {trades ? <p>{it.name} would like to trade cards as well.</p> : null}
      <div className="answers"><button className="go" autoFocus onClick={play}>Play</button>{trades ? <button onClick={() => open('trader', tradingWith(game.sim, trades))}>Trade cards</button> : null}<button onClick={onClose}>Not today</button></div>
    </div>
  )
}

export const hallGame: Screen = { name: 'hallgame', component: Asked }

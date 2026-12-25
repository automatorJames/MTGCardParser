import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer, world } from '../../cards/world.ts'
import { Pose } from '../../foe/Pose.tsx'
import { PLEAS, type Rematch } from '../../foe/rematch.ts'
import type { Screen, ScreenProps } from './screen.ts'

/** A courier that was caught wants a duel. What it carried is the player's already, and is shown to be, whatever they answer. */
function Asked({ with: w, onClose, game }: ScreenProps) {
  const { foe, look, strength, life } = w as Rematch
  // The player changes as the card comes, and then it is there to be shown.
  usePlayer()
  const { pool } = useCards(), found = world.lately, card = found ? pool?.byName.get(found.card) : null
  const play = () => { onClose(); game.sim.wants.push({ kind: 'ante', foe, deck: foe, strength, life }) }
  return (
    <div className="sheet ante rematch" role="dialog" aria-label={`You caught the ${foe}`}>
      <h2>You caught the {foe}!</h2>
      <div className="parcel">
        {card ? <figure><PixelCard card={card} width={170} /><figcaption>{card.name} is yours now{found!.coins ? <>, and <Coins n={found!.coins} /></> : null}</figcaption></figure> : null}
        <div className="pleads"><blockquote>{PLEAS[look]}</blockquote><Pose look={look} scale={4} /></div>
      </div>
      <p>Do you want to duel it? You would each stake a card, drawn at random from your decks, and the winner keeps both.</p>
      <p className="keeps">If you say no, it runs off, and you keep {card ? card.name : 'what it was carrying'}.</p>
      <div className="answers"><button className="go" autoFocus onClick={play}>Duel it</button><button onClick={onClose}>No, let it go</button></div>
    </div>
  )
}

export const rematch: Screen = { name: 'rematch', component: Asked }

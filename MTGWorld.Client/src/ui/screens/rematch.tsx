import { Pose } from '../../foe/Pose.tsx'
import { PLEAS, type Rematch } from '../../foe/rematch.ts'
import type { Screen, ScreenProps } from './screen.ts'

/** A courier that was caught would like a game. Whoever says no has lost nothing. */
function Asked({ with: w, onClose, game }: ScreenProps) {
  const { foe, look, strength, life } = w as Rematch
  const play = () => { onClose(); game.sim.wants.push({ kind: 'ante', foe, deck: foe, strength, life }) }
  return (
    <div className="sheet ante rematch" role="dialog" aria-label={`The ${foe} wants a duel`}>
      <h2>The {foe} wants a duel</h2>
      <Pose look={look} scale={4} />
      <p>{PLEAS[look]}</p>
      <p>The card it dropped is yours whatever you say. If you duel, you each stake one more card, drawn at random from your decks, and the winner keeps both.</p>
      <div className="answers"><button className="go" autoFocus onClick={play}>Duel</button><button onClick={onClose}>Not today</button></div>
    </div>
  )
}

export const rematch: Screen = { name: 'rematch', component: Asked }

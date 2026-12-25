import { useEffect, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { decline, wildOf } from '../../cards/wild.ts'
import { type Copy, usePlayer } from '../../cards/world.ts'
import { ROSTER } from '../../world/mobs.ts'
import type { ScreenProps } from '../screens/screen.ts'
import './wild.css'

const ASKS = ['Double or nothing?', 'Again! Double or nothing!', 'All right. ALL RIGHT. One last time.']
const WHY = ['{Foe} gets up and offers you another duel, for a better card.', '{Foe} wants its cards back. It offers one more duel, and stakes a better card still.', '{Foe} stakes the best card it has left. This is the last duel it offers.']

/** Whoever was just beaten puts up a better card for another go, against the one it lost. Nobody has to. */
export function Dare({ game, onClose, say }: ScreenProps) {
  const player = usePlayer(), { dare } = wildOf(player), { pool } = useCards(), [gone, setGone] = useState(false)
  useEffect(() => { if (!dare && !gone) onClose() }, [dare, gone, onClose])
  if (!dare) return null
  const copy: Copy | undefined = player?.cards.find(c => c.name === dare.card)?.copies.find(c => c.id === dare.copy), mine = pool?.byName.get(dare.card), theirs = pool?.byName.get(dare.theirs), k = ROSTER.find(r => r.name === dare.creature), n = Math.min(3, dare.round) - 1
  const accept = () => { onClose(); game.sim.wants.push({ kind: 'ante', foe: dare.foe, deck: dare.creature, strength: dare.strength, life: k ? Math.round((k.life[0] + k.life[1]) / 2) : 20, place: `dare/${dare.id}` }) }
  const refuse = () => { setGone(true); onClose(); decline(dare.id).then(() => say('Wise. Dull, but wise.'), e => say((e as Error).message)) }
  return (
    <div className="sheet ante dare" role="dialog" aria-label={ASKS[n]}>
      <h2>One more duel?</h2>
      <blockquote><b>{dare.foe}</b>“{ASKS[n]}”</blockquote>
      <p>{WHY[n].replace('{Foe}', dare.foe === dare.creature && k ? `The ${dare.foe}` : dare.foe)}</p>
      <div className="stakes">
        <figure><figcaption>What you just won</figcaption><div>{mine ? <PixelCard card={mine} width={230} copy={copy} /> : null}</div></figure>
        <figure><figcaption>What it stakes now</figcaption><div>{theirs ? <PixelCard card={theirs} width={230} offered /> : null}</div></figure>
      </div>
      <p>If you win this duel, you keep both cards. If you lose, it takes {dare.card} back. Say no, and you keep what you won.</p>
      <div className="answers"><button className="go" onClick={accept}>Duel for both</button><button onClick={refuse}>No, thank you</button></div>
    </div>
  )
}

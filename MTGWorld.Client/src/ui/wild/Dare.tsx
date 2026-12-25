import { useEffect, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { decline, wildOf } from '../../cards/wild.ts'
import { type Copy, usePlayer } from '../../cards/world.ts'
import { ROSTER } from '../../world/mobs.ts'
import type { ScreenProps } from '../screens/screen.ts'
import './wild.css'

const ASKS = ['Double or nothing?', 'Again! Double or nothing!', 'All right. ALL RIGHT. One last time.']
const WHY = ['{Foe} gets up, dusts itself off, and doesn’t leave.', '{Foe} is still here. There is a gleam in its eye now, and a card in its hand it hadn’t meant to show you.', '{Foe} has turned out all its pockets. This was in the last of them.']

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
      <h2>{ASKS[n]}</h2>
      <p>{WHY[n].replace('{Foe}', dare.foe === dare.creature && k ? `The ${dare.foe}` : dare.foe)}</p>
      <div className="stakes">
        <figure><figcaption>What you just won</figcaption><div>{mine ? <PixelCard card={mine} width={230} copy={copy} /> : null}</div></figure>
        <figure><figcaption>What it puts up</figcaption><div>{theirs ? <PixelCard card={theirs} width={230} offered /> : null}</div></figure>
      </div>
      <p>Win, and you have both. Lose, and it goes off with {dare.card}, very pleased with itself.</p>
      <div className="answers"><button className="go" onClick={accept}>Double</button><button onClick={refuse}>No, thank you</button></div>
    </div>
  )
}

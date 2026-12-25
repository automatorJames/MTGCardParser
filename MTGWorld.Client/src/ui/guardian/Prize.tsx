import { Three } from '../bounties/Three.tsx'
import { useCards } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { guardianOf } from '../../world/guardians/index.ts'
import type { Screen, ScreenProps } from '../screens/screen.ts'
import { choose, partOf } from './cards.ts'
import { Portrait } from './Portrait.tsx'
import './guardian.css'

/** What a beaten guardian owes: the coins are in the purse already, and one card of three is the player's to choose. */
function Prize({ with: w, onClose, open, say }: ScreenProps) {
  const g = guardianOf((w as { key: string }).key)!, { values } = useCards(), part = partOf(usePlayer()), due = part?.beaten.find(b => b.key === g.key), fresh = due && due.set !== null && due.set === part!.news.set ? part!.news.name : null
  // The world is back at once. If the server doesn't answer, it is asked again.
  const take = (card: string) => { onClose(); choose(g.key, card).then(() => say(`${card} is in your album now.${fresh ? ' The pack is in your bag, under Packs.' : ''}`), e => { say(`${(e as Error).message} You don’t have ${card} yet, so pick again.`); open('prize', w) }) }
  return (
    <div className="sheet guardian prize" role="dialog" aria-label={`What ${g.name} owes you`}>
      <Portrait look={g.look} />
      <h2>Pick one of these cards to keep.</h2>
      <p>{g.name} hands over {due ? <Coins n={due.coins} /> : 'a purse'}{fresh ? `, and a pack of ${fresh}, still warm` : ''}, and lays three cards on the ground. One of them is yours.</p>
      <Three cards={(due?.offer ?? []).map(name => ({ name, price: values?.get(name)?.price }))} width={250} onTake={take} />
    </div>
  )
}

export const prize: Screen = { name: 'prize', component: Prize, ownEscape: true }

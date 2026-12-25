import { useState } from 'react'
import { useEscape } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { SHOP_NAMES } from '../../world/ownshop/words.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { own, ownPart } from './api.ts'
import { Sign } from './Sign.tsx'
import './ownshop.css'

/** The notice on the empty shop's door, and the deed to sign, for a friend of the town with the coins for it. */
export default function Deed({ with: at, onClose, say, game }: ScreenProps) {
  const { town, name: townName, land } = at as { town: number; name: string; land: number }
  const player = usePlayer(), part = ownPart(player), [name, setName] = useState(() => SHOP_NAMES[Math.floor(Math.random() * SHOP_NAMES.length)] as string), [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  useEscape(onClose)
  const friend = !!(player?.parts?.links as { towns: { town: number }[] } | undefined)?.towns.some(t => t.town === town), price = part?.price ?? 0, coins = player?.coins ?? 0
  const sign = async () => {
    setBusy(true)
    try { await own.open(town, townName, land, name, game.sim.day); say(`${name.trim()} is yours. It has one shelf and one counter. The hat stand is called Norbert, and minds the shop while you\u2019re out.`); onClose() }
    catch (e) { setTrouble((e as Error).message); setBusy(false) }
  }
  return (
    <div className="sheet own-shop deed" role="dialog" aria-label="Shop for sale">
      <div className="paper">
        <h2>For Sale</h2>
        <p>One shop, on the sunny side of {townName}. One shelf, one good counter, one window that doesn{'\u2019'}t quite shut. A hat stand is included and answers to Norbert.</p>
        {part?.shop ? <p className="no">You have a shop, in {part.shop.townName}. Nobody can stand behind two counters.</p>
          : !friend ? <p className="no">For sale to friends of the town only. Do {townName} a good turn first: a bounty, or beat a creature at its gate.</p>
          : (
            <>
              <Sign name={name} emblem={0} paint={0} />
              <label>What will it be called? <input value={name} maxLength={24} onChange={e => setName(e.target.value)} /></label>
              <button className="quietly" onClick={() => setName(SHOP_NAMES[(SHOP_NAMES.indexOf(name as never) + 1) % SHOP_NAMES.length])}>Something else</button>
              <button className="go" disabled={busy || coins < price || !name.trim()} onClick={() => void sign()}>Sign the deed for <Coins n={price} /></button>
              {coins < price ? <p>You have <Coins n={coins} />. The town will wait. It has nowhere to be.</p> : null}
            </>
          )}
        {trouble ? <p className="no">{trouble}</p> : null}
        <button onClick={onClose}>{friend && !part?.shop ? 'Think about it' : 'Step back'}</button>
      </div>
    </div>
  )
}

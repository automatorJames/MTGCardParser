import { useState } from 'react'
import { SWAG } from '../../art/swag/index.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import type { Sleeves as Sleeve } from '../../cards/world.ts'
import { Pic } from '../swag/Pic.tsx'

/** The first of the painted ones; those before are clear. */
const PAINTED = 4

/** In a low window what there is to say would be out of sight. */
const seen = (el: HTMLElement | null) => el?.scrollIntoView({ block: 'nearest' })

/** The sleeves by the till, for the deck one carries: small, in a row, and nothing said of them until one is picked up. */
export function Sleeves({ of, coins, busy, onBuy }: { of: Sleeve[]; coins: number; busy: boolean; onBuy: (kind: number) => void }) {
  const [kind, setKind] = useState<number | null>(null), s = of.find(x => x.kind === kind)
  return (
    <div className="sleeves">
      <h4>Sleeves for the deck you carry</h4>
      <div>
        {of.map(x => <button key={x.kind} aria-pressed={x === s} aria-label={`${x.name}, ${x.price} coins`} title={x.name} onClick={() => setKind(x === s ? null : x.kind)}>
          {x.kind < PAINTED ? <i className={`clear k${x.kind}`} /> : <Pic kind="sleeves" of={SWAG.sleeves[x.kind - PAINTED].key} width={36} />}
        </button>)}
      </div>
      {s ? <p ref={seen}><span>{s.name}<small>last {s.duels} duels</small></span><button className="go" disabled={busy || s.price > coins} onClick={() => onBuy(s.kind)}>Buy for <Coins n={s.price} /></button></p> : <p><small>Every duel wears the cards in your deck a little. In sleeves they wear far more slowly.</small></p>}
    </div>
  )
}

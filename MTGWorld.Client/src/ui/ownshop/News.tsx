import { useCallback, useState } from 'react'
import { useEscape } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { newsLines, newsTone, worthTelling } from '../../world/ownshop/words.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { own, useOwn } from './api.ts'
import './ownshop.css'

/** What became of the shop while the player was out. */
export default function News({ onClose, open }: ScreenProps) {
  const shop = useOwn()?.shop, [news] = useState(() => worthTelling(shop?.news ?? [])), [till] = useState(shop?.till ?? 0)
  const close = useCallback(() => { onClose(); own.read().catch(() => {}) }, [onClose])
  useEscape(close)
  const empty = async () => { try { await own.read(); await own.till() } finally { onClose() } }
  return (
    <div className="sheet own-shop own-news" role="dialog" aria-label="While you were out">
      <div className="paper">
        <h2>While you were out</h2>
        <ul>{newsLines(news).map((line, i) => <li key={i} className={newsTone(news[i].kind)} style={{ animationDelay: `${i * 90}ms` }}>{line}</li>)}</ul>
        <p className="box">In the honesty box: <Coins n={till} /></p>
        <div className="row">
          {till ? <button className="go" onClick={() => void empty()}>Empty the box</button> : null}
          <button onClick={() => { own.read().catch(() => {}); open('ownshop', { tab: 'shelves' }) }}>See to the shelves</button>
          <button onClick={close}>Thank Norbert</button>
        </div>
      </div>
    </div>
  )
}

import { useEffect, useRef, useState } from 'react'
import type { Game } from '../../game.ts'
import './coin.css'

/** How long the number takes to rise and go, in ms. */
const RISE = 1100

/** The button that hands over coins for nothing: each time they come, one hears them, and the number rises from it. */
export function Coin({ much, game, get }: { much: number; game?: Game | null; get: () => Promise<unknown> }) {
  const [up, setUp] = useState<number[]>([]), [trouble, setTrouble] = useState(false), n = useRef(0), timers = useRef(new Set<number>())
  useEffect(() => { const all = timers.current; return () => { for (const t of all) clearTimeout(t) } }, [])
  const click = () => void get().then(() => {
    const one = ++n.current
    game?.noise('coinsPoured')
    setTrouble(false)
    setUp(all => [...all, one])
    timers.current.add(window.setTimeout(() => setUp(all => all.filter(x => x !== one)), RISE))
  }, () => setTrouble(true))
  return (
    <span className="coin-gift">
      <button onClick={click}>{much} coins</button>
      {up.map(x => <b key={x} aria-hidden="true" style={{ animationDuration: `${RISE}ms` }}><i />+{much}</b>)}
      <span className="told" role="status">{trouble ? 'The server isn\u2019t answering.' : up.length ? `${much} coins more` : ''}</span>
    </span>
  )
}

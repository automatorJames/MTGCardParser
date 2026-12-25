import { type ReactNode, useCallback, useEffect, useRef, useState } from 'react'
import { rustle } from './rustle.ts'

/** Milliseconds a leaf is in the air. Whoever turns on before it is down gets there at once. */
const TURN = 380

export interface VolumeProps {
  /** How many pages there are, an even number, and which two of them lie open: 0 is the first two. */
  pages: number
  at: number
  onGo(opening: number): void
  page(n: number): ReactNode
  /** What sticks out at the side. */
  tabs?: ReactNode
  /** Between the arrows below the book. */
  below?: ReactNode
}

/** A ring binder lying open, to be leafed through: with the corners, the wheel, the arrow keys or the slider. */
export function Volume({ pages, at, onGo, page, tabs, below }: VolumeProps) {
  const last = pages / 2 - 1, here = Math.min(at, last), [turn, setTurn] = useState<{ from: number; to: number } | null>(null), [was, setWas] = useState({ here, pages })
  // However it came to be opened elsewhere, a leaf turns; but not when it is another book.
  if (was.here !== here || was.pages !== pages) {
    setWas({ here, pages })
    setTurn(was.pages === pages ? { from: was.here, to: here } : null)
  }
  useEffect(() => { if (!turn) return; rustle(); const t = setTimeout(() => setTurn(null), TURN); return () => clearTimeout(t) }, [turn])
  const go = useCallback((to: number) => { const goal = Math.max(0, Math.min(last, to)); if (goal !== here) onGo(goal) }, [here, last, onGo])
  useEffect(() => {
    const f = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLSelectElement) return
      const to = { ArrowRight: here + 1, PageDown: here + 1, ArrowLeft: here - 1, PageUp: here - 1, Home: 0, End: last }[e.key]
      if (to !== undefined) { e.preventDefault(); go(to) }
    }
    addEventListener('keydown', f)
    return () => removeEventListener('keydown', f)
  }, [go, here, last])
  const wheeled = useRef(0)
  const wheel = (e: React.WheelEvent) => { if (Math.abs(e.deltaY) < 8 || e.timeStamp - wheeled.current < 130) return; wheeled.current = e.timeStamp; go(here + Math.sign(e.deltaY)) }
  const back = turn && turn.to < turn.from, thick = (share: number) => ({ width: Math.round(3 + 11 * share) })
  return (
    <div className="volume" onWheel={wheel} style={{ '--turn': `${TURN}ms` } as React.CSSProperties}>
      <div className="cover">
        <span className="stack left" style={thick(last ? here / last : 0)} /><span className="stack right" style={thick(last ? 1 - here / last : 0)} />
        <div className="leaf left">{page((turn && back ? turn.to : turn ? turn.from : here) * 2)}</div>
        <div className="leaf right">{page((turn && back ? turn.from : here) * 2 + 1)}</div>
        {turn ? (
          <div className={`leaf turning ${back ? 'back' : 'on'}`} key={`${turn.from}-${turn.to}`}>
            <div className="face front">{page((back ? turn.to : turn.from) * 2 + 1)}</div>
            <div className="face rear">{page((back ? turn.from : turn.to) * 2)}</div>
          </div>
        ) : null}
        <div className="rings" aria-hidden="true"><i /><i /><i /></div>
        {tabs}
        <button className="corner prev" hidden={here === 0} onClick={() => go(here - 1)} aria-label="Turn back" />
        <button className="corner next" hidden={here >= last} onClick={() => go(here + 1)} aria-label="Turn over" />
      </div>
      <div className="riffle" style={last ? undefined : { visibility: 'hidden' }}>
        <button disabled={here === 0} onClick={() => go(here - 1)} aria-label="Turn back">◀</button>
        {below}
        <input type="range" min={0} max={last} value={here} disabled={last === 0} onChange={e => go(Number(e.target.value))} aria-label="Leaf through" />
        <button disabled={here >= last} onClick={() => go(here + 1)} aria-label="Turn over">▶</button>
      </div>
    </div>
  )
}

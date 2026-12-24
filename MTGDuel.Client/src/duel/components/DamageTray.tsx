import { useRef, useState, type PointerEvent } from 'react'
import { adjust, moveTo, nearest, unassigned } from '../damage'
import { useDuel, useDuelActions } from '../store'
import { Card } from './Card'

/**
 * Dividing a creature's damage among the creatures it fights: those creatures in a row, each with the damage it's dealt.
 * Dragged (or moved with the arrows) into another order, the damage is given out in that order, lethal to each before the
 * next; + and - move single points, since any division is allowed.
 */
export function DamageTray() {
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const division = useDuel((s) => s.ui.division)
  const fieldWidth = useDuel((s) => s.fieldCardWidth)
  const actions = useDuelActions()
  const [hidden, setHidden] = useState<number | null>(null)
  // The card being dragged (its share) and how far the pointer has it from its place.
  const [drag, setDrag] = useState<{ share: number; x: number; y: number; free: boolean } | null>(null)
  const row = useRef<HTMLDivElement>(null)
  if (!prompt || !view || prompt.kind !== 'divide' || !division) return null
  const shares = prompt.shares ?? []
  const total = prompt.max
  const left = unassigned(division, total)
  if (hidden === prompt.seq) return <button className="choice-tray-show" onClick={() => setHidden(null)}>Divide the damage ({shares.length} creatures)</button>
  const width = Math.min(fieldWidth || 160, 200)

  const grab = (e: PointerEvent<HTMLDivElement>, share: number) => {
    if (e.button !== 0 || (e.target as HTMLElement).closest('button') || !row.current) return
    // The places stay where they are while the cards trade them, so they're measured once.
    const places = [...row.current.children].map((c) => {
      const box = c.getBoundingClientRect()
      return { x: box.left + box.width / 2, y: box.top + box.height / 2 }
    })
    // A row that isn't scrolled lets the card out over its edges.
    const free = row.current.scrollHeight <= row.current.clientHeight
    const start = { x: e.clientX, y: e.clientY }
    let current = division
    const from = places[current.order.indexOf(share)]
    let moving = false
    const move = (m: globalThis.PointerEvent) => {
      const dx = m.clientX - start.x
      const dy = m.clientY - start.y
      // A few pixels are only a click.
      if (!moving && Math.hypot(dx, dy) < 5) return
      moving = true
      const at = current.order.indexOf(share)
      const to = nearest(places, from.x + dx, from.y + dy)
      if (to !== at) {
        current = moveTo(current, shares, total, at, to)
        actions.setDivision(current)
      }
      setDrag({ share, x: from.x + dx - places[to].x, y: from.y + dy - places[to].y, free })
    }
    const up = () => {
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', up)
      setDrag(null)
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', up)
  }

  return (
    <div className="choice-tray damage-tray">
      <div className="choice-tray-heading">
        <span>{prompt.text}</span>
        <button className="link" onClick={() => setHidden(prompt.seq)} title="Hide these to see the table">hide</button>
      </div>
      <div className="choice-tray-cards" ref={row} style={drag?.free ? { overflow: 'visible' } : undefined}>
        {division.order.map((share, at) => {
          const { object: id, lethal } = shares[share]
          const object = view.objects.find((o) => o.id === id)
          const name = object?.name ?? 'creature'
          const amount = division.amounts[share]
          const kills = amount >= lethal
          const step = (by: 1 | -1) => actions.setDivision(adjust(division, total, share, by))
          const shift = (by: 1 | -1) => actions.setDivision(moveTo(division, shares, total, at, at + by))
          return (
            <div key={id} className={`choice-tray-card damage-card ${kills ? 'lethal' : ''} ${drag?.share === share ? 'dragged' : ''}`} tabIndex={0}
              style={drag?.share === share ? { transform: `translate(${drag.x}px, ${drag.y}px)` } : undefined}
              aria-label={`${name}: ${amount} damage, ${lethal} is lethal`}
              onPointerDown={(e) => grab(e, share)}
              onKeyDown={(e) => {
                const does = { ArrowLeft: () => shift(-1), ArrowRight: () => shift(1), ArrowUp: () => step(1), ArrowDown: () => step(-1) }[e.key]
                if (does) { e.preventDefault(); does() }
              }}
              onMouseEnter={() => actions.hover({ object: id })} onMouseLeave={() => actions.hover(null)}>
              {object ? <Card object={object} width={width} /> : <Card cardName={name} width={width} />}
              <div className="damage-row">
                <button disabled={at === 0} onClick={() => shift(-1)} title="Earlier" aria-label={`Move ${name} earlier`}>◀</button>
                <button disabled={amount <= 0} onClick={() => step(-1)} title="1 less" aria-label={`1 less to ${name}`}>−</button>
                <span className="damage-amount">{amount}</span>
                <button disabled={left <= 0} onClick={() => step(1)} title={left > 0 ? '1 more' : 'Take a point from another first'} aria-label={`1 more to ${name}`}>+</button>
                <button disabled={at === shares.length - 1} onClick={() => shift(1)} title="Later" aria-label={`Move ${name} later`}>▶</button>
              </div>
              <div className="damage-mark">{kills ? 'Lethal' : `${lethal} is lethal`}</div>
            </div>
          )
        })}
      </div>
      <div className="damage-hint">Drag the creatures into the order to kill them, or move single points with − and +.</div>
      <div className="choice-tray-buttons">
        <span className={`damage-total ${left > 0 ? 'left' : ''}`}>{total - left} of {total} assigned{left > 0 ? `, ${left} left` : ''}</span>
        <button className="primary" disabled={left !== 0} onClick={actions.submit}>Done</button>
      </div>
    </div>
  )
}

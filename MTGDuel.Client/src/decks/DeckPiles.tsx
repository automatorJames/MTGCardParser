import { useEffect, useRef, useState, type MouseEvent, type PointerEvent } from 'react'
import { CardImage, type OnHover } from './CardImage'
import { colorRank } from './filters'
import { unknownCard, type Batch, type Board, type Deck, type DeckEntry, type Pick } from './deck'
import type { Pool, PoolCard } from './pool'

interface DeckPilesProps {
  deck: Deck
  pool: Pool
  width: number
  onRemove: (name: string, board: Board) => void
  onAddCopy: (card: PoolCard, board: Board) => void
  onMove: (name: string, from: Board) => void
  /** The card of which one copy has to stay in the main deck, and why. */
  fixed?: { name: string; label: string; why: string }
  /** Cards picked together with the lasso, acted on at once. */
  onBatch: (kind: Batch, picks: Pick[]) => void
  onHover: OnHover
  /** Works the basic lands out anew for the deck as it is, if that can be done, and what that would make of them. */
  onLands?: () => void
  landsHint?: string
}

/** A drawn copy: its board, card and which copy; the lasso picks copies. */
const keyOf = (board: Board, name: string, copy: number) => `${board}|${copy}|${name}`
const pickOf = (key: string): Pick => {
  const [board, , ...name] = key.split('|')
  return { board: board as Board, name: name.join('|') }
}

/** How far the pointer goes before a press becomes a lasso rather than a click. */
const LASSO_START = 5

/** How much of each card under the top one shows: its name bar. */
const OVERLAP = 0.14

/**
 * Where a card in a pile can be pointed at: its name bar, or all of it if none lies over it (without high). The card pointed
 * at comes to the front, and the rest of it lets the pointer through, so that on the way down each name bar brings up its own.
 */
export const PileGrip = ({ high }: { high?: number }) => <span className="pile-grip" style={{ height: high ?? '100%' }} />

/**
 * The deck laid out as MTGO does: a pile per mana value (lands last), every copy drawn, the sideboard beside it.
 * Click takes a copy out, shift-click moves it to the other board, right-click adds another. Dragging a rectangle
 * (from anywhere, cards included) picks every copy it touches, shift adding to what's picked; then a click, shift-click
 * or right-click on a picked card, the bar's buttons, or Delete, act on them all. A click on empty space or Escape
 * lets them go.
 */
export function DeckPiles({ deck, pool, width, onRemove, onAddCopy, onMove, onBatch, onHover, onLands, landsHint, fixed }: DeckPilesProps) {
  const main = piles(deck.main, pool)
  const side = piles(deck.sideboard, pool)
  const box = useRef<HTMLDivElement>(null)
  const [picked, setPicked] = useState<Set<string>>(() => new Set())
  const [lasso, setLasso] = useState<{ x: number; y: number; w: number; h: number } | null>(null)
  const press = useRef<{ x: number; y: number; shift: boolean; active: boolean; onCard: boolean } | null>(null)
  const swallowClick = useRef(false)

  // Picks that no longer exist (the deck changed under them) are dropped.
  const keys = (board: Board, groups: Pile[]) => groups.flatMap((p) => p.cards.flatMap((c) => Array.from({ length: c.count }, (_, k) => keyOf(board, c.card.name, k))))
  const drawn = new Set([...keys('main', main), ...keys('sideboard', side)])
  const live = [...picked].filter((k) => drawn.has(k))
  const batch = (kind: Batch) => {
    if (live.length === 0) return
    onBatch(kind, live.map(pickOf))
    setPicked(new Set())
  }

  useEffect(() => {
    if (live.length === 0) return
    const key = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return
      if (e.key === 'Escape') setPicked(new Set())
      else if (e.key === 'Delete' || e.key === 'Backspace') { e.preventDefault(); batch('remove') }
    }
    window.addEventListener('keydown', key)
    return () => window.removeEventListener('keydown', key)
  })

  const local = (e: { clientX: number; clientY: number }) => {
    const r = box.current!.getBoundingClientRect()
    return { x: e.clientX - r.left + box.current!.scrollLeft, y: e.clientY - r.top + box.current!.scrollTop }
  }
  const down = (e: PointerEvent<HTMLDivElement>) => {
    if (e.button !== 0) return
    const at = local(e)
    press.current = { ...at, shift: e.shiftKey, active: false, onCard: !!(e.target as Element).closest('[data-pick]') }
  }
  const moveLasso = (e: PointerEvent<HTMLDivElement>) => {
    const p = press.current
    if (!p) return
    const at = local(e)
    if (!p.active && Math.hypot(at.x - p.x, at.y - p.y) < LASSO_START) return
    if (!p.active) {
      p.active = true
      box.current!.setPointerCapture(e.pointerId)
    }
    setLasso({ x: Math.min(p.x, at.x), y: Math.min(p.y, at.y), w: Math.abs(at.x - p.x), h: Math.abs(at.y - p.y) })
  }
  const up = (e: PointerEvent<HTMLDivElement>) => {
    const p = press.current
    press.current = null
    if (!p) return
    if (!p.active) {
      // A click on empty space lets the picks go.
      if (!p.onCard) setPicked(new Set())
      return
    }
    const r = box.current!.getBoundingClientRect()
    const at = local(e)
    const left = Math.min(p.x, at.x) - box.current!.scrollLeft + r.left, right = Math.max(p.x, at.x) - box.current!.scrollLeft + r.left
    const top = Math.min(p.y, at.y) - box.current!.scrollTop + r.top, bottom = Math.max(p.y, at.y) - box.current!.scrollTop + r.top
    const hit = [...box.current!.querySelectorAll<HTMLElement>('[data-pick]')].filter((el) => {
      // A copy under others shows only its name bar: that's what the lasso must touch.
      const c = el.getBoundingClientRect()
      const visible = el.nextElementSibling ? Math.min(c.bottom, (el.nextElementSibling as HTMLElement).getBoundingClientRect().top) : c.bottom
      return c.left < right && c.right > left && c.top < bottom && visible > top
    }).map((el) => el.dataset.pick!)
    setPicked((before) => new Set(p.shift ? [...before, ...hit] : hit))
    setLasso(null)
    swallowClick.current = true
    window.setTimeout(() => { swallowClick.current = false }, 0)
  }
  // The click a lasso ends with isn't a click on the card under it.
  const eatClick = (e: MouseEvent) => {
    if (!swallowClick.current) return
    e.stopPropagation()
    e.preventDefault()
  }
  const tall = Math.round(width * 1.3929), step = Math.round(tall * OVERLAP)
  const draw = (board: Board, groups: Pile[]) => groups.map((pile) => (
    <div className="pile" key={`${board}-${pile.label}`}>
      <div className="pile-label">{pile.label === 'Lands' ? 'Lands' : `${pile.label} mana`} <span className="hint">({pile.count})</span>
        {board === 'main' && pile.label === 'Lands' && onLands ? <button className="small update-lands" onPointerDown={(e) => e.stopPropagation()} onClick={onLands} title={landsHint}>Update</button> : null}</div>
      <div className="pile-cards" style={{ height: tall + Math.max(0, pile.count - 1) * step, width }}>
        {pile.cards.flatMap(({ card, count, printing }, i, all) => {
          const before = all.slice(0, i).reduce((n, x) => n + x.count, 0)
          return Array.from({ length: count }, (_, k) => {
            const key = keyOf(board, card.name, k)
            const isPicked = live.includes(key), isFixed = board === 'main' && k === 0 && card.name === fixed?.name
            return (
              <div key={`${card.name}-${k}`} className={`pile-slot${isPicked ? ' picked' : ''}${isFixed ? ' fixed' : ''}`} data-pick={key} style={{ top: (before + k) * step }}>
                <CardImage
                  card={card}
                  printing={printing}
                  width={width}
                  onHover={onHover}
                  onClick={(e: MouseEvent) => (isPicked ? batch(e.shiftKey ? 'move' : 'remove') : e.shiftKey ? onMove(card.name, board) : onRemove(card.name, board))}
                  onContextMenu={(e: MouseEvent) => { e.preventDefault(); if (isPicked) batch('add'); else onAddCopy(card, board) }}
                ><PileGrip high={before + k < pile.count - 1 ? step : undefined} /></CardImage>
                {isFixed ? <span className="fixed-tag" title={fixed!.why}>{fixed!.label}</span> : null}
              </div>
            )
          })
        })}
      </div>
    </div>
  ))
  const boards = new Set(live.map((k) => pickOf(k).board))
  const moveLabel = boards.size > 1 ? 'Swap boards' : boards.has('sideboard') ? 'To main deck' : 'To sideboard'
  return (
    <div className="piles" ref={box} onPointerDown={down} onPointerMove={moveLasso} onPointerUp={up} onClickCapture={eatClick}>
      {live.length > 0 ? (
        <div className="pick-bar" onPointerDown={(e) => e.stopPropagation()}>
          <span>{live.length} picked</span>
          <button onClick={() => batch('remove')} title="Delete, or click a picked card">Remove</button>
          <button onClick={() => batch('move')} title="Shift-click a picked card">{moveLabel}</button>
          <button onClick={() => batch('add')} title="Right-click a picked card">Add a copy of each</button>
          <button onClick={() => setPicked(new Set())} title="Escape">Clear</button>
        </div>
      ) : null}
      {lasso ? <div className="lasso" style={{ left: lasso.x, top: lasso.y, width: lasso.w, height: lasso.h }} /> : null}
      <div className="pile-board">
        {main.length > 0 ? draw('main', main) : <div className="empty-note">Click cards above to add them. Shift-click adds to the sideboard; right-click takes one out.</div>}
      </div>
      {side.length > 0 ? (
        <div className="pile-board sideboard">
          <div className="board-label">Sideboard</div>
          {draw('sideboard', side)}
        </div>
      ) : null}
    </div>
  )
}

interface Pile { label: string; count: number; cards: { card: PoolCard; count: number; printing?: string | null }[] }

function piles(entries: DeckEntry[], pool: Pool): Pile[] {
  const groups = new Map<string, Pile>()
  const order: string[] = []
  const sorted = entries
    .map((x) => ({ card: pool.byName.get(x.name) ?? unknownCard(x.name), count: x.count, printing: x.printing }))
    .sort((a, b) => colorRank(a.card) - colorRank(b.card) || (a.card.name < b.card.name ? -1 : 1))
  for (const x of sorted) {
    const label = x.card.types.includes('Land') ? 'Lands' : x.card.manaValue >= 7 ? '7+' : String(Math.floor(x.card.manaValue))
    if (!groups.has(label)) {
      groups.set(label, { label, count: 0, cards: [] })
      order.push(label)
    }
    const pile = groups.get(label)!
    pile.cards.push(x)
    pile.count += x.count
  }
  const rank = (label: string) => (label === 'Lands' ? 99 : label === '7+' ? 7 : Number(label))
  return order.sort((a, b) => rank(a) - rank(b)).map((x) => groups.get(x)!)
}

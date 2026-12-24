import { useEffect, useLayoutEffect, useRef, useState, type MouseEvent } from 'react'
import { CardImage, type OnHover } from './CardImage'
import { copies, countOf, type Deck } from './deck'
import type { PoolCard } from './pool'

interface CollectionGridProps {
  cards: PoolCard[]
  deck: Deck
  width: number
  /** Changes when the filters do: the grid goes back to the top. */
  resetKey: string
  /** The printing each card is shown in (by the chosen sets), or undefined for its default art. */
  printingOf: (card: PoolCard) => string | undefined
  onAdd: (card: PoolCard, sideboard: boolean, printing: string | undefined) => void
  onRemove: (card: PoolCard) => void
  onHover: OnHover
  /** How many of a card the player has, in a game where cards are had: shown on it, and it is faded when there are none left to add. */
  owned?: (name: string) => number
}

const GAP = 8

/**
 * The collection as card images, only the rows in view drawn (the pool is tens of thousands of cards). Click adds a
 * copy to the main deck, shift-click to the sideboard, right-click takes one out.
 */
export function CollectionGrid({ cards, deck, width, resetKey, printingOf, onAdd, onRemove, onHover, owned }: CollectionGridProps) {
  const box = useRef<HTMLDivElement>(null)
  const [size, setSize] = useState({ width: 800, height: 600 })
  const [scroll, setScroll] = useState(0)

  useLayoutEffect(() => {
    const el = box.current
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setSize({ width: entry.contentRect.width, height: entry.contentRect.height }))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  useEffect(() => {
    box.current?.scrollTo({ top: 0 })
    setScroll(0)
  }, [resetKey])

  const height = Math.round(width * 1.3929)
  const columns = Math.max(1, Math.floor((size.width - GAP + GAP) / (width + GAP)))
  const rows = Math.ceil(cards.length / columns)
  const rowHeight = height + GAP
  const first = Math.max(0, Math.floor(scroll / rowHeight) - 2)
  const last = Math.min(rows, Math.ceil((scroll + size.height) / rowHeight) + 2)
  const left = Math.max(0, Math.floor((size.width - (columns * (width + GAP) - GAP)) / 2))

  const tiles = []
  for (let row = first; row < last; row++) {
    for (let col = 0; col < columns; col++) {
      const card = cards[row * columns + col]
      if (!card) break
      const main = countOf(deck.main, card.name)
      const side = countOf(deck.sideboard, card.name)
      const full = card.limit != null && copies(deck, card.name) >= card.limit
      const printing = printingOf(card)
      const have = owned?.(card.name)
      tiles.push(
        <div key={card.name} className="grid-slot" style={{ top: row * rowHeight + GAP, left: left + col * (width + GAP), width, height }}>
          <CardImage
            card={card}
            printing={printing}
            width={width}
            onHover={onHover}
            dim={have === 0}
            onClick={(e: MouseEvent) => onAdd(card, e.shiftKey, printing)}
            onContextMenu={(e: MouseEvent) => { e.preventDefault(); onRemove(card) }}
            title={full ? `${card.name}: the deck has ${card.limit} (the most it may)` : undefined}
          >
            {main + side > 0 ? (
              <div className={`copies ${full ? 'full' : ''}`}>{main > 0 ? main : ''}{side > 0 ? <span className="sb">{main > 0 ? '+' : ''}{side} SB</span> : null}</div>
            ) : null}
            {have != null && Number.isFinite(have) ? <div className={`owned ${have === 0 ? 'none' : ''}`}>{have === 0 ? 'not yours' : `have ${have}`}</div> : null}
          </CardImage>
        </div>,
      )
    }
  }

  return (
    <div className="collection" ref={box} onScroll={(e) => setScroll(e.currentTarget.scrollTop)}>
      <div className="collection-inner" style={{ height: rows * rowHeight + GAP }}>{tiles}</div>
      {cards.length === 0 ? <div className="empty-note">No cards match.</div> : null}
    </div>
  )
}

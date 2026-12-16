import type { MouseEvent } from 'react'
import { CardImage, type OnHover } from './CardImage'
import { colorRank } from './filters'
import { unknownCard, type Board, type Deck, type DeckEntry } from './deck'
import type { Pool, PoolCard } from './pool'

interface DeckPilesProps {
  deck: Deck
  pool: Pool
  width: number
  onRemove: (name: string, board: Board) => void
  onAddCopy: (card: PoolCard, board: Board) => void
  onMove: (name: string, from: Board) => void
  onHover: OnHover
}

/** How much of each card under the top one shows: its name bar. */
const OVERLAP = 0.14

/**
 * The deck laid out as MTGO does: a pile per mana value (lands last), every copy drawn, the sideboard beside it.
 * Click takes a copy out, shift-click moves it to the other board, right-click adds another.
 */
export function DeckPiles({ deck, pool, width, onRemove, onAddCopy, onMove, onHover }: DeckPilesProps) {
  const main = piles(deck.main, pool)
  const side = piles(deck.sideboard, pool)
  const draw = (board: Board, groups: Pile[]) => groups.map((pile) => (
    <div className="pile" key={`${board}-${pile.label}`}>
      <div className="pile-label">{pile.label === 'Lands' ? 'Lands' : `${pile.label} mana`} <span className="hint">({pile.count})</span></div>
      <div className="pile-cards" style={{ height: Math.round(width * 1.3929) + Math.max(0, pile.count - 1) * Math.round(width * 1.3929 * OVERLAP), width }}>
        {pile.cards.flatMap(({ card, count, printing }, i, all) => {
          const before = all.slice(0, i).reduce((n, x) => n + x.count, 0)
          return Array.from({ length: count }, (_, k) => (
            <div key={`${card.name}-${k}`} className="pile-slot" style={{ top: (before + k) * Math.round(width * 1.3929 * OVERLAP) }}>
              <CardImage
                card={card}
                printing={printing}
                width={width}
                onHover={onHover}
                onClick={(e: MouseEvent) => (e.shiftKey ? onMove(card.name, board) : onRemove(card.name, board))}
                onContextMenu={(e: MouseEvent) => { e.preventDefault(); onAddCopy(card, board) }}
              />
            </div>
          ))
        })}
      </div>
    </div>
  ))
  return (
    <div className="piles">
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

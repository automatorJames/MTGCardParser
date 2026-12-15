import { ManaCost } from '../duel/components/Symbols'
import { GROUP_LABELS, GROUPS, copies, curve, groupOf, total, unknownCard, type Board, type Deck } from './deck'
import type { Pool, PoolCard } from './pool'

interface DeckListPanelProps {
  deck: Deck
  pool: Pool
  problems: string[]
  onAdd: (card: PoolCard, board: Board) => void
  onRemove: (name: string, board: Board) => void
  onMove: (name: string, from: Board) => void
  onHover: (card: PoolCard | null) => void
}

/** The deck as a list: grouped by type with counts, a mana curve, and what keeps it from being played. */
export function DeckListPanel({ deck, pool, problems, onAdd, onRemove, onMove, onHover }: DeckListPanelProps) {
  const bins = curve(deck, pool)
  const tallest = Math.max(1, ...bins)
  const board = (which: Board) => {
    const entries = deck[which]
    const grouped = GROUPS.map((g) => ({ g, entries: entries.filter((x) => groupOf(pool.byName.get(x.name)) === g) })).filter((x) => x.entries.length > 0)
    return grouped.map(({ g, entries: list }) => (
      <div key={`${which}-${g}`} className="list-group">
        <div className="list-group-title">{GROUP_LABELS[g]} <span className="hint">{total(list)}</span></div>
        {list.map((x) => {
          const card = pool.byName.get(x.name)
          const over = card ? card.limit != null && copies(deck, x.name) > card.limit : true
          return (
            <div key={x.name} className={`list-line ${over ? 'over' : ''}`} onMouseEnter={() => onHover(card ?? unknownCard(x.name))} onMouseLeave={() => onHover(null)}>
              <span className="list-count">{x.count}</span>
              <span className="list-name">{x.name}</span>
              <ManaCost cost={card?.manaCost} />
              <span className="list-buttons">
                <button title="One fewer" onClick={() => onRemove(x.name, which)}>−</button>
                <button title="One more" disabled={!card} onClick={() => card && onAdd(card, which)}>+</button>
                <button title={which === 'main' ? 'Move one to the sideboard' : 'Move one to the main deck'} onClick={() => onMove(x.name, which)}>{which === 'main' ? '→SB' : '→Main'}</button>
              </span>
            </div>
          )
        })}
      </div>
    ))
  }
  return (
    <div className="deck-list-panel">
      <div className="deck-totals">
        <span><b>{total(deck.main)}</b> main</span>
        <span><b>{total(deck.sideboard)}</b> sideboard</span>
      </div>
      <div className="curve" title="Nonland cards of the main deck by mana value">
        {bins.map((n, i) => (
          <div key={i} className="curve-bar">
            <div className="curve-fill" style={{ height: `${(n / tallest) * 100}%` }}>{n > 0 ? <span>{n}</span> : null}</div>
            <div className="curve-label">{i === 7 ? '7+' : i}</div>
          </div>
        ))}
      </div>
      {problems.length > 0 ? (
        <div className="problems">
          <div className="problems-title">Can't be played yet</div>
          {problems.map((p) => <div key={p}>{p}</div>)}
        </div>
      ) : deck.main.length > 0 ? <div className="ok-note">Ready to play</div> : null}
      <div className="list-scroll">
        {board('main')}
        {deck.sideboard.length > 0 ? <div className="board-label">Sideboard</div> : null}
        {board('sideboard')}
      </div>
    </div>
  )
}

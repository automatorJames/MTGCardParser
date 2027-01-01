import type { ReactNode } from 'react'
import { ManaCost } from '../duel/components/Symbols'
import { GROUP_LABELS, GROUPS, copies, curve, groupOf, total, unknownCard, type Board, type Deck, type LandPlan } from './deck'
import type { Pool, PoolCard } from './pool'
import type { OnHover } from './CardImage'
import { printingLabel } from './printings'

interface DeckListPanelProps {
  deck: Deck
  pool: Pool
  /** The basic lands the deck should have, or why none can be suggested. */
  lands: LandPlan | string
  /** What keeps the deck from being played outside debug mode. */
  problems: string[]
  /** What a game has to say of a card in the deck, after its name. */
  remark?: (name: string, deck: Deck) => ReactNode
  onLands: () => void
  onAdd: (card: PoolCard, board: Board) => void
  onRemove: (name: string, board: Board) => void
  onMove: (name: string, from: Board) => void
  onHover: OnHover
  /** The card of which one copy has to stay in the main deck, and why. */
  fixed?: { name: string; label: string; why: string }
  /** Choosing the art a card shows, where there is a choice. */
  onPickArt?: (name: string) => void
}

export function landsHint(plan: LandPlan | string) {
  if (typeof plan === 'string') return plan
  const basics = plan.basics.length ? plan.basics.map((x) => `${x.count} ${x.name}`).join(', ') : 'no basics'
  return `Sets the basic lands to suit the deck: ${basics}. That's ${plan.lands} lands for ${plan.spells} spells `
    + `(average mana value ${plan.averageManaValue.toFixed(1)}), split by the colored symbols in their costs. `
    + 'Replaces the basics already in the main deck; other lands stay and count. Undo puts them back.'
}

/** The deck as a list: grouped by type with counts (over-limit cards in red), a mana curve, and basic lands to suit it. */
export function DeckListPanel({ deck, pool, lands, problems, remark, onLands, onAdd, onRemove, onMove, onHover, onPickArt, fixed }: DeckListPanelProps) {
  const bins = curve(deck, pool)
  const tallest = Math.max(1, ...bins)
  const board = (which: Board) => {
    const entries = deck[which]
    const grouped = GROUPS.map((g) => ({ g, entries: entries.filter((x) => groupOf(pool.byName.get(x.name)) === g) })).filter((x) => x.entries.length > 0)
    return grouped.map(({ g, entries: list }) => (
      <div key={`${which}-${g}`} className="list-group">
        <div className="list-group-title">{GROUP_LABELS[g]} <span className="hint">{total(list)}</span>
          {which === 'main' && g === 'Land' ? <button className="small update-lands" onClick={onLands} disabled={typeof lands === 'string'} title={landsHint(lands)}>Update</button> : null}</div>
        {list.map((x) => {
          const card = pool.byName.get(x.name)
          const kept = which === 'main' && x.name === fixed?.name ? fixed : undefined
          const over = card ? card.limit != null && copies(deck, x.name) > card.limit : true
          return (
            <div key={x.name} className={`list-line ${over ? 'over' : ''}`} onMouseEnter={() => onHover(card ?? unknownCard(x.name), x.printing ?? null)} onMouseLeave={() => onHover(null)}>
              <span className="list-count">{x.count}</span>
              <span className="list-name" title={x.printing ? `Shown as ${printingLabel(x.printing)}` : undefined}>{x.name}{remark?.(x.name, deck)}{kept ? <span className="fixed-tag" title={kept.why}>{kept.label}</span> : null}</span>
              <ManaCost cost={card?.manaCost} />
              <span className="list-buttons">
                {onPickArt ? <button title={x.printing ? `Art: ${printingLabel(x.printing)}. Choose another` : 'Choose its art'} disabled={!card} onClick={() => onPickArt(x.name)}>Art</button> : null}
                <button title={kept && x.count === 1 ? kept.why : 'One fewer'} disabled={!!kept && x.count === 1} onClick={() => onRemove(x.name, which)}>−</button>
                <button title="One more" disabled={!card} onClick={() => card && onAdd(card, which)}>+</button>
                <button title={kept && x.count === 1 ? kept.why : which === 'main' ? 'Move one to the sideboard' : 'Move one to the main deck'} disabled={!!kept && x.count === 1} onClick={() => onMove(x.name, which)}>{which === 'main' ? '→SB' : '→Main'}</button>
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
        <span className="spacer" />
        <button className="small" onClick={onLands} disabled={typeof lands === 'string'} title={landsHint(lands)}>Add basic lands</button>
      </div>
      {fixed ? <div className="fixed-line"><span className="fixed-tag">{fixed.label}</span> {fixed.name}: {fixed.why}</div> : null}
      {problems.length > 0 && total(deck.main) > 0 ? (
        <div className="deck-issues" title="A debug match plays it anyway">
          Not playable outside debug mode: {problems.join('; ')}
        </div>
      ) : null}
      <div className="curve" title="Nonland cards of the main deck by mana value">
        {bins.map((n, i) => (
          <div key={i} className="curve-bar">
            <div className="curve-fill" style={{ height: `${(n / tallest) * 100}%` }}>{n > 0 ? <span>{n}</span> : null}</div>
            <div className="curve-label">{i === 7 ? '7+' : i}</div>
          </div>
        ))}
      </div>
      <div className="list-scroll">
        {board('main')}
        {deck.sideboard.length > 0 ? <div className="board-label">Sideboard</div> : null}
        {board('sideboard')}
      </div>
    </div>
  )
}

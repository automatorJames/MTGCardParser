import { useState } from 'react'
import type { Pool, PoolCard } from './pool'
import { printingLabel, printingUrl, type Printing } from './printings'

interface PrintingPickerProps {
  card: PoolCard
  pool: Pool
  printings: Printing[]
  /** The printing the deck shows now; null for the default art. */
  current: string | null
  onPick: (printing: string | null) => void
  onClose: () => void
}

const FLAG_LABELS: Record<string, string> = {
  promo: 'promo', variation: 'variant', full_art: 'full art', textless: 'textless', showcase: 'showcase',
  extendedart: 'extended art', etched: 'etched', inverted: 'inverted', borderless: 'borderless',
}

/**
 * Choosing which printing's art a card shows in the deck: every printing, newest first, each with its set, number and
 * kind (borderless, showcase…); or the default art. Filtered by set name or code as you type.
 */
export function PrintingPicker({ card, pool, printings, current, onPick, onClose }: PrintingPickerProps) {
  const [query, setQuery] = useState('')
  const words = query.toLowerCase().split(/\s+/).filter(Boolean)
  const shown = [...printings].reverse().filter((p) => {
    if (words.length === 0) return true
    const set = pool.setsByCode.get(p.set)
    const text = `${p.set} ${p.number} ${set?.name ?? ''} ${set?.released.slice(0, 4) ?? ''} ${p.flags.map((f) => FLAG_LABELS[f] ?? f).join(' ')}`.toLowerCase()
    return words.every((w) => text.includes(w))
  })
  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal printing-picker" onClick={(e) => e.stopPropagation()} onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Escape') onClose() }}>
        <div className="modal-title">Art for {card.name} <span className="hint">{printings.length} printing{printings.length === 1 ? '' : 's'}</span></div>
        <input autoFocus placeholder="Filter by set name, code, year or kind" value={query} onChange={(e) => setQuery(e.target.value)} />
        <div className="printing-grid">
          {words.length === 0 ? (
            <button className={`printing-tile ${current == null ? 'chosen' : ''}`} onClick={() => onPick(null)} title="The card's default art (its original printing)">
              {card.scan ? <img src={`/assets/${card.scan}`} alt="" loading="lazy" draggable={false} /> : <div className="printing-none" />}
              <span className="printing-caption"><b>Default</b><span className="hint">original printing</span></span>
            </button>
          ) : null}
          {shown.map((p) => {
            const set = pool.setsByCode.get(p.set)
            return (
              <button key={p.ref} className={`printing-tile ${current === p.ref ? 'chosen' : ''}`} onClick={() => onPick(p.ref)} title={set ? `${set.name} (${set.released.slice(0, 4)})` : p.set}>
                <img src={printingUrl(p.ref, 'scan')} alt="" loading="lazy" draggable={false} />
                <span className="printing-caption">
                  <b>{printingLabel(p.ref)}</b>
                  <span className="hint">{set ? `${set.name}, ${set.released.slice(0, 4)}` : ''}{p.flags.length ? ` · ${p.flags.map((f) => FLAG_LABELS[f] ?? f).join(', ')}` : ''}</span>
                </span>
              </button>
            )
          })}
        </div>
        <div className="modal-buttons"><button onClick={onClose}>Close</button></div>
      </div>
    </div>
  )
}

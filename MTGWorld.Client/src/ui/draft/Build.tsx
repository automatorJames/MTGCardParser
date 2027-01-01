import { useEffect, useMemo, useState } from 'react'
import type { Pool } from '@duel/decks/pool'
import { kindsOf } from '@duel/duel/siding'
import { SECTIONS } from '../../cards/binder.ts'
import { useWindow } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { type DraftView, hall } from '../../draft/api.ts'
import { BASICS, byColor, byCost, DECK, entries, landsFor, made, type Making, size } from '../../draft/piles.ts'
import { type Look, Piles, type Tile, useTiles } from './parts.tsx'

const COSTS = ['One or less', 'Two', 'Three', 'Four', 'Five', 'Six or more', 'Lands']

/** The deck out of what was picked: above, what is in it; below, what is left out; a click moves a card. It begins as one of the seven would have built it. */
export function Build({ view, pool, busy, onDeck, onBack, onLook, noise }: { view: DraftView; pool: Pool | null; busy: boolean; onDeck: (d: Making) => void; onBack?: () => void; onLook: Look; noise: (name: string, force?: number) => void }) {
  const { w, h } = useWindow(), mine = useTiles(view.pool, pool), [making, setMaking] = useState<Making | null>(view.deck ? made(view.pool, view.deck) : null), [trouble, setTrouble] = useState<string | null>(null)
  const suggest = (main = false) => hall.suggest(main).then(d => { setMaking(made(view.pool, d)); noise('cardsPass') }, e => setTrouble((e as Error).message))
  // Only as the building begins.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => {
    if (making) return
    // Whoever has laid cards aside while they picked has a deck in mind: it is begun with the rest, or if that is far too much, with the best of it.
    const aside = new Set(view.aside), main = mine.filter(t => !aside.has(t.at)), spells = main.filter(t => !t.types.includes('Land'))
    if (aside.size && spells.length <= 26) setMaking({ chosen: new Set(main.map(t => t.at)), lands: landsFor(spells.map(t => t.card.manaCost), DECK - main.length) })
    else void suggest(aside.size > 0)
  }, [])
  const m = making ?? { chosen: new Set<number>(), lands: [0, 0, 0, 0, 0] }, n = size(m)
  const deck = useMemo(() => byCost(mine.filter(t => m.chosen.has(t.at))).map((cards, key) => ({ key, cards })).filter(p => p.key < 6 || p.cards.length), [mine, m.chosen]), out = useMemo(() => byColor(mine.filter(t => !m.chosen.has(t.at))).map(p => ({ key: p.section, cards: p.cards })), [mine, m.chosen])
  const flip = (t: Tile) => { const chosen = new Set(m.chosen); if (!chosen.delete(t.at)) chosen.add(t.at); setMaking({ ...m, chosen }); noise('cardSlide'); onLook(null) }
  const land = (i: number, by: number) => { setMaking({ ...m, lands: m.lands.map((x, k) => (k === i ? Math.max(0, Math.min(30, x + by)) : x)) }); noise('cardTurn', i) }
  // As many as the deck is short of, in the colors of what is in it now.
  const relay = () => { setMaking({ ...m, lands: landsFor(mine.filter(t => m.chosen.has(t.at) && !t.types.includes('Land')).map(t => t.card.manaCost), DECK - m.chosen.size) }); noise('cardsPass') }
  const kinds = kindsOf([...mine.filter(t => m.chosen.has(t.at)), { types: ['Land'], count: n - m.chosen.size }]), upper = Math.round((h - 190) * 0.55), lower = h - 190 - upper, tight = upper < 430
  const felt = w - (tight ? 380 : 280)
  return (
    <div className="building">
      <div className="build-bar">
        <h3>Your deck</h3>
        <b className={n < DECK ? 'short' : ''}>{n}</b><span> of {DECK} cards: {kinds.join(', ')}</span>
        <span className="grow" />
        {trouble ? <span className="bad">{trouble}</span> : null}
        <button onClick={() => void suggest()} title="A deck as one of the seven would build it from these">Build it for me</button>
        {onBack ? <button onClick={onBack}>Leave it as it was</button> : null}
        <button className="go" disabled={busy || n < DECK} onClick={() => onDeck(m)}>{n < DECK ? `${DECK - n} to go` : view.rounds.length ? 'Play with this' : 'Hand in the deck'}</button>
      </div>
      <div className="felt build-deck" style={{ height: upper }}>
        <Piles piles={deck} width={Math.floor(Math.min(150, upper * 0.42, felt / COSTS.length - 14))} high={upper - 32} across={felt} gap={14} onClick={flip} onLook={onLook} heads={(k, c) => <><span>{COSTS[k as number]}</span><b>{c.length || ''}</b></>} />
        <div className={`basics${tight ? ' tight' : ''}`} role="group" aria-label="Basic lands, which are free">
          {BASICS.map((b, i) => {
            const card = pool?.byName.get(b)
            return <div key={b}>{card ? <PixelCard card={card} width={64} /> : null}<span><button aria-label={`One ${b} less`} disabled={!m.lands[i]} onClick={() => land(i, -1)}>−</button><b>{m.lands[i]}</b><button aria-label={`One ${b} more`} onClick={() => land(i, 1)}>+</button></span></div>
          })}
          <button className="relay" disabled={!m.chosen.size} onClick={relay} title={`Basic lands anew for the cards in the deck now: as many as make it ${DECK}, by the colors they ask for`}>Update</button>
        </div>
      </div>
      <div className="left-out" style={{ height: lower }}>
        <Piles piles={out} width={Math.min(128, Math.floor(lower * 0.42))} high={lower - 16} across={w - 80} gap={14} onClick={flip} onLook={onLook} heads={(k, c) => <><span>{SECTIONS[k as number]}</span><b>{c.length}</b></>} />
      </div>
    </div>
  )
}

export const listOf = (view: DraftView, m: Making) => entries(view.pool, m)

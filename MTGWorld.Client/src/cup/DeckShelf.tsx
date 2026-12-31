import { useEffect, useRef, useState } from 'react'
import type { Deck } from '@duel/decks/deck'
import { type SavedDeck, usePlayer } from '../cards/world.ts'
import { fitOf, useFormat, useVerdicts } from './format.ts'
import { CupMark } from './Law.tsx'
import { judge, type Verdict } from './legal.ts'
import './law.css'

const count = (d: SavedDeck) => d.main.reduce((n, x) => n + x.count, 0)
export const ROAD = 'On the road any deck of 40 cards or more will do. Only the tournaments in the card shops ask for more.'
/** What a tournament would say to a deck, in one line. */
export const verdictWords = (v: Verdict) => (v.legal ? 'Tournament legal' : `Not for tournaments: ${v.troubles.join(', ')}`)

/** The player's decks to open one of, each with whether it may be played in a tournament now, and why not. */
export function DeckShelf({ open, onOpen }: { open: Deck; onOpen: (id: string) => void }) {
  const player = usePlayer(), verdicts = useVerdicts(), [out, setOut] = useState(false), box = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (!out) return
    const away = (e: Event) => { if (!(e.target instanceof Node && box.current?.contains(e.target))) setOut(false) }, key = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.stopPropagation(); setOut(false) } }
    addEventListener('pointerdown', away, true); addEventListener('keydown', key, true)
    return () => { removeEventListener('pointerdown', away, true); removeEventListener('keydown', key, true) }
  }, [out])
  if (!player) return null
  return (
    <div className="deck-shelf" ref={box}>
      <button aria-expanded={out} onClick={() => setOut(!out)}>Your decks ({player.decks.length}) ▾</button>
      {out ? (
        <div>
          {player.decks.length ? null : <p>None yet. Put one together and save it.</p>}
          {player.decks.map(d => {
            const v = verdicts?.get(d.id)
            return (
              <button key={d.id} aria-current={String(d.id) === open.id} onClick={() => { setOut(false); onOpen(String(d.id)) }}>
                <CupMark not={!v?.legal} /><b>{d.name}</b><span>{d.id === player.deckId ? <i>★ carried · </i> : null}{count(d)} cards</span>
                {v ? <small className={v.legal ? 'is-legal' : undefined}>{verdictWords(v)}</small> : null}
              </button>
            )
          })}
          <p>{ROAD}</p>
        </div>
      ) : null}
    </div>
  )
}

/** The same of the deck that is open, as it stands. */
export function DeckVerdict({ deck }: { deck: Deck }) {
  const f = useFormat(), player = usePlayer()
  if (!f || !player || !deck.main.length) return null
  const v = judge(f, deck.main, deck.sideboard, fitOf(player))
  return <span className={`deck-verdict${v.legal ? ' is-legal' : ''}`} title={v.legal ? 'You can sign up for the tournaments in the card shops with it.' : `${verdictWords(v)}. ${ROAD}`}><CupMark not={!v.legal} />{v.troubles.length > 1 ? `Not for tournaments: ${v.troubles[0]}…` : verdictWords(v)}</span>
}

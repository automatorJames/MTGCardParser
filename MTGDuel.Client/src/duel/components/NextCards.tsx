import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useDuel, useDuelActions } from '../store'
import type { ObjectView } from '../types'
import { Card } from './Card'

/**
 * As on MTGO: once a game is over, what the player would have drawn next, one card a click. The cards drawn so far and the button for
 * another, for whatever is shown at the end to put where it likes; the button is null where the duel can't say. The server has them as
 * long as it has the match: who closes that while the end is still on the screen has them fetched first (fetchNow, which never fails).
 */
export function useNextCards(width = 130): { drawn: number; cards: ReactNode; button: ReactNode; fetchNow: () => Promise<void> } {
  const game = useDuel((s) => s.status?.games.at(-1)?.gameNumber ?? null)
  const { transport } = useDuelActions()
  const [next, setNext] = useState<{ game: number; cards: ObjectView[]; shown: number } | null>(null)
  const [failed, setFailed] = useState(false)
  const row = useRef<HTMLDivElement>(null)
  const at = game !== null && next?.game === game ? next : null
  const shown = at ? Math.min(at.shown, at.cards.length) : 0
  // The card just drawn is in sight, however many came before it.
  useEffect(() => { row.current?.lastElementChild?.scrollIntoView({ block: 'nearest', inline: 'nearest' }) }, [shown])
  if (!transport.nextCards || game === null) return { drawn: 0, cards: null, button: null, fetchNow: async () => {} }
  const load = async (shown: number) => {
    // (Not answered, it can be asked again.)
    const cards = await transport.nextCards!().catch(() => null)
    setFailed(!cards && shown > 0)
    if (cards) setNext((n) => (n?.game === game ? n : { game, cards, shown }))
  }
  const draw = () => (at ? setNext({ ...at, shown: at.shown + 1 }) : void load(1))
  const left = at ? at.cards.length - shown : null
  return {
    fetchNow: () => load(0),
    drawn: shown,
    cards: failed && !at ? <div className="hint">The server didn’t say what comes next. Try again.</div> : at && shown > 0 ? (
      <div className="zone-cards next-cards" ref={row}>{at.cards.slice(0, shown).map((x) => <Card key={x.id} object={x} width={width} />)}</div>
    ) : at && at.shown > 0 ? <div className="hint">No cards were left in your library.</div> : null,
    button: (
      <button onClick={draw} disabled={left === 0 && at!.shown > 0} title="What you would have drawn, one card at a time">
        Draw next card{left && shown ? ` (${left} left)` : ''}
      </button>
    ),
  }
}

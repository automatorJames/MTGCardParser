import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { openingOf, type Order, type Page, pages, SECTIONS, sought } from './binder.ts'
import { best, Chooser, Mark, Story } from './Copies.tsx'
import { type Mine, useCards, useEscape, useMine, useWindow } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { RARITY, usePlayer } from './world.ts'

/** How many leaves may be in the air at once: whoever turns quickly gets quickly to where they are going. */
const TURN = 420

/** The player's cards in a binder, to be leafed through. */
export function Binder({ onClose }: { onClose: () => void }) {
  const { pool, values, error } = useCards(), all = useMine(pool, values), player = usePlayer(), { w, h } = useWindow()
  const [words, setWords] = useState(''), [order, setOrder] = useState<Order>('name'), [spares, setSpares] = useState(false)
  const [at, setAt] = useState(0), [turn, setTurn] = useState<{ from: number; to: number } | null>(null), [look, setLook] = useState<string | null>(null)
  const shown = useMemo(() => all.filter(c => (!spares || c.count > Math.max(1, c.carried)) && sought(words, c.name, c.card.typeLine, RARITY[c.rarity])), [all, words, spares])
  const book = useMemo(() => pages(shown, order), [shown, order]), last = book.length / 2 - 1
  // A search or a new order opens it at the front again.
  useEffect(() => { setAt(0); setTurn(null) }, [words, order, spares])
  const here = Math.min(turn?.to ?? at, last)
  const go = useCallback((to: number) => {
    const goal = Math.max(0, Math.min(last, to))
    if (goal === here) return
    setTurn({ from: here, to: goal })
    setAt(goal)
  }, [here, last])
  useEffect(() => { if (!turn) return; const t = setTimeout(() => setTurn(null), TURN); return () => clearTimeout(t) }, [turn])
  useEscape(onClose)
  useEffect(() => {
    const f = (e: KeyboardEvent) => { if (e.target instanceof HTMLInputElement) return; if (e.key === 'ArrowRight') go(here + 1); else if (e.key === 'ArrowLeft') go(here - 1) }
    addEventListener('keydown', f)
    return () => removeEventListener('keydown', f)
  }, [go, here])
  const wheeled = useRef(0)
  const wheel = (e: React.WheelEvent) => { if (Math.abs(e.deltaY) < 8 || e.timeStamp - wheeled.current < 160) return; wheeled.current = e.timeStamp; go(here + Math.sign(e.deltaY)) }

  // As large as the window lets the open book be, beside its tabs, its buttons and the card looked at.
  const width = Math.max(70, Math.floor(Math.min((w - 722) / 6, (h - 190) / 3 / 1.3929 - 12, 190)))
  const seen = all.find(c => c.name === look) ?? null, total = all.reduce((n, c) => n + c.count, 0)
  const page = (n: number) => <Pockets page={book[n]} number={n + 1} width={width} chosen={look} onLook={setLook} />
  const back = turn && turn.to < turn.from
  return (
    <div className="sheet binder" role="dialog" aria-label="Your binder">
      <header>
        <h2>Your binder</h2>
        <span className="quiet">{total} cards, {all.length} different, worth <Coins n={player?.worth ?? 0} /></span>
        <input type="search" placeholder="Find by name, type or rarity" value={words} autoFocus onChange={e => setWords(e.target.value)} onKeyDown={e => { if (e.key === 'Escape' && words) { e.stopPropagation(); setWords('') } }} />
        <label>In order of <select value={order} onChange={e => setOrder(e.target.value as Order)}><option value="name">color, by name</option><option value="cost">color, by mana</option><option value="worth">worth</option><option value="newest">newest</option></select></label>
        <label className="tick"><input type="checkbox" checked={spares} onChange={e => setSpares(e.target.checked)} />Spares only</label>
        <button className="close" onClick={onClose}>Close</button>
      </header>
      {error ? <p className="trouble">{error}</p> : !pool ? <p className="trouble">Getting it down from the shelf…</p> : (
        <div className="binder-body">
          <div className="book" onWheel={wheel} style={{ '--pw': `${width * 3 + 56}px`, '--ph': `${Math.round(width * 1.3929) * 3 + 62}px`, '--turn': `${TURN}ms` } as React.CSSProperties}>
            <button className="flip" disabled={here === 0} onClick={() => go(here - 1)} aria-label="Turn back">◀</button>
            <div className="open">
              <div className="leaf left">{page((turn && back ? turn.to : turn ? turn.from : here) * 2)}</div>
              <div className="leaf right">{page((turn && back ? turn.from : here) * 2 + 1)}</div>
              {turn ? (
                <div className={`leaf turning ${back ? 'back' : 'on'}`} key={`${turn.from}-${turn.to}`}>
                  <div className="face front">{page((back ? turn.to : turn.from) * 2 + 1)}</div>
                  <div className="face rear">{page((back ? turn.from : turn.to) * 2)}</div>
                </div>
              ) : null}
              <div className="rings" aria-hidden="true"><i /><i /><i /></div>
              <nav className="tabs" aria-label="Sections">
                {SECTIONS.map((name, s) => {
                  const to = openingOf(book, s)
                  return <button key={name} className={`tab tab-${s}`} disabled={to === null} aria-current={to !== null && book[here * 2]?.section === s ? true : undefined} onClick={() => go(to!)}>{name}</button>
                })}
              </nav>
            </div>
            <button className="flip" disabled={here >= last} onClick={() => go(here + 1)} aria-label="Turn over">▶</button>
            <div className="riffle">
              <input type="range" min={0} max={last} value={here} disabled={last === 0} onChange={e => go(Number(e.target.value))} aria-label="Leaf through" />
              <span>Pages {here * 2 + 1} and {here * 2 + 2} of {book.length}</span>
            </div>
          </div>
          <aside className="look">{seen ? <Look key={seen.name} mine={seen} /> : <p className="quiet">{shown.length ? 'Pick a card to take it out of its pocket.' : 'There is nothing like that in here.'}</p>}</aside>
        </div>
      )}
    </div>
  )
}

function Pockets({ page, number, width, chosen, onLook }: { page: Page | undefined; number: number; width: number; chosen: string | null; onLook: (name: string) => void }) {
  return (
    <div className="pockets">
      {(page?.cards ?? []).map((c, i) => {
        const m = c as Mine | null
        return m ? (
          <button key={m.name} className={`pocket${m.name === chosen ? ' out' : ''}`} style={{ width: width + 8, height: Math.round(width * 1.3929) + 8 }} onClick={() => onLook(m.name)} title={m.name}>
            {m.count > 1 ? <><span className="under" style={{ width, height: Math.round(width * 1.3929) }} /><span className="times">×{m.count}</span></> : null}
            <PixelCard card={m.card} width={width} copy={best(m.copies)} />
            <Mark of={best(m.copies)} />
          </button>
        ) : <span key={i} className="pocket empty" style={{ width: width + 8, height: Math.round(width * 1.3929) + 8 }} />
      })}
      <small>{number}</small>
    </div>
  )
}

/** One card, held up to the light: the best copy of it, or another one picks. */
export function Look({ mine }: { mine: Mine }) {
  const [chosen, choose] = useState<number | null>(null), { pool } = useCards(), copy = mine.copies.find(c => c.id === chosen) ?? best(mine.copies)
  const player = usePlayer(), inDecks = (player?.decks ?? []).filter(d => [...d.main, ...d.sideboard].some(x => x.name === mine.name))
  return (
    <>
      <div className="shown"><PixelCard card={mine.card} width={284} copy={copy} /><Mark of={copy} /></div>
      <Chooser copies={mine.copies} chosen={copy?.id} onChoose={choose} />
      {copy ? <Story of={copy} pool={pool} /> : null}
      {inDecks.length ? <p className="quiet">In {inDecks.map(d => d.name).join(', ')}</p> : null}
    </>
  )
}

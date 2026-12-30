import { useEffect, useLayoutEffect, useMemo, useState, type ReactNode } from 'react'
import { faceOf, prefetchCards, useCard } from '../cards'
import { BASICS, COSTS, countOf, kindsOf, manaValue, moved, pileOf, total, typesOf } from '../siding'
import { useDuel, useDuelActions } from '../store'
import type { DeckEntry } from '../types'
import { Card } from './Card'

interface Told { types: string[]; value: number }
interface Pile { key: string; head: string; cards: { name: string; copy: number }[] }

/**
 * Before the next game: the deck in piles by cost, the sideboard beside it, and below, one of each card the opponent has shown, lands
 * apart. A click moves a copy across. Basic lands are counted, not laid out. Pointed at, a card is shown large.
 */
export function Sideboarding({ seat }: { seat: number }) {
  const status = useDuel((s) => s.status)
  const actions = useDuelActions()
  const me = status?.seats[seat]
  const them = status?.seats[1 - seat]
  const [lists, setLists] = useState<[DeckEntry[], DeckEntry[]]>([me?.main ?? [], me?.sideboard ?? []])
  const [error, setError] = useState<string | null>(null)
  const [look, setLook] = useState<{ name: string; west: boolean } | null>(null)
  const [told, setTold] = useState<Record<string, Told>>({})
  const { w, h } = useSize()
  const [main, side] = lists
  const seen = useMemo(() => them?.seen ?? [], [them])
  const names = useMemo(() => [...new Set([...(me?.main ?? []), ...(me?.sideboard ?? [])].map((x) => x.name).concat(seen))], [me, seen])
  useLayoutEffect(() => prefetchCards(names), [names])
  if (!me || !status) return null
  const last = status.games.at(-1)
  const of = (name: string): Told => told[name] ?? { types: [], value: 0 }
  const spells = (list: DeckEntry[]) => list.filter((x) => !BASICS.has(x.name)).sort((a, b) => of(a.name).value - of(b.name).value || a.name.localeCompare(b.name))
  const copies = (list: DeckEntry[]) => list.flatMap((x) => Array.from({ length: x.count }, (_, copy) => ({ name: x.name, copy })))
  const byCost: Pile[] = COSTS.map((head, i) => ({ key: head, head, cards: copies(spells(main).filter((x) => pileOf(of(x.name).types, of(x.name).value) === i)) })).filter((p, i) => i < 6 || p.cards.length)
  const basics = [...BASICS].filter((b) => names.includes(b))
  const move = (name: string, out: boolean) => { setError(null); setLook(null); setLists(([m, s]) => { if (out) return moved(name, m, s); const [from, to] = moved(name, s, m); return [to, from] }) }
  const submit = async () => setError(await actions.transport.submitDeck(main, side))
  const onLook = (name: string | null, x = 0) => setLook(name ? { name, west: x > w / 2 } : null)

  // The room there is: the deck above, with the sideboard at its right, and what the opponent showed in a row below.
  const shown = seen.length ? Math.round(Math.min(230, h * 0.23)) : 0
  const upper = h - 116 - (shown ? shown + 42 : 0)
  const aside = Math.max(230, Math.round(w * 0.24)), wide = w - 48 - aside - 24 - (basics.length > 3 ? 176 : basics.length ? 106 : 0)
  const width = Math.floor(Math.max(74, Math.min(168, wide / byCost.length - 10, upper * 0.4)))
  const small = Math.floor(Math.min(width, (aside - 34) / 2))
  const seenWidth = Math.floor(Math.min((shown - 8) * 63 / 88, Math.max(54, (w - 60) / Math.max(1, seen.length) - 8)))
  return (
    <div className="modal-backdrop"><div className="sideboarding" role="dialog" aria-label="Sideboarding">
      {names.map((n) => <Tell key={n} name={n} onTold={(t) => setTold((all) => ({ ...all, [n]: t }))} />)}
      <header>
        <div>
          {/* (By now the number is the coming game's.) */}
          <div className="modal-title">Before game {status.gameNumber}</div>
          <div className="siding-last">{last ? `${last.winnerSeat == null ? 'Nobody' : last.winnerSeat === seat ? 'You' : them?.name} won the last game: ${last.reason}. It stands at ${status.score[seat]}\u2013${status.score[1 - seat]}. ` : ''}Click a card to move it between your deck and the sideboard.</div>
        </div>
        {error ? <div className="error-text">{error}</div> : null}
        <button onClick={() => { setLists([me.main, me.sideboard]); setError(null) }}>As in the last game</button>
        <button className="primary" disabled={me.submitted} onClick={() => void submit()}>{me.submitted ? 'The next game begins\u2026' : 'Ready'}</button>
      </header>
      <div className="siding-decks" style={{ height: upper }}>
        <section className="siding-main" aria-label="Your deck">
          <h4>Your deck <b>{total(main)}</b><span>{kindsOf(main.map((x) => ({ types: BASICS.has(x.name) ? ['Land'] : of(x.name).types, count: x.count }))).join(', ')}</span></h4>
          <div className="siding-row">
            <Piles piles={byCost} width={width} high={upper - 44} across={wide} onPick={(n) => move(n, true)} onLook={onLook} />
            {basics.length ? (
              <div className={`siding-basics${basics.length > 3 ? ' two' : ''}`} role="group" aria-label="Basic lands">
                {basics.map((b) => (
                  <div key={b}><span data-card={b}><Card cardName={b} width={70} /></span>
                    <span className="siding-count"><button aria-label={`One ${b} less`} disabled={!countOf(main, b)} onClick={() => move(b, true)}>−</button><b>{countOf(main, b)}</b><button aria-label={`One ${b} more`} disabled={!countOf(side, b)} onClick={() => move(b, false)}>+</button></span></div>
                ))}
              </div>
            ) : null}
          </div>
        </section>
        <section className="siding-side" style={{ width: aside }} aria-label="Sideboard">
          <h4>Sideboard <b>{total(spells(side))}</b></h4>
          <Piles piles={[{ key: 'side', head: '', cards: copies(spells(side)) }]} width={small} high={upper - 44} across={aside - 24} onPick={(n) => move(n, false)} onLook={onLook} />
        </section>
      </div>
      {seen.length ? (
        <section className="siding-seen" aria-label={`What ${them?.name} has shown`}>
          <h4>What you have seen of {them?.name}’s deck <b>{seen.length}</b></h4>
          <div>{[...seen].sort((a, b) => of(a).value - of(b).value || a.localeCompare(b)).map((n) => <One key={n} name={n} width={seenWidth} onLook={onLook} />)}</div>
        </section>
      ) : null}
      {look ? <div className={`siding-look ${look.west ? 'west' : 'east'}`}><Card cardName={look.name} width={Math.min(330, h * 0.4)} /></div> : null}
    </div></div>
  )
}

/** Tells, once the catalog has a card, what kind it is and what it costs. */
function Tell({ name, onTold }: { name: string; onTold: (t: Told) => void }) {
  const entry = useCard(name), face = faceOf(entry)
  useEffect(() => { if (face) onTold({ types: typesOf(face.typeLine), value: manaValue(face.manaCost) }) /* eslint-disable-next-line react-hooks/exhaustive-deps */ }, [face])
  return null
}

function One({ name, width, onPick, onLook, top }: { name: string; width: number; onPick?: (name: string) => void; onLook: (name: string | null, x?: number) => void; top?: number }) {
  const inside: ReactNode = <Card cardName={name} width={width} />, how = { 'data-card': name, className: 'siding-one', style: { width, top }, onPointerEnter: (e: { clientX: number }) => onLook(name, e.clientX), onPointerLeave: () => onLook(null) }
  return onPick ? <button {...how} aria-label={name} onClick={() => onPick(name)}>{inside}</button> : <span {...how}>{inside}</span>
}

/** Piles side by side, each card showing its head from under the next; one too long for the height goes on beside itself, and only when there is no more room for that do they close up. */
function Piles({ piles, width, high, across, onPick, onLook }: { piles: Pile[]; width: number; high: number; across: number; onPick: (name: string) => void; onLook: (name: string | null, x?: number) => void }) {
  const head = piles.some((p) => p.head) ? 22 : 0, room = high - head - width * 88 / 63
  let step = width * 0.142 + 3
  const fits = () => 1 + Math.max(0, Math.floor(room / step)), columns = () => piles.reduce((n, p) => n + Math.max(1, Math.ceil(p.cards.length / fits())), 0)
  while (step > 3 && columns() * (width + 10) > across && columns() > piles.length - (head ? 0 : 1)) step--
  const most = fits()
  return (
    <div className="siding-piles" style={{ height: high }}>
      {piles.flatMap((p) => Array.from({ length: Math.max(1, Math.ceil(p.cards.length / most)) }, (_, c) => (
        <div key={`${p.key}/${c}`} className="siding-pile" style={{ width }}>
          {head ? <span className="siding-head">{c ? '' : <>{p.head}<b>{p.cards.length || ''}</b></>}</span> : null}
          {p.cards.slice(c * most, (c + 1) * most).map((x, i) => <One key={`${x.name}/${x.copy}`} name={x.name} width={width} top={head + i * step} onPick={onPick} onLook={onLook} />)}
        </div>
      )))}
    </div>
  )
}

function useSize() {
  const [size, set] = useState({ w: window.innerWidth, h: window.innerHeight })
  useEffect(() => {
    const f = () => set({ w: window.innerWidth, h: window.innerHeight })
    window.addEventListener('resize', f)
    return () => window.removeEventListener('resize', f)
  }, [])
  return size
}

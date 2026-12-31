import { type CSSProperties, useEffect, useMemo, useRef, useState, useSyncExternalStore } from 'react'
import { useWindow } from '../../cards/hooks.ts'
import { SECTIONS } from '../../cards/binder.ts'
import { type DraftView, type DrafterView, hall } from '../../draft/api.ts'
import { drafter } from '../../draft/cast.ts'
import { byColor } from '../../draft/piles.ts'
import { settings } from '../../settings.ts'
import type { Pool } from '@duel/decks/pool'
import { kindsOf } from '@duel/duel/siding'
import { Face, type Look, OneCard, Piles, type Tile, useTiles } from './parts.tsx'

/** One as large as this can be read as it is. */
const NOTHING: Look = () => {}
const MOODS = ['Grumbling', 'Unmoved', 'Content', 'Delighted']

/** Where the seven sit, from the player's left round to their right: across, from 0 to 1, and how far down the bend of the table. */
const SEATS = Array.from({ length: 7 }, (_, i) => { const a = Math.PI * (0.94 - i * 0.88 / 6); return { x: 0.5 + Math.cos(a) * 0.46, y: 1 - Math.sin(a) } })

/** Picking: the seven across the table, the pack fanned out before one, and below it what one has. */
export function DraftTable({ view, pool, busy, onPick, onLook, noise }: { view: DraftView; pool: Pool | null; busy: boolean; onPick: (name: string) => void; onLook: Look; noise: (name: string, force?: number) => void }) {
  const { w, h } = useWindow(), pack = useTiles(view.pack, pool, true), mine = useTiles(view.pool, pool), [held, setHeld] = useState<number | null>(null), [going, setGoing] = useState<number | null>(null)
  const { oneClick } = useSyncExternalStore(settings.subscribe, settings.get)
  const turn = `${view.round}/${view.pick}`, last = useRef(turn)
  useEffect(() => { if (last.current !== turn) { last.current = turn; noise('cardsPass') } setHeld(null); setGoing(null); onLook(null) }, [turn, noise, onLook])
  // A card lifted by a first click is put down again if from now on a click takes one.
  useEffect(() => { if (oneClick) setHeld(null) }, [oneClick])
  // One that couldn't be taken after all comes back.
  useEffect(() => { if (!busy) setGoing(null) }, [busy])
  const take = (t: Tile) => { if (busy || going !== null) return; setGoing(t.at); onLook(null); noise('cardSlide'); onPick(t.name) }

  const said = useSaying(view), folk = Math.min(264, Math.round(h * 0.19)), scale = folk < 220 ? 4 : 6
  const below = Math.round(h * 0.3), mid = h - 56 - folk - below - 40, n = pack.length
  // As large as they will go, in one row or in two alike. A whole pack lies in two if that costs little: one row right across a wide window leaves the few cards below it looking lost.
  const fit = (rows: number) => Math.min(270, (w - 70) / Math.ceil(n / rows) - 12, ((mid - 26) / rows - 8) * 63 / 88), rows = n && fit(1) * (n > 9 ? 0.8 : 1) >= fit(2) ? 1 : 2, width = Math.floor(fit(rows)), across = Math.ceil(n / rows)
  // What one doesn't mean to play is laid aside by a click, and taken back by another.
  const [aside, setAside] = useState<ReadonlySet<number>>(() => new Set(view.aside)), main = useMemo(() => mine.filter(t => !aside.has(t.at)), [mine, aside]), left = useMemo(() => mine.filter(t => aside.has(t.at)), [mine, aside])
  const lay = (t: Tile) => { const now = new Set(aside); if (!now.delete(t.at)) now.add(t.at); setAside(now); noise('cardSlide'); onLook(null); hall.aside([...now]).catch(() => {}) }
  const piles = useMemo(() => byColor(main).map(p => ({ key: p.section, cards: p.cards })), [main]), offside = useMemo(() => byColor(left).flatMap(p => p.cards), [left])
  const small = Math.min(160, Math.floor((below - 30) * 0.44)), sideWide = Math.max(small + 12, Math.min(Math.round(w * 0.3), Math.ceil(left.length / 5) * (small + 10)))
  return (
    <div className="at-draft">
      <div className="folk" style={{ height: folk }}>
        {view.table.slice(1).map((d, i) => <Seat key={d.seat} who={d} at={SEATS[i]} scale={scale} high={folk} say={said?.seat === d.seat ? said.text : null} />)}
      </div>
      <div className="wood" style={{ top: 56 + folk * 0.6, borderRadius: `50% 50% 0 0 / ${Math.round(folk * 1.08)}px ${Math.round(folk * 1.08)}px 0 0` }} />
      {/* What each has before them: the pack that has just come round, and what they have taken. */}
      <div className="before-them" style={{ height: folk }} aria-hidden="true">
        {SEATS.map((s, i) => <span key={i} style={{ left: `${s.x * 100}%`, top: folk * (0.68 + s.y * 0.42) }}><i key={turn} className={view.left ? 'left' : 'right'} />{view.table[i + 1].picks ? <b style={{ height: 4 + view.table[i + 1].picks * 0.8 }} /> : null}</span>)}
      </div>
      <p className="which">{view.packs[view.round - 1]}, {view.atOnce > 1 ? `packs ${view.round * 2 - 1} and ${view.round * 2} of ${view.packs.length * 2}` : `pack ${view.round} of ${view.packs.length}`} <b>pick {view.pick}</b> <span>{view.left ? '\u2190 passing left' : 'passing right \u2192'}</span></p>
      <div key={turn} className={`fan ${view.left ? 'from-right' : 'from-left'}`} style={{ height: mid }}>
        {Array.from({ length: rows }, (_, r) => (
          <div key={r} className="fan-row" style={{ gap: 12 }}>
            {pack.slice(r * across, (r + 1) * across).map((t, i, row) => {
              const lean = (i - (row.length - 1) / 2) / Math.max(4, row.length)
              return (
                <OneCard key={t.at} tile={t} width={width} onLook={width < 185 ? onLook : NOTHING} onClick={() => (oneClick || held === t.at ? take(t) : (setHeld(t.at), noise('cardTurn', 2)))}
                  className={`${held === t.at ? 'held' : ''}${going === t.at ? ' going' : going !== null ? ' staying' : ''}`} style={{ '--lean': `${lean * 5}deg`, '--dip': `${lean * lean * 34}px` } as CSSProperties}>
                  {held === t.at && going === null ? <span className="take">Take it</span> : null}
                </OneCard>
              )
            })}
          </div>
        ))}
      </div>
      <div className="pool" style={{ height: below }}>
        {mine.length ? (
          <>
            <section aria-label="Your deck so far">
              <h4>Deck <b>{main.length}</b><span>{kindsOf(main).join(', ')}</span></h4>
              <Piles piles={piles} width={small} high={below - 42} across={w - 90 - sideWide} gap={16} onClick={lay} onLook={onLook} heads={(k, c) => <><span>{SECTIONS[k as number]}</span><b>{c.length}</b></>} />
            </section>
            <section className="offside" style={{ width: sideWide }} aria-label="Sideboard">
              <h4>Sideboard <b>{left.length}</b></h4>
              {left.length ? <Piles piles={[{ key: 0, cards: offside }]} width={small} high={below - 42} across={sideWide} gap={10} onClick={lay} onLook={onLook} /> : <p className="quiet">Click a card of your deck to lay it aside here, and again to take it back.</p>}
            </section>
          </>
        )
          : <p className="quiet">What you pick is laid here, by color and cost. {oneClick ? 'Click a card to take it.' : 'Click a card to lift it, and again to take it.'} Nobody’s in a hurry.</p>}
      </div>
    </div>
  )
}

function Seat({ who, at, scale, high, say }: { who: DrafterView; at: { x: number; y: number }; scale: number; high: number; say: string | null }) {
  const side = at.x < 0.3 ? 'quarter' : at.x > 0.7 ? 'quarter' : 'front'
  return (
    <figure className={`seat mood-${who.mood}`} style={{ left: `${at.x * 100}%`, top: at.y * high * 0.42, '--by': `${scale * 9}px` } as CSSProperties} title={`${who.name}. ${who.habit} ${MOODS[who.mood]}.`}>
      <figcaption>{who.name}</figcaption>
      <Face name={who.name} view={side} flip={at.x > 0.7} scale={scale} />
      <span className="mood" aria-label={MOODS[who.mood]} />
      {say ? <blockquote key={say} className={at.x > 0.6 ? 'west' : ''}>{say}</blockquote> : null}
    </figure>
  )
}

/** Now and then somebody says what they think of what they were passed; more often if they think something of it. */
function useSaying(view: DraftView): { seat: number; text: string } | null {
  const [said, setSaid] = useState<{ seat: number; text: string } | null>(null), turn = `${view.round}/${view.pick}`, before = useRef(new Set<string>())
  useEffect(() => {
    if (view.pick === 1 && view.round === 1) return
    const moved = view.table.filter(d => !d.you && (d.mood === 3 || d.mood === 0))
    setSaid(null)
    if (!moved.length || Math.random() > 0.55) return
    const d = moved[Math.floor(Math.random() * moved.length)], who = drafter(d.name), lines = (d.mood === 3 ? who.glad : who.sad).filter(l => !before.current.has(l) || l.length < 4)
    if (!lines.length) return
    const text = lines[Math.floor(Math.random() * lines.length)]
    before.current.add(text)
    const a = setTimeout(() => setSaid({ seat: d.seat, text }), 420), b = setTimeout(() => setSaid(null), 5200)
    return () => { clearTimeout(a); clearTimeout(b) }
    // Once to a pick.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [turn])
  return said
}

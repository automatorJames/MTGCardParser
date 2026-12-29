import { type CSSProperties, type PointerEvent, useCallback, useEffect, useRef, useState } from 'react'
import { Confetti, Fuller } from '../../cards/Cheer.tsx'
import { useCards, useEscape, useWindow } from '../../cards/hooks.ts'
import { need, pocketOf } from '../../cards/lacks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'

import { hall, type OpenedView } from '../../draft/api.ts'
import { drawPack, PACK_H, PACK_W, ROOM } from '../../draft/wrapper.ts'
import { useWrapper } from './PackPicture.tsx'
import './packs.css'

/** A pack to be opened, by its number; or loose cards that are bought already, which only want turning over. */
export interface ToOpen { key: string; set: string; name: string; cards: number; pack?: number; loose?: OpenedView }
type Noise = (name: string, force?: number) => void

const RARE = 2
/** What there is to say once all are turned, by how it went. */
const WORDS = {
  grand: ['Sit down a moment. Breathe.', 'Somebody\u2019s going to want to hear about this.', 'Don\u2019t bend it. Don\u2019t even look at it too hard.'],
  good: ['Not bad at all.', 'That one\u2019s going in the front of the album.', 'You can still smell the ink.'],
  poor: ['Well. The wrapper was nice.', 'They can\u2019t all be dragons.', 'Somewhere, somebody is one card short of these.'],
}

/** A pack in one's hands: torn across the top by dragging, and then its cards turned over one at a time, the best last. */
export function Opening({ set, name, cards: count, pack, loose, left, noise, onOpened, onNext, onDone }: ToOpen & { left: number; noise: Noise; onOpened: (o: OpenedView) => void; onNext: () => void; onDone: () => void }) {
  const [opened, setOpened] = useState<OpenedView | null>(loose ?? null), [turned, setTurned] = useState(0), [trouble, setTrouble] = useState<string | null>(null)
  const { pool, values } = useCards(), { w, h } = useWindow(), told = useRef(onOpened), stack = useRef<HTMLButtonElement>(null)
  told.current = onOpened
  useEffect(() => { if (loose) told.current(loose) }, [loose])
  const tornOpen = useCallback(async () => {
    try { const o = await hall.open(pack!); setOpened(o); told.current(o) } catch (e) { setTrouble((e as Error).message) }
  }, [pack])
  // One that fills an empty pocket is cheered, once if there are two of it.
  const isNew = (i: number) => { const c = opened!.cards[i]; return !!need(opened!.had ?? null, c.name, c.set) && opened!.cards.findIndex(o => o.name === c.name) === i }
  const cards = opened?.cards ?? [], done = !!opened && turned >= cards.length
  const turn = () => {
    const c = opened?.cards[turned]
    if (!c) return
    const dear = (values?.get(c.name)?.price ?? 0) >= 400
    noise('cardTurn', turned % 5)
    if (c.rarity || c.foil) noise('cardFine', dear ? 3 : c.rarity === RARE || c.foil ? 2 : 1)
    else if (isNew(turned)) noise('cardFine', 1)
    setTurned(turned + 1)
  }
  // What the clock and the keys call: always the latest of it, as this is drawn anew several times a second.
  const next = useRef(turn)
  next.current = turn
  // All at once but for the last, which is worth a moment.
  const [rushing, setRushing] = useState(false)
  useEffect(() => {
    if (!rushing || !opened) return
    if (turned >= cards.length - 1) { setRushing(false); return }
    const t = setTimeout(() => next.current(), 85)
    return () => clearTimeout(t)
  }, [rushing, opened, turned, cards.length])
  useEffect(() => {
    if (!opened || done) return
    const f = (e: KeyboardEvent) => { if ((e.key === ' ' || e.key === 'Enter') && !e.repeat) { e.preventDefault(); next.current() } }
    addEventListener('keydown', f)
    return () => removeEventListener('keydown', f)
  }, [opened, done])
  useEscape(() => { if (!opened || done) onDone(); else setTurned(cards.length) })

  // The last has a place of its own, and a larger one, if it is a real pack.
  const grand = count > 4, small = grand ? count - 1 : count, across = grand ? Math.ceil(small / (small > 8 ? 2 : 1)) : small, rows = Math.ceil(small / across)
  const under = 272, big = grand ? Math.min(300, Math.floor((h - under - 60) / 1.4), Math.floor(w * 0.2)) : 0
  const width = Math.min(grand ? 170 : 240, Math.floor((w - big - 90) / across) - 10, Math.floor((h - under - 40) / rows / 1.4) - 8), high = width * 88 / 63
  const across2 = across * (width + 10), x0 = Math.round((w - across2 - (grand ? big + 40 : 0)) / 2), y0 = Math.max(24, Math.round((h - under - rows * (high + 10)) / 2) + 6)
  const place = (i: number) => (grand && i === count - 1 ? { x: x0 + across2 + 40, y: Math.round(y0 + (rows * (high + 10) - big * 88 / 63) / 2), w: big } : { x: x0 + (i % across) * (width + 10), y: y0 + Math.floor(i / across) * (high + 10), w: width })
  const from = { x: w / 2 - width / 2, y: h - high - 26 }, last = grand && turned === cards.length - 1, best = opened ? Math.max(...opened.cards.map(c => values?.get(c.name)?.price ?? 0)) : 0
  const says = best >= 400 ? WORDS.grand : opened && opened.worth > 1.1 * (opened.packs.shelf.find(o => o.set === set)?.price ?? 0) ? WORDS.good : WORDS.poor

  return (
    <div className="sheet opening" role="dialog" aria-label={`A pack of ${name}`}>
      {!opened ? <Tear set={set} name={name} cards={count} noise={noise} onTorn={tornOpen} scale={Math.max(2, Math.min(4, Math.floor((h - 190) / (PACK_H + ROOM.y))))} /> : null}
      {!opened && !trouble ? <><p className="tear-hint">Tear it across the top</p><button className="close away" onClick={onDone}>Not yet</button></> : null}
      {trouble ? <div className="trouble"><p>{trouble}</p><button onClick={onDone}>Oh</button></div> : null}
      {opened ? (
        <>
          {cards.map((c, i) => {
            const at = place(i), card = pool?.byName.get(c.name)
            return i < turned && card ? (
              <div key={i} className={`turned r${c.rarity}${c.rarity === RARE ? ' fine' : ''}${(values?.get(c.name)?.price ?? 0) >= 400 ? ' dear' : ''}${isNew(i) ? ' missed' : ''}`} style={{ left: at.x, top: at.y, width: at.w, '--dx': `${from.x - at.x}px`, '--dy': `${from.y - at.y}px`, '--k': width / at.w, '--grown': Math.max(1.32, 300 / at.w), '--from': grand && i === count - 1 ? '100% 50%' : `${across > 1 ? ((i % across) / (across - 1)) * 100 : 50}% ${rows > 1 ? (Math.floor(i / across) / (rows - 1)) * 100 : 50}%` } as CSSProperties}>
                <div className="flipper"><div className="obverse"><PixelCard card={card} width={at.w} offered={opened.cards.findIndex(o => o.name === c.name) === i ? c.set : undefined} had={opened.had} />{c.foil ? <span className="foil" /> : null}</div><div className="reverse"><i className="back" /></div></div>

                {isNew(i) ? <Confetti rarity={rushing ? 0 : c.rarity} /> : null}
                {c.foil ? <span className="shines">Foil</span> : null}
              </div>
            ) : <div key={i} className="slot" style={{ left: at.x, top: at.y, width: at.w, height: at.w * 88 / 63 }} />
          })}
          {!done ? (
            <button ref={stack} className={`stack${last && cards.at(-1)!.rarity === RARE ? ' ready' : ''}`} autoFocus style={{ left: from.x, top: from.y, width, height: high }} onClick={turn} aria-label="Turn over the next card">
              {Array.from({ length: Math.min(5, cards.length - turned) }, (_, i) => <i key={i} className="back" style={{ translate: `${i * -1.5}px ${i * -2.5}px` }} />)}
            </button>
          ) : null}
          <footer style={{ height: under - 40, '--by': `${width / 2 + 24}px` } as React.CSSProperties}>
            {!done ? (
              <><span className="count">{last ? 'The last one' : `${cards.length - turned} to turn`}</span>{!last && cards.length - turned > 2 ? <button onClick={() => setRushing(true)}>Turn all but the last</button> : null}</>
            ) : (
              <div className="tally">
                <p className="word">{says[(opened.worth + cards.length) % says.length]}</p>
                <p>Worth <Coins n={opened.worth} /> in all{opened.new.length ? `, and ${opened.new.length === 1 ? 'one is' : `${opened.new.length} are`} new to you` : ''}.</p>
                <Fuller set={set} came={cards.filter((c, i) => pocketOf(c.set) === pocketOf(set) && isNew(i)).length} />
                <p className="where">They go into your album. To play with them, put them in your deck: press Decks at the top of the screen.</p>
                <p className="buttons">{left > 0 ? <button className="go" onClick={onNext}>Another one ({left})</button> : null}<button className={left > 0 ? '' : 'go'} autoFocus onClick={onDone}>Put them in the album</button></p>
              </div>
            )}
          </footer>
        </>
      ) : null}
    </div>
  )
}

/** The pack itself. It tears from wherever one takes hold of it, to the other side; a key does it too. */
function Tear({ set, name, cards, scale, noise, onTorn }: { set: string; name: string; cards: number; scale: number; noise: Noise; onTorn: () => void }) {
  const canvas = useRef<HTMLCanvasElement>(null), pack = useRef<HTMLCanvasElement | null>(null)
  const state = useRef({ open: 0, way: 1 as 1 | -1, off: 0, held: null as number | null, tooth: 0, done: false })
  const draw = useCallback(() => { const g = canvas.current?.getContext('2d'), s = state.current; if (g && pack.current) drawPack(g, pack.current, s.open, s.way, s.off) }, [])
  useWrapper(set, name, cards, p => { pack.current = p; draw() })
  const live = useRef(true)
  useEffect(() => { live.current = true; return () => { live.current = false } }, [])

  const tear = (to: number) => {
    const s = state.current
    if (s.done || to <= s.open) return
    s.open = Math.min(1, to)
    const tooth = Math.floor(s.open * 26)
    if (tooth > s.tooth) { s.tooth = tooth; noise('packTear', s.open) }
    draw()
    if (s.open < 1) return
    s.done = true
    noise('packOpen')
    onTorn()
    const t0 = performance.now(), fall = (t: number) => { if (!live.current) return; s.off = Math.min(1, (t - t0) / 420); draw(); if (s.off < 1) requestAnimationFrame(fall) }
    requestAnimationFrame(fall)
  }
  const across = (e: PointerEvent) => { const r = canvas.current!.getBoundingClientRect(); return (e.clientX - r.left) / scale - ROOM.x }
  const down = (e: PointerEvent<HTMLCanvasElement>) => {
    const r = canvas.current!.getBoundingClientRect(), x = across(e), y = (e.clientY - r.top) / scale - ROOM.y, s = state.current
    if (y < -16 || y > 46 || x < -14 || x > PACK_W + 14 || s.done) return
    if (!s.open) s.way = x < PACK_W / 2 ? 1 : -1
    s.held = x
    e.currentTarget.setPointerCapture(e.pointerId)
  }
  const move = (e: PointerEvent) => {
    const s = state.current
    if (s.held === null) return
    const gone = s.way > 0 ? across(e) : PACK_W - across(e)
    // The last bit goes by itself.
    tear(gone > PACK_W * 0.9 ? 1 : gone / PACK_W)
  }
  const byKey = () => { const t0 = performance.now(), go = (t: number) => { if (!live.current || state.current.done) return; tear((t - t0) / 700); requestAnimationFrame(go) }; requestAnimationFrame(go) }
  return (
    <canvas ref={canvas} className="tear" width={PACK_W + ROOM.x * 2} height={PACK_H + ROOM.y} style={{ width: (PACK_W + ROOM.x * 2) * scale, height: (PACK_H + ROOM.y) * scale }} tabIndex={0} role="button" aria-label={`Tear open the pack of ${name}`}
      onPointerDown={down} onPointerMove={move} onPointerUp={() => { state.current.held = null }} onKeyDown={e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); byKey() } }} />
  )
}

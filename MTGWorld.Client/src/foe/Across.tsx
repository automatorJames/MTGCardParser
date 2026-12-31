import { useEffect, useMemo, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { useDuel } from '@duel/duel'
import { beastOf } from '../art/bestiary.ts'
import { Across as Mind, type Told } from './act.ts'
import { Figure } from './figure.ts'
import { glimpse } from './mood.ts'
import { faceOf } from './sitters.ts'
import './across.css'

// Whoever one plays, in pixels, at the far side of the table: standing on their own half of it, under the cards, which always have the
// room first. Where the cards leave none it stands smaller, or elsewhere, and says nothing where there is no room for words.

interface Rect { left: number; top: number; right: number; bottom: number }
const meet = (a: Rect, b: Rect) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom
const EDGE = 8, WORDS = { w: 178, line: 19, pad: 16 }
interface Seat { scale: number; left: number; top: number; at: number }

/** What is on its half of the table, relative to that. */
function things(field: HTMLElement): Rect[] {
  const f = field.getBoundingClientRect()
  return [...field.querySelectorAll('.bf-row .card, .bf-may-play-corner, .bf-spread i, .bf-spread b')].map(el => { const r = el.getBoundingClientRect(); return { left: r.left - f.left - 6, top: r.top - f.top - 6, right: r.right - f.left + 6, bottom: r.bottom - f.top + 6 } })
}

/** The best place there is: as large as may be, and rather in the far corner. If it has one that will do, it stays there. */
function find(figure: Figure, field: HTMLElement, was: Seat | null, grow: boolean): Seat {
  const w = field.clientWidth, h = field.clientHeight, all = things(field), usual = figure.tall <= 34 ? 4 : figure.tall <= 62 ? 3 : 2
  const free = (s: Seat) => { const wide = figure.wide * s.scale, tall = figure.tall * s.scale, x = s.left + ((figure.w - figure.wide) / 2) * s.scale, y = s.top + (figure.h - figure.tall) * s.scale, r = { left: x, top: y, right: x + wide, bottom: y + tall }; return r.right <= w && r.bottom <= h && !all.some(o => meet(o, r)) }
  const seats = (scale: number): Seat[] => {
    const pw = figure.w * scale, ph = figure.h * scale, inset = ((figure.w - figure.wide) / 2) * scale
    return [EDGE + 6 - inset, w * 0.12 - inset].flatMap((left, i) => [Math.max(EDGE, h * 0.5 - ph * 0.62), h - ph - 14, EDGE - 4].map((top, j) => ({ scale, left: Math.round(left), top: Math.round(top), at: i * 3 + j }))).filter(s => s.left + pw <= w)
  }
  if (was && !grow && free({ ...was })) return was
  // A person's finer pixels stay whole at even sizes.
  for (let scale = usual; scale >= 1; scale -= figure.fine) for (const s of seats(scale)) if (free(s)) return s
  return seats(Math.min(2, usual))[0] ?? { scale: 1, left: EDGE, top: EDGE, at: 0 }
}

export function Across({ name, life, yours }: { name: string; life?: number; yours?: number }) {
  const view = useDuel(s => s.view), asked = useDuel(s => !!s.prompt), face = useMemo(() => faceOf(name), [name])
  const figure = useMemo(() => new Figure(face), [face]), mind = useMemo(() => new Mind({ look: face.look, flies: beastOf(face.look)?.flies, mute: face.mute, life, yours }), [face, life, yours])
  // It moves from the table to over the table's dimmed picture as the duel ends, so it stands in an element of its own.
  const [place] = useState(() => { const el = document.createElement('div'); el.className = 'across'; el.setAttribute('aria-hidden', 'true'); return el })
  const holder = useRef<HTMLDivElement>(null), seat = useRef<Seat | null>(null), [told, setTold] = useState<(Told & { side: Rect }) | null>(null), over = !!view?.over, turn = view?.turn

  useEffect(() => () => place.remove(), [place])
  useEffect(() => { holder.current?.prepend(figure.canvas); return () => figure.canvas.remove() }, [figure])
  useEffect(() => { if (view) mind.look(glimpse(view, asked), performance.now() / 1000) }, [view, asked, mind])

  // Where there is room, looked for again whenever something on the table may have moved.
  useEffect(() => {
    const field = document.querySelector<HTMLElement>('.battlefield.opponent')
    if (!field || over) return
    if (place.parentElement !== field) field.append(place)
    let last = turn
    const sit = () => {
      const s = find(figure, field, seat.current, last !== seatTurn.current)
      seatTurn.current = last
      seat.current = s
      Object.assign(place.style, { left: `${s.left}px`, top: `${s.top}px`, width: `${figure.w * s.scale}px`, height: `${figure.h * s.scale}px` })
      last = turn
    }
    sit()
    // Once more when the cards have come to rest.
    const settled = setTimeout(sit, 260), watch = new ResizeObserver(sit)
    watch.observe(field)
    return () => { clearTimeout(settled); watch.disconnect() }
  }, [view, figure, place, over, turn])
  const seatTurn = useRef<number | undefined>(undefined)

  // For its farewell it stands over the dimmed table, unless what is said there is in the way.
  useEffect(() => {
    if (!over) return
    const field = document.querySelector<HTMLElement>('.battlefield.opponent'), root = field?.closest<HTMLElement>('.duel')
    if (!field || !root) return
    const raise = () => {
      const r = place.getBoundingClientRect(), modal = root.querySelector('.modal')?.getBoundingClientRect()
      if (!modal || meet(modal, r) || place.parentElement === root) return
      const base = root.getBoundingClientRect()
      place.classList.add('raised')
      Object.assign(place.style, { left: `${r.left - base.left}px`, top: `${r.top - base.top}px`, clipPath: `inset(-200px -400px -200px ${Math.max(0, field.getBoundingClientRect().left - r.left)}px)` })
      root.append(place)
    }
    const t = setInterval(raise, 150)
    return () => { clearInterval(t); place.classList.remove('raised'); place.style.clipPath = '' }
  }, [over, place])

  useEffect(() => {
    let said: Told | null = null
    const tick = () => {
      if (document.hidden) return
      figure.draw(mind.pose(performance.now() / 1000))
      if (mind.told === said) return
      said = mind.told
      setTold(said && seat.current ? room(said, figure, place, seat.current) : null)
    }
    tick()
    const t = setInterval(tick, 60)
    return () => clearInterval(t)
  }, [figure, mind, place])

  return createPortal(<div ref={holder} className="across-body">{told && <p className="across-says" style={{ left: told.side.left, top: told.side.top, width: 'max-content', maxWidth: WORDS.w }}>{told.text}</p>}</div>, place)
}

/** Words with room for them, to the right of the head or under the feet; or nothing, where there is none. */
function room(told: Told, figure: Figure, place: HTMLElement, s: Seat): (Told & { side: Rect }) | null {
  const field = place.parentElement
  if (!field) return null
  const base = field.getBoundingClientRect(), own = place.getBoundingClientRect(), lines = Math.ceil(told.text.length / 21), h = lines * WORDS.line + WORDS.pad, w = lines > 1 ? WORDS.w : told.text.length * 8 + 24
  const raised = place.classList.contains('raised'), modal = raised ? field.querySelector('.modal')?.getBoundingClientRect() : null
  const all = raised ? (modal ? [{ left: modal.left - base.left, top: modal.top - base.top, right: modal.right - base.left, bottom: modal.bottom - base.top }] : []) : things(field)
  const x = own.left - base.left, y = own.top - base.top, inset = ((figure.w - figure.wide) / 2) * s.scale
  for (const [left, top] of [[figure.w * s.scale - inset + 4, (figure.h - figure.tall) * s.scale - 6], [inset, figure.h * s.scale + 6], [figure.w * s.scale - inset + 4, figure.h * s.scale * 0.45]]) {
    const r = { left: x + left, top: y + top, right: x + left + w, bottom: y + top + h }
    if (r.top >= 0 && r.right <= base.width && r.bottom <= base.height && !all.some(o => meet(o, r))) return { ...told, side: { left, top, right: 0, bottom: 0 } }
  }
  return null
}

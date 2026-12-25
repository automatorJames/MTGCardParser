import { useEffect, useMemo, useRef, useState } from 'react'
import { HAND, LEAN, paintLean, paintRobe, ROBE } from '../../art/judge.ts'
import { flawOf } from '../../cards/copies/flaws.ts'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { type Duel, world } from '../../cards/world.ts'
import { hash2 } from '../../world/rng.ts'
import { steps } from './lines.ts'
import { Hearing } from './sounds.ts'
import './judge.css'

/** What the server says once the judge has been called: the card, what is wrong with it, and what it costs. */
export interface Verdict { copy: number; card: string; flaw: string; wear: number; fine: number; foe: string }

/** Watches over a duel. Now and then it asks the server whether anyone has noticed anything; if so, somebody is on their way down. */
export function Judged({ duel, onOver }: { duel: Duel; onOver: () => void }) {
  const [verdict, setVerdict] = useState<Verdict | null>(null)
  useEffect(() => {
    if (verdict) return
    const n = setInterval(() => void world.ask<Verdict | undefined>(`/things/watch/${duel.id}`).then(v => { if (v) setVerdict(v) }, () => {}), 5000)
    return () => clearInterval(n)
  }, [duel.id, verdict])
  return verdict ? <Judge verdict={verdict} onOver={onOver} /> : null
}

const ease = (t: number) => 1 - (1 - t) ** 3, clamp = (t: number) => Math.min(1, Math.max(0, t))
/** How long the way down takes, in seconds. It is a long way. */
const DOWN = 7

export function Judge({ verdict, onOver }: { verdict: Verdict; onOver: () => void }) {
  const canvas = useRef<HTMLCanvasElement>(null), { pool } = useCards(), card = pool?.byName.get(verdict.card), [at, setAt] = useState(0), [shown, setShown] = useState(0)
  const all = useMemo(() => steps(verdict.foe, verdict.card, flawOf(verdict.flaw)?.kind ?? 'tilt', verdict.fine), [verdict]), step = all[at], does = step.does, past = (s: string) => at >= all.findIndex(x => x.does === s)
  const [size, setSize] = useState(() => [innerWidth, innerHeight]), scale = Math.max(1, Math.round(size[1] / 316)), W = Math.ceil(size[0] / scale), H = Math.ceil(size[1] / scale)
  // The robe stands to the right of the middle, and whoever is in it leans out to the left of that.
  const robeX = Math.round(Math.min(W - ROBE[0] * 0.55, W * 0.5 + 105)), leanX = robeX - LEAN[0] + 38
  const now = useRef({ does, since: 0, talking: false }), hearing = useRef<Hearing | null>(null)
  const next = () => { if (shown < (step.says?.length ?? 0)) setShown(step.says!.length); else if (step.says) setAt(n => Math.min(all.length - 1, n + 1)) }

  useEffect(() => { const f = () => setSize([innerWidth, innerHeight]); addEventListener('resize', f); return () => removeEventListener('resize', f) }, [])
  useEffect(() => { const h = (hearing.current = new Hearing()); return () => { h.close(); hearing.current = null } }, [])
  useEffect(() => {
    now.current.does = does; now.current.since = performance.now(); setShown(0)
    const h = hearing.current, timers: number[] = [], later = (s: number, f: () => void) => timers.push(window.setTimeout(f, s * 1000))
    if (does === 'down') { h?.beam(); for (let i = 0; i < 16; i++) later(0.8 + i * (DOWN - 1.2) / 16, () => hearing.current?.stair(i)); later(DOWN, () => hearing.current?.land()); later(DOWN + 0.9, () => setAt(n => n + 1)) }
    if (does === 'lean' || does === 'up') h?.cloth()
    if (does === 'read') h?.page()
    if (does === 'tear') later(0.5, () => hearing.current?.tear())
    if (does === 'fine') later(0.25, () => hearing.current?.stamp())
    if (does === 'up') { for (let i = 0; i < 8; i++) later(0.9 + i * 0.2, () => hearing.current?.stair(7 - i)); later(3.2, onOver) }
    return () => timers.forEach(clearTimeout)
  }, [does]) // eslint-disable-line react-hooks/exhaustive-deps
  // Words come as fast as they are said.
  useEffect(() => {
    const n = step.says?.length ?? 0
    if (does === 'lean' && performance.now() - now.current.since < 1300) { const t = setTimeout(() => setShown(s => Math.max(s, 1)), 1350); if (shown === 0) return () => clearTimeout(t); clearTimeout(t) }
    now.current.talking = shown < n && does !== 'call'
    if (shown >= n) return
    const t = setTimeout(() => { if (shown % 5 === 0 && does !== 'call') hearing.current?.word(shown + at * 7); setShown(s => Math.min(n, s + 1)) }, 26)
    return () => clearTimeout(t)
  }, [shown, does]) // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    const c = canvas.current!.getContext('2d')!, robe = paintRobe().canvas(), leans = new Map<string, HTMLCanvasElement>(), floor = H - 14
    let frame = 0, last = 0
    const draw = (time: number) => {
      frame = requestAnimationFrame(draw)
      if (time - last < 40) return
      last = time
      const { does, since, talking } = now.current, t = (time - since) / 1000, order = ['call', 'down', 'lean', 'take', 'look', 'read', 'tear', 'fine', 'up'], n = order.indexOf(does)
      c.clearRect(0, 0, W, H)
      // The dark, and the light that comes first.
      const dark = n === 0 ? clamp(t / 0.6) * 0.5 : n === 8 ? 0.84 * (1 - clamp((t - 2.2) / 0.9)) : 0.5 + (n === 1 ? clamp(t) : 1) * 0.34
      c.fillStyle = `rgba(9,7,22,${dark})`; c.fillRect(0, 0, W, H)
      const beam = n === 0 ? 0 : n === 1 ? clamp((t - 0.3) / 1.6) : n === 8 ? 1 - clamp((t - 1.8) / 1) : 1
      if (beam) for (const [wide, a] of [[118, 0.07], [92, 0.09], [70, 0.1]]) { c.fillStyle = `rgba(214,205,255,${a * beam * (1 + Math.sin(time / 600 + wide) * 0.1)})`; c.beginPath(); c.moveTo(robeX - wide * 0.5, 0); c.lineTo(robeX + wide * 0.5, 0); c.lineTo(robeX + wide, floor - 4); c.lineTo(robeX - wide, floor - 4); c.fill(); c.beginPath(); c.ellipse(robeX, floor - 4, wide, wide * 0.13, 0, 0, 7); c.fill() }
      // Motes in it, going up as somebody comes down.
      if (beam) for (let i = 0; i < 60; i++) { const y = floor - ((time / (30 + hash2(i, 5) * 60) + hash2(i, 1) * H) % H), x = robeX + (hash2(i, 2) - 0.5) * 170 + Math.sin(time / 900 + i) * 4; c.fillStyle = `rgba(255,246,214,${beam * (0.25 + 0.5 * hash2(i, 3)) * (0.6 + 0.4 * Math.sin(time / 200 + i))})`; c.fillRect(Math.round(x), Math.round(y), 1, 1) }
      if (n >= 1) {
        const come = n === 1 ? ease(clamp((t - 0.8) / (DOWN - 0.8))) : n === 8 ? 1 - clamp((t - 0.7) / 1.9) ** 2 : 1, high = (1 - come) * (H + 60), shake = n === 1 && t > DOWN && t < DOWN + 0.35 ? Math.round(Math.sin(t * 90) * 2) : 0
        c.fillStyle = `rgba(4,3,12,${0.5 * come})`; c.beginPath(); c.ellipse(robeX, floor - 3, 62 * come, 8 * come, 0, 0, 7); c.fill()
        c.drawImage(robe, Math.round(robeX - ROBE[0] / 2), Math.round(floor - ROBE[1] - high) + shake)
        // Dust, where the shoes came down.
        const since2 = t - DOWN + (n > 1 ? 9 : 0)
        if (n === 1 && since2 > 0) for (let i = 0; i < 26; i++) { const s = i % 2 ? 1 : -1, d = since2 * (40 + hash2(i, 9) * 70); c.fillStyle = `rgba(214,205,240,${clamp(1 - since2) * 0.7})`; c.fillRect(Math.round(robeX + s * (44 + d)), Math.round(floor - 3 - Math.sin(clamp(since2) * 3) * hash2(i, 8) * 16), 2, 2) }
      }
      if (n >= 2) {
        const down = n === 2 ? ease(clamp(t / 1.4)) : n === 8 ? 1 - clamp(t / 0.8) : 1
        if (down > 0.02) {
          const step24 = Math.round(down * 24) / 24, mouth = talking ? Math.round((Math.sin(time / 70) * 0.5 + 0.5) * 2) / 2 : 0, blink = time % 3700 < 130, reading = n === 5 ? 1 : 0, key = `${step24}/${reading}/${mouth}/${blink}`
          let l = leans.get(key)
          if (!l) { if (leans.size > 90) leans.clear(); leans.set(key, (l = paintLean(step24, reading, mouth, blink).canvas())) }
          c.drawImage(l, leanX, Math.round(Math.sin(time / 1100)))
        }
      }
    }
    frame = requestAnimationFrame(draw)
    return () => cancelAnimationFrame(frame)
  }, [W, H, robeX, leanX])

  const wide = Math.round(84 * scale), copy = useMemo(() => ({ id: verdict.copy, wear: verdict.wear, flaw: verdict.flaw }), [verdict]), said = step.says?.slice(0, shown)
  return (
    <div className={`judge j-${does}`} role="dialog" aria-label="The Universal Judge" onClick={next}>
      <canvas ref={canvas} width={W} height={H} style={{ width: W * scale, height: H * scale }} />
      {card && past('take') && does !== 'up' ? (
        <div className={`evidence${past('tear') ? ' torn' : ''}`} style={{ left: (leanX + HAND[0]) * scale - wide / 2, top: (HAND[1] + 15) * scale }}>
          <div className="half one"><PixelCard card={card} width={wide} copy={copy} /></div>
          <div className="half two"><PixelCard card={card} width={wide} copy={copy} /></div>
          {does === 'fine' ? <b className="stamp">Forfeit</b> : null}
        </div>
      ) : null}
      {does === 'down' ? <p className="coming"><span>Somebody is coming down.</span><span>{'They’re still coming down.'}</span></p> : null}
      {said ? <blockquote><b>{step.who}</b><span>{said}<i>{step.says!.slice(shown)}</i></span>{does === 'fine' && verdict.fine ? <em>Paid: <Coins n={verdict.fine} /></em> : null}{shown >= step.says!.length ? <small>Click to go on</small> : null}</blockquote> : null}
      {does !== 'up' ? <button className="enough" onClick={e => { e.stopPropagation(); onOver() }}>Pay and go</button> : null}
    </div>
  )
}

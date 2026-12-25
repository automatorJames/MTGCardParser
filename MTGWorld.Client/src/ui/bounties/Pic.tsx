import { useEffect, useMemo, useRef } from 'react'
import { beastOf, paintBeast } from '../../art/bestiary.ts'
import { hex, Pixels } from '../../art/pixels.ts'
import type { Bounty, Picture } from '../../world/bounties/written.ts'
import { ROSTER } from '../../world/mobs.ts'

/** From where to where a picture has anything on it. */
function extent(p: Pixels) {
  let [l, t, r, b] = [p.w, p.h, 0, 0]
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (p.solid(x, y)) { l = Math.min(l, x); t = Math.min(t, y); r = Math.max(r, x + 1); b = Math.max(b, y + 1) }
  return { l, t, w: r - l, h: b - t }
}

/** A creature in its walk, as it is in the world, marks and all: as large as fits in whole pixels. */
export function Creature({ name, mark, size }: { name: string; mark?: string; size: number }) {
  const at = useRef<HTMLCanvasElement>(null), kind = ROSTER.find(r => r.name === name)?.look
  const look = kind && (!mark || mark === 'giant' || mark === 'tiny' || mark === 'plain' ? kind : `${kind}+${mark}`), beast = look ? beastOf(look) : null
  const steps = useMemo(() => (look && beast ? [0, 1, 2, 3].map(s => paintBeast(look, 'front', s)) : []), [look, beast])
  const box = useMemo(() => { const all = steps.map(extent), l = Math.min(...all.map(e => e.l)), t = Math.min(...all.map(e => e.t)); return { l, t, w: Math.max(...all.map(e => e.l + e.w)) - l, h: Math.max(...all.map(e => e.t + e.h)) - t } }, [steps])
  const fits = Math.max(1, Math.floor(Math.min(size / box.w, size / box.h))), k = mark === 'tiny' ? Math.max(1, Math.floor(fits / 2)) : mark === 'giant' ? fits + (size > 100 ? 1 : 0) : Math.min(4, fits)
  useEffect(() => {
    const c = at.current
    if (!c || !steps.length) return
    const drawn = steps.map(s => s.canvas()), g = c.getContext('2d')!
    let n = 0
    const draw = () => { g.clearRect(0, 0, c.width, c.height); g.drawImage(drawn[n++ % 4], -box.l, -box.t) }
    draw()
    const t = matchMedia('(prefers-reduced-motion: reduce)').matches ? undefined : setInterval(draw, 260)
    return () => clearInterval(t)
  }, [steps, box])
  return steps.length ? <canvas ref={at} className="pixels" width={box.w} height={box.h} style={{ width: box.w * k, height: box.h * k }} aria-hidden="true" /> : null
}

/** Sixteen by sixteen, as written. */
export function Thing({ of, size }: { of: Picture; size: number }) {
  const at = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const p = new Pixels(16, 16), g = at.current?.getContext('2d')
    of.rows.forEach((row, y) => [...row].forEach((c, x) => { if (of.palette[c]) p.set(x, y, hex(of.palette[c])) }))
    g?.clearRect(0, 0, 16, 16)
    g?.drawImage(p.canvas(), 0, 0)
  }, [of])
  return <canvas ref={at} className="pixels" width={16} height={16} style={{ width: size, height: size }} aria-hidden="true" />
}

/** A few cards face down and one on top, for a collection. */
const Hand = ({ n }: { n: number }) => <span className="bounty-fan" aria-hidden="true">{Array.from({ length: Math.min(5, n) }, (_, i, m = Math.min(5, n)) => <i key={i} style={{ transform: `rotate(${(i - (m - 1) / 2) * 13}deg)` }} />)}<b>{n}</b></span>

export function Pic({ of, size }: { of: Bounty; size: number }) {
  return of.kind === 'hunt' ? <Creature name={of.creature} mark={of.mark} size={size} /> : of.kind === 'fetch' ? <Thing of={of.picture} size={Math.floor(size / 16) * 16} /> : <Hand n={of.wants.count} />
}

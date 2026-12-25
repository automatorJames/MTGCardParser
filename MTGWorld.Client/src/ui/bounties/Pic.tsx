import { useEffect, useRef } from 'react'
import { beastOf, paintBeast } from '../../art/bestiary.ts'
import type { Bounty, Picture } from '../../world/bounties/written.ts'
import { ROSTER } from '../../world/mobs.ts'

/** A creature in its walk, as it is in the world, marks and all: as large as fits in whole pixels. */
export function Creature({ name, mark, size }: { name: string; mark?: string; size: number }) {
  const at = useRef<HTMLCanvasElement>(null), kind = ROSTER.find(r => r.name === name)?.look
  const look = kind && (!mark || mark === 'giant' || mark === 'tiny' ? kind : `${kind}+${mark}`), beast = look ? beastOf(look) : null
  const fits = beast ? Math.max(1, Math.floor(Math.min(size / beast.w, size / beast.h))) : 1, k = mark === 'tiny' ? Math.max(1, Math.floor(fits / 2)) : fits
  useEffect(() => {
    const c = at.current
    if (!c || !look || !beast) return
    const steps = [0, 1, 2, 3].map(s => paintBeast(look, 'front', s).canvas()), g = c.getContext('2d')!
    let n = 0
    const draw = () => { g.clearRect(0, 0, c.width, c.height); g.drawImage(steps[n++ % 4], 0, 0) }
    draw()
    const t = matchMedia('(prefers-reduced-motion: reduce)').matches ? undefined : setInterval(draw, 260)
    return () => clearInterval(t)
  }, [look, beast])
  return beast ? <canvas ref={at} className="pixels" width={beast.w} height={beast.h} style={{ width: beast.w * k, height: beast.h * k }} aria-hidden="true" /> : null
}

/** Sixteen by sixteen, as written. */
export function Thing({ of, size }: { of: Picture; size: number }) {
  return (
    <svg className="pixels" viewBox="0 0 16 16" width={size} height={size} shapeRendering="crispEdges" aria-hidden="true">
      {of.rows.flatMap((row, y) => [...row].map((c, x) => of.palette[c] ? <rect key={`${x}/${y}`} x={x} y={y} width="1" height="1" fill={of.palette[c]} /> : null))}
    </svg>
  )
}

/** A few cards face down and one on top, for a collection. */
const Hand = ({ n }: { n: number }) => <span className="fan" aria-hidden="true">{Array.from({ length: Math.min(5, n) }, (_, i, m = Math.min(5, n)) => <i key={i} style={{ transform: `rotate(${(i - (m - 1) / 2) * 13}deg)` }} />)}<b>{n}</b></span>

export function Pic({ of, size }: { of: Bounty; size: number }) {
  return of.kind === 'hunt' ? <Creature name={of.creature} mark={of.mark} size={size} /> : of.kind === 'fetch' ? <Thing of={of.picture} size={Math.floor(size / 16) * 16} /> : <Hand n={of.wants.count} />
}

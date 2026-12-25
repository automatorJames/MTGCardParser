import { useEffect, useRef } from 'react'
import { beastOf, paintBeast } from '../art/bestiary.ts'
import './across.css'

/** Any creature by its look, shifting from foot to foot. */
export function Pose({ look, scale }: { look: string; scale: number }) {
  const at = useRef<HTMLCanvasElement>(null), beast = beastOf(look)
  useEffect(() => {
    const g = at.current?.getContext('2d')
    if (!g || !beast) return
    const steps = [0, 1, 2, 3].map(s => paintBeast(look, 'front', s).canvas())
    let n = 0
    const draw = () => { g.clearRect(0, 0, beast.w, beast.h); g.drawImage(steps[n++ % 4], 0, 0) }
    draw()
    const t = matchMedia('(prefers-reduced-motion: reduce)').matches ? undefined : setInterval(draw, 280)
    return () => clearInterval(t)
  }, [look, beast])
  return beast ? <canvas ref={at} className="posing" width={beast.w} height={beast.h} style={{ width: beast.w * scale, height: beast.h * scale }} aria-hidden="true" /> : null
}

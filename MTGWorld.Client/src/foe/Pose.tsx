import { useEffect, useRef } from 'react'
import { beastOf, paintBeast } from '../art/bestiary.ts'
import { onBeat } from '../beat.ts'
import './across.css'

/** Any creature by its look, shifting from foot to foot in time with the music. */
export function Pose({ look, scale }: { look: string; scale: number }) {
  const at = useRef<HTMLCanvasElement>(null), beast = beastOf(look)
  useEffect(() => {
    const g = at.current?.getContext('2d')
    if (!g || !beast) return
    const steps = [0, 1, 2, 3].map(s => paintBeast(look, 'front', s).canvas())
    return onBeat(n => { g.clearRect(0, 0, beast.w, beast.h); g.drawImage(steps[n & 3], 0, 0) })
  }, [look, beast])
  return beast ? <canvas ref={at} className="posing" width={beast.w} height={beast.h} style={{ width: beast.w * scale, height: beast.h * scale }} aria-hidden="true" /> : null
}

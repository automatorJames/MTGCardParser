import { useEffect, useRef } from 'react'
import { frameOf, paintBeast } from '../../art/bestiary.ts'
import { onBeat } from '../../beat.ts'

/** A guardian as large as life, drawn in the same pixels as out in the world. */
export function Portrait({ look }: { look: string }) {
  const on = useRef<HTMLCanvasElement>(null), { w, h } = frameOf(look)
  useEffect(() => {
    const c = on.current!, g = c.getContext('2d')!
    // They shift their weight now and then, on the beat.
    const draw = (step: number) => { g.clearRect(0, 0, w, h); g.drawImage(paintBeast(look, 'front', step).canvas(), 0, 0) }
    return onBeat(n => draw([0, 0, 0, 1, 0, 0, 0, 3][n & 7]))
  }, [look, w, h])
  return <div className="portrait"><canvas ref={on} width={w} height={h} style={{ aspectRatio: `${w} / ${h}` }} /></div>
}

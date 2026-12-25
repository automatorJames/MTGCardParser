import { useEffect, useMemo, useRef, useState } from 'react'
import { paintBeast } from '../../art/bestiary.ts'
import { paintCharacter, type View } from '../../art/characters.ts'
import { hatAlone, type HatKey, hatTick, wear, WORN_H, WORN_W } from '../../art/hats.ts'
import type { Pixels } from '../../art/pixels.ts'
import './small.css'

/** Something painted by whole pixels, at so many to one. */
export function Sprite({ of, k = 4, className, label }: { of: Pixels; k?: number; className?: string; label?: string }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  useEffect(() => { const c = canvas.current!; c.width = of.w; c.height = of.h; c.getContext('2d')!.putImageData(new ImageData(of.data, of.w, of.h), 0, 0) }, [of])
  return <canvas ref={canvas} className={`sprite${className ? ` ${className}` : ''}`} style={{ width: of.w * k, height: of.h * k }} role={label ? 'img' : undefined} aria-label={label} aria-hidden={label ? undefined : true} />
}

/** Seconds, for whatever moves by itself, so many times each. */
export function useClock(rate = 8): number {
  const [t, set] = useState(0)
  useEffect(() => { const i = setInterval(() => set(v => v + 1 / rate), 1000 / rate); return () => clearInterval(i) }, [rate])
  return t
}

export function HatPicture({ hat, k = 3, dark = false, clock = 0 }: { hat: HatKey; k?: number; dark?: boolean; clock?: number }) {
  const tick = dark ? 0 : hatTick(hat, clock), of = useMemo(() => { const p = hatAlone(hat, 'front', tick); return dark ? p.shadow() : p }, [hat, tick, dark])
  return <Sprite of={of} k={k} className={dark ? 'unknown' : undefined} />
}

/** Which picture is of someone turned that way, an eighth of the way round at a time, from the east by way of the south. */
const TURNED: [View, boolean][] = [['side', false], ['quarter', false], ['front', false], ['quarter', true], ['side', true], ['away', true], ['back', false], ['away', false]]

/** The player before a mirror: they turn to the cursor, and walk on the spot. */
export function Hero({ region, hat, k = 9 }: { region: number; hat: HatKey | null; k?: number }) {
  const at = useRef<HTMLDivElement>(null), [turn, setTurn] = useState(2), clock = useClock(8)
  useEffect(() => {
    const f = (e: PointerEvent) => {
      const b = at.current?.getBoundingClientRect()
      if (!b) return
      const x = e.clientX - (b.left + b.width / 2), y = e.clientY - (b.top + b.height * 0.55)
      setTurn(Math.hypot(x, y) < 70 ? 2 : ((Math.round(Math.atan2(y, x) / (Math.PI / 4)) % 8) + 8) % 8)
    }
    addEventListener('pointermove', f)
    return () => removeEventListener('pointermove', f)
  }, [])
  const [view, left] = TURNED[turn], step = Math.floor(clock * 4) % 4, tick = hat ? hatTick(hat, clock) : 0
  const of = useMemo(() => {
    const p = paintCharacter('hero', region, view, step, left), topped = hat ? wear(p, hat, view, step, left, tick) : p
    return left ? topped.mirror() : topped
  }, [region, view, left, step, hat, tick])
  return <div className="hero" ref={at} style={{ width: WORN_W * k, height: WORN_H * k }}><Sprite of={of} k={k} label="You, in the mirror" /></div>
}

/** A creature as it goes about, by its look. */
export function Creature({ look, k = 2, still = false, dark = false }: { look: string; k?: number; still?: boolean; dark?: boolean }) {
  const clock = useClock(5), step = still ? 0 : Math.floor(clock * 4) % 4, of = useMemo(() => { const p = paintBeast(look, 'front', step); return dark ? p.shadow() : p }, [look, step, dark])
  return <Sprite of={of} k={k} />
}

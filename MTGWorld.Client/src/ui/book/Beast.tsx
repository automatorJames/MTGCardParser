import { useEffect, useState } from 'react'
import type { BeastView } from '../../art/bestiary.ts'
import { beastPicture } from './paint.ts'

/** A creature's picture, as large as whole pixels let it be in the room there is. Unmet, it is a shape and no more. */
export function Beast({ look, room: [w, h], met, most = 6, view, step }: { look: string; room: [number, number]; met: boolean; most?: number; view?: BeastView; step?: number }) {
  const p = beastPicture(look, view, step), fit = Math.min(w / p.w, h / p.h), k = Math.min(most, fit < 1 ? fit : fit < 2 ? Math.floor(fit * 2) / 2 : Math.floor(fit))
  return <img className={`beast${met ? '' : ' unmet'}`} src={p.url} alt="" draggable={false} width={Math.round(p.w * k)} height={Math.round(p.h * k)} />
}

const VIEWS: BeastView[] = ['front', 'side', 'back', 'side']
/** One that treads on the spot, and turns about when it is clicked. */
export function Walking({ look, room, met }: { look: string; room: [number, number]; met: boolean }) {
  const [step, setStep] = useState(0), [turned, turn] = useState(0)
  useEffect(() => {
    if (!met || matchMedia('(prefers-reduced-motion: reduce)').matches) return
    const t = setInterval(() => setStep(s => (s + 1) % 4), 190)
    return () => clearInterval(t)
  }, [met])
  if (!met) return <Beast look={look} room={room} met={false} />
  return <button className={`turnabout${turned === 3 ? ' mirrored' : ''}`} title="Turn it about" onClick={() => turn(t => (t + 1) % 4)}><Beast look={look} room={room} met view={VIEWS[turned]} step={step} /></button>
}

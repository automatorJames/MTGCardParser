import { useEffect, useRef, useState } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import type { Drawn } from './map.worker.ts'

// Pictures of maps, each drawn once.
const drawn = new Map<number, Promise<Drawn>>()
let worker: Worker | null = null
const waiting = new Map<number, (d: Drawn) => void>()
function picture(seed: number): Promise<Drawn> {
  if (!worker) {
    worker = new Worker(new URL('./map.worker.ts', import.meta.url), { type: 'module' })
    worker.onmessage = (e: MessageEvent<Drawn>) => { waiting.get(e.data.seed)?.(e.data); waiting.delete(e.data.seed) }
  }
  let p = drawn.get(seed)
  if (!p) drawn.set(seed, (p = new Promise(done => { waiting.set(seed, done); worker!.postMessage(seed) })))
  return p
}
/** The menu is left: the worker with its worlds goes too, and what it hasn't drawn yet is asked for again. */
export function dropMaps() { worker?.terminate(); worker = null; for (const seed of waiting.keys()) drawn.delete(seed); waiting.clear() }

/** A small picture of a map, with a mark where a game in that color begins. */
export function MapPic({ seed, color }: { seed: number; color: number }) {
  const canvas = useRef<HTMLCanvasElement>(null), [map, setMap] = useState<Drawn | null>(null)
  useEffect(() => { let live = true; void picture(seed).then(d => { if (live) setMap(d) }); return () => { live = false } }, [seed])
  useEffect(() => {
    const c = canvas.current
    if (!c || !map) return
    c.width = map.w; c.height = map.h
    c.getContext('2d')!.putImageData(new ImageData(map.pixels, map.w, map.h), 0, 0)
  }, [map])
  const at = map?.homes[color]
  return <span className={`map-pic${map?.seed === seed ? '' : ' drawing'}`}><canvas ref={canvas} aria-hidden="true" />{at && map.seed === seed ? <i style={{ left: `${at[0] * 100}%`, top: `${at[1] * 100}%`, background: COLOR_ACCENT[color] }} /> : null}</span>
}

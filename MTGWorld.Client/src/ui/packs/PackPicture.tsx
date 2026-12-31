import { useEffect, useRef } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { pixels } from '../../cards/PixelCard.tsx'
import { cardsIn, PACK_H, PACK_W, PACKS, wrapper } from '../../draft/wrapper.ts'

/** A set's pack as it is painted, or null until it is. */
export function useWrapper(set: string, name: string, cards: number, then: (pack: HTMLCanvasElement) => void) {
  const { pool } = useCards(), call = useRef(then)
  call.current = then
  useEffect(() => {
    if (!pool) return
    let live = true
    const art = pool.byName.get(PACKS[set]?.card)?.art
    void wrapper(set, name, art ? `/assets/${pixels(art)}` : null, cards).then(p => { if (live) call.current(p) })
    return () => { live = false }
  }, [pool, set, name, cards])
}

/** A pack, shut. scale is how many of the screen's pixels one of its own takes. */
export function PackPicture({ set, name, cards = cardsIn(set), scale = 2 }: { set: string; name: string; cards?: number; scale?: number }) {
  const ref = useRef<HTMLCanvasElement>(null)
  useWrapper(set, name, cards, p => { const g = ref.current?.getContext('2d'); if (g) { g.clearRect(0, 0, PACK_W, PACK_H); g.drawImage(p, 0, 0) } })
  return <canvas ref={ref} className="pack-picture" width={PACK_W} height={PACK_H} style={{ width: PACK_W * scale, height: PACK_H * scale }} role="img" aria-label={`A pack of ${name}`} />
}

import { useLayoutEffect, useRef } from 'react'
import { FRAME, paintCharacter, SPRITE_H, SPRITE_W } from '../../art/characters.ts'
import type { Look } from '../../world/sim/types.ts'
import { Says } from './Says.tsx'

/** The room left over a head for a hat, in the picture's own pixels. */
const HAT = 8
/** Somebody as they stand in the world, larger, from the front: the whole of them, or down to the waist. It is as wide as they are, so that a staff may stick out of it. */
export function Portrait({ look, region, variant = 0, k = 3, whole = false, title }: { look: string; region: number; variant?: number; k?: number; whole?: boolean; title?: string }) {
  const at = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    const c = paintCharacter(look as Look, region, 'front', 0, false, false, variant).canvas()
    c.style.display = 'block'; c.style.imageRendering = 'pixelated'
    c.style.width = `${c.width * k}px`
    c.style.margin = `${(HAT - FRAME.y) * k}px ${(FRAME.x + FRAME.w - SPRITE_W) * k}px ${(FRAME.y + FRAME.h - SPRITE_H) * k}px ${-FRAME.x * k}px`
    at.current!.replaceChildren(c)
    return () => c.remove()
  }, [look, region, variant, k])
  return <div className={`portrait${whole ? ' whole' : ''}`} ref={at} title={title} aria-hidden="true" />
}

/** The keeper and what they have to say. */
export const Keeper = ({ look, land, name, says, variant }: { look: string | null; land: number; name: string; says: string; variant?: number }) => (
  <div className="keeper">
    {look ? <Portrait look={look} region={land} variant={variant} /> : null}
    <Says name={name} says={says} />
  </div>
)

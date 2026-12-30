import { useLayoutEffect, useRef } from 'react'
import { paintCharacter } from '../../art/characters.ts'
import type { Look } from '../../world/sim/types.ts'
import { Says } from './Says.tsx'

/** Somebody as they stand in the world, larger, from the front: the whole of them, or down to the waist. */
export function Portrait({ look, region, variant = 0, k = 5, whole = false, title }: { look: string; region: number; variant?: number; k?: number; whole?: boolean; title?: string }) {
  const at = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    const c = paintCharacter(look as Look, region, 'front', 0, false, false, variant).canvas()
    c.style.width = `${c.width * k}px`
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

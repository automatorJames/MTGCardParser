import { useMemo } from 'react'
import { emblemPixels, paperPixels } from '../../art/ownshop.ts'
import { PAINTS } from '../../world/ownshop/look.ts'
import { Sprite } from '../small/Sprite.tsx'

/** One of the emblems, in the gold it has on a sign. */
export const Emblem = ({ n, k = 4 }: { n: number; k?: number }) => { const of = useMemo(() => emblemPixels(n), [n]); return <Sprite of={of} k={k} /> }
/** A cutting of a wallpaper. */
export const Paper = ({ n }: { n: number }) => { const of = useMemo(() => paperPixels(n), [n]); return <Sprite of={of} k={1} /> }
/** The sign over the door. */
export const Sign = ({ name, emblem, paint }: { name: string; emblem: number; paint: number }) => (
  <div className="own-sign" style={{ '--paint': PAINTS[paint] } as React.CSSProperties}><Emblem n={emblem} k={5} /><b>{name || '\u2026'}</b></div>
)

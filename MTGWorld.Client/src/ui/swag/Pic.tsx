import { useEffect, useState } from 'react'
import { SIZES, type SwagKind } from '../../art/swag/index.ts'
import { pictureOf } from './swag.ts'

// Some pieces take a few tenths of a second to paint: they are painted one after another, each in a moment of its own.
const waiting: (() => void)[] = []
let busy = false
function next() { const f = waiting.shift(); busy = !!f; if (f) setTimeout(() => { f(); next() }, 8) }

/** A piece of swag's picture, so many pixels wide. */
export function Pic({ kind, of, width }: { kind: SwagKind; of: string; width: number }) {
  const [url, set] = useState<string | null>(null), [w, h] = SIZES[kind]
  useEffect(() => {
    let live = true
    set(null); waiting.push(() => { if (live) set(pictureOf(kind, of)) }); if (!busy) next()
    return () => { live = false }
  }, [kind, of])
  return <i className={`swag-pic ${kind}`} style={{ width, height: Math.round((width * h) / w), backgroundImage: url ? `url(${url})` : undefined }} />
}

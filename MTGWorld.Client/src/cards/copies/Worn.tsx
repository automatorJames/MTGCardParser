import { memo } from 'react'
import type { Pixels } from '../../art/pixels.ts'
import { current } from '../world.ts'
import { flawOf, misspelled, mustache } from './flaws.ts'
import { paintSleeve, paintWear } from './wear.ts'
import './worn.css'

// A copy's life, laid over its picture wherever it is shown: as the last thing in a card (Card's over), so that it is as large as that is.

/** As much of a copy as can be seen. A ware in a shop has no id of its own to keep its marks by, but any number will do. */
export interface Seen { id: number; wear: number; sleeve?: number; flaw?: string | null; /** For whoever looks at it closely (Huge.tsx). */ grade?: string; foil?: boolean }
export interface Scar { copy: number; kind: string; by: string | null }
/** What the server's module says of it all (parts.things). */
export interface Things {
  swag: { key: string; kind: 'mats' | 'backs' | 'sleeves' | 'boxes' | 'dice'; count: number; got: string }[]
  salty: string[]; sharp: string[]; scars: Scar[]
  salt: { at: string; card: string; copy: number; foe: string; mark: string; sleeved: boolean; won: boolean } | null
}
const NOTHING: Things = { swag: [], salty: [], sharp: [], scars: [], salt: null }
export const things = (): Things => (current()?.parts?.things as Things | undefined) ?? NOTHING
export const scarsOf = (copy: number): Scar[] => things().scars.filter(s => s.copy === copy)

const painted = new Map<string, string>()
/** A picture as something a style can show, painted once. The oldest are let go when there are a great many. */
export function urlOf(key: string, paint: () => Pixels | null): string {
  let url = painted.get(key)
  if (url === undefined) {
    if (painted.size > 900) for (const old of [...painted.keys()].slice(0, 300)) painted.delete(old)
    painted.set(key, (url = paint()?.canvas().toDataURL() ?? ''))
  }
  return url
}
const over = (url: string) => (url ? { backgroundImage: `url(${url})` } : undefined)

export const Worn = memo(function Worn({ of, name }: { of: Seen; name: string }) {
  const marks = scarsOf(of.id).map(s => s.kind), flaw = flawOf(of.flaw), wear = over(urlOf(`w${of.id}/${of.wear}/${marks.join()}`, () => paintWear(of.id, of.wear, marks))), sleeve = of.sleeve ? over(urlOf(`s${of.sleeve}`, () => paintSleeve(of.sleeve!))) : undefined
  return (
    <>
      {flaw ? <span className={`flaw f-${flaw.kind} c${flaw.craft}`} aria-hidden="true">{flaw.kind === 'mustache' ? <i style={over(urlOf('mustache', mustache))} /> : flaw.kind === 'typo' || flaw.kind === 'font' ? <b>{flaw.kind === 'typo' ? misspelled(name, of.id, flaw.craft) : name}</b> : null}</span> : null}
      {wear ? <span className="worn" style={wear} aria-hidden="true" /> : null}
      {sleeve ? <span className="worn sleeve" style={sleeve} aria-hidden="true" /> : null}
    </>
  )
})

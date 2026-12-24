import { useEffect, useState } from 'react'

// Every printing of every card in the pool (the server's /api/printings, from the art sync's catalog), loaded once
// beside the pool, and the art a printing shows. A printing is named "set:number" ("m10:146") wherever it's kept.

export interface Printing {
  /** "m10:146" */
  ref: string
  set: string
  number: string
  /** promo, variation, full_art, textless, showcase, extendedart, etched, inverted, borderless */
  flags: string[]
}

/** "lea:161 leb:162 2xm:117|borderless,full_art" → printings, in the order given (oldest first). */
export function parsePrintings(compact: string): Printing[] {
  return compact.split(' ').filter(Boolean).map((token) => {
    const [ref, flags] = token.split('|')
    const at = ref.indexOf(':')
    return { ref, set: ref.slice(0, at), number: ref.slice(at + 1), flags: flags ? flags.split(',') : [] }
  })
}

/**
 * The printing to show a card in when sets are chosen: the newest printing among those sets (the plain one, when the
 * set has several), so a deck built from one set looks like that set. Undefined when no chosen set printed it.
 */
export function printingFor(printings: Printing[] | undefined, sets: string[]): string | undefined {
  if (!printings || sets.length === 0) return undefined
  // Printings come oldest first, a set's plain printing before its variants: the last chosen set seen is the newest.
  let newest: string | undefined
  for (const p of printings) if (sets.includes(p.set)) newest = p.set
  return newest === undefined ? undefined : printings.find((p) => p.set === newest)?.ref
}

/** A printing's image: the whole card ("scan") or the art crop ("art"), of a face; the server falls back to the default art. */
export function printingUrl(ref: string, kind: 'scan' | 'art', face = 0): string {
  const at = ref.indexOf(':')
  return `/api/art/${encodeURIComponent(ref.slice(0, at))}/${encodeURIComponent(ref.slice(at + 1))}/${kind}${face ? `?face=${face}` : ''}`
}

/** "m10:146" → "M10 #146" */
export function printingLabel(ref: string): string {
  const at = ref.indexOf(':')
  return `${ref.slice(0, at).toUpperCase()} #${ref.slice(at + 1)}`
}

let loading: Promise<Map<string, Printing[]>> | null = null

export function loadPrintings(): Promise<Map<string, Printing[]>> {
  loading ??= fetch('/api/printings')
    .then((x) => {
      if (!x.ok) throw new Error(`The printings didn't load (${x.status})`)
      return x.json() as Promise<Record<string, string>>
    })
    .then((all) => new Map(Object.entries(all).map(([name, compact]) => [name, parsePrintings(compact)])))
    .catch((e) => {
      loading = null
      throw e
    })
  return loading
}

/** The printings, once loaded (null until then, or when they couldn't be: cards then show their default art). */
export function usePrintings(wanted = true): Map<string, Printing[]> | null {
  const [printings, setPrintings] = useState<Map<string, Printing[]> | null>(null)
  useEffect(() => {
    if (!wanted) return
    let live = true
    loadPrintings().then((p) => live && setPrintings(p)).catch(() => {})
    return () => { live = false }
  }, [wanted])
  return printings
}

import { useEffect, useState } from 'react'

// The cards a deck may hold, as the server's /api/pool sends them (MTGDuel.Server/Cards/CardPool.cs), loaded once
// per page and searched here so results follow every keystroke.

export interface PoolCard {
  name: string
  faces: string[]
  manaCost: string
  manaValue: number
  /** W U B R G; empty for colorless. */
  colors: string[]
  identity: string[]
  typeLine: string
  /** Card types and supertypes: Creature, Instant, … Legendary, Basic, Snow, Kindred. */
  types: string[]
  rarity: string
  /** The printing whose art is shown. */
  set: string
  /** Every set it was printed in, oldest first. */
  sets: string[]
  scan: string | null
  art: string | null
  /** Copies a deck may hold; null for any number. */
  limit: number | null
}

export interface PoolSet { code: string; name: string; released: string; type: string; cards: number }

export interface Pool {
  cards: PoolCard[]
  sets: PoolSet[]
  byName: Map<string, PoolCard>
  setsByCode: Map<string, PoolSet>
  /** Per card (same order): its names folded for search. */
  keys: string[]
  /** Per card: its first printing's release date, for sorting by age. */
  firstReleased: string[]
}

/** Lower case, accents dropped, punctuation gone, spaces single: "Jötun Grunt" and "jotun grunt" match. */
export function fold(text: string): string {
  return text
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/[’']/g, '')
    .replace(/[^a-z0-9]+/g, ' ')
    .trim()
}

let loading: Promise<Pool> | null = null

export function loadPool(): Promise<Pool> {
  loading ??= fetch('/api/pool')
    .then((x) => {
      if (!x.ok) throw new Error(`The card pool didn't load (${x.status})`)
      return x.json() as Promise<{ cards: PoolCard[]; sets: PoolSet[] }>
    })
    .then(({ cards, sets }) => {
      const setsByCode = new Map(sets.map((s) => [s.code, s]))
      return {
        cards,
        sets,
        byName: new Map(cards.map((c) => [c.name, c])),
        setsByCode,
        keys: cards.map((c) => ` ${fold([c.name, ...c.faces].join(' '))} `),
        firstReleased: cards.map((c) => setsByCode.get(c.sets[0] ?? c.set)?.released ?? '9999'),
      }
    })
    .catch((e) => {
      loading = null
      throw e
    })
  return loading
}

export function usePool(): { pool: Pool | null; error: string | null } {
  const [pool, setPool] = useState<Pool | null>(null)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let live = true
    loadPool().then((p) => live && setPool(p)).catch((e) => live && setError(String(e)))
    return () => { live = false }
  }, [])
  return { pool, error }
}

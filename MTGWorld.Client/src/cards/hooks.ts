import { useEffect, useMemo, useState } from 'react'
import { loadPool, type Pool, type PoolCard } from '@duel/decks/pool'
import { type Copy, loadValues, usePlayer, type Value } from './world.ts'
import type { Kept } from './binder.ts'

/** Every card there is and what each is worth, once they have come; or why they haven't. */
export function useCards(): { pool: Pool | null; values: Map<string, Value> | null; error: string | null } {
  const [got, setGot] = useState<{ pool: Pool; values: Map<string, Value> } | null>(null), [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let live = true
    Promise.all([loadPool(), loadValues()]).then(([pool, values]) => { if (live) setGot({ pool, values }) }, e => { if (live) setError(e instanceof Error ? e.message : String(e)) })
    return () => { live = false }
  }, [])
  return { pool: got?.pool ?? null, values: got?.values ?? null, error }
}

/** A card the player has, with all that is known of it, and how many of it their decks hold: the most in any one, and in the one they carry. */
export interface Mine extends Kept { card: PoolCard; carried: number; copies: Copy[] }

export function useMine(pool: Pool | null, values: Map<string, Value> | null): Mine[] {
  const player = usePlayer()
  return useMemo(() => {
    if (!player || !pool || !values) return []
    const deck = player.decks.find(d => d.id === player.deckId), used = new Map<string, number>()
    for (const x of deck ? [...deck.main, ...deck.sideboard] : []) used.set(x.name, (used.get(x.name) ?? 0) + x.count)
    return player.cards.flatMap((x, age) => {
      const card = pool.byName.get(x.name), value = values.get(x.name)
      return card ? [{ ...x, card, colors: card.colors, types: card.types, manaValue: card.manaValue, price: value?.price ?? 0, rarity: value?.rarity ?? 0, age, carried: used.get(x.name) ?? 0 }] : []
    })
  }, [player, pool, values])
}

/** The window's size, for what is laid out by it. */
export function useWindow(): { w: number; h: number } {
  const [size, set] = useState({ w: innerWidth, h: innerHeight })
  useEffect(() => {
    const f = () => set({ w: innerWidth, h: innerHeight })
    addEventListener('resize', f)
    return () => removeEventListener('resize', f)
  }, [])
  return size
}

/** Calls this when Escape is pressed, for as long as it is there. */
export function useEscape(done: () => void) {
  useEffect(() => {
    const f = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.preventDefault(); done() } }
    addEventListener('keydown', f)
    return () => removeEventListener('keydown', f)
  }, [done])
}

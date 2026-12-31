import { useEffect, useMemo, useSyncExternalStore } from 'react'
import { ask, type Player, usePlayer } from '../cards/world.ts'
import { type Format, formatOf, type FormatView, judge, type Verdict } from './legal.ts'

// The rules of the day: the server is asked for them once for each set that comes out.

const known = new Map<number, Format>(), asked = new Set<number>(), heard = new Set<() => void>()
const listen = (f: () => void) => { heard.add(f); return () => { heard.delete(f) } }

export async function formatFor(released: number): Promise<Format> {
  const had = known.get(released)
  if (had) return had
  const f = formatOf(await ask<FormatView>(`formats/${released}`))
  known.set(released, f)
  for (const tell of heard) tell()
  return f
}

/** The rules tournaments are played by now, or null until they have come, or if they don't: then nothing is marked. */
export function useFormat(): Format | null {
  const released = usePlayer()?.released
  useEffect(() => {
    if (released === undefined || known.has(released) || asked.has(released)) return
    asked.add(released)
    formatFor(released).catch(() => {}).finally(() => asked.delete(released))
  }, [released])
  return useSyncExternalStore(listen, () => (released === undefined ? null : known.get(released) ?? null))
}

/** A copy too ragged for a duel, as the server sees it (Copy.Playable). */
const RAGGED = 50
/** How many of each card the player has with them that can be shuffled into a deck. */
export const fitOf = (player: Player): ((name: string) => number) => {
  const fit = new Map(player.cards.map(p => [p.name, p.copies.filter(c => !c.stored && (c.wear < RAGGED || c.sleeve > 0)).length]))
  return name => fit.get(name) ?? 0
}

/** What a tournament would say to each of the player's decks, by their numbers; null until the rules have come. */
export function useVerdicts(): Map<number, Verdict> | null {
  const f = useFormat(), player = usePlayer(), fit = useMemo(() => player && fitOf(player), [player])
  return useMemo(() => (f && player && fit ? new Map(player.decks.map(d => [d.id, judge(f, d.main, d.sideboard, fit)])) : null), [f, player, fit])
}

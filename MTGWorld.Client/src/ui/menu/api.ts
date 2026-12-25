import { ask } from '../../cards/world.ts'

/** A saved game as the server lists it (SavesModule). One that was never given a name has none. */
export interface Saved { id: number; name: string | null; color: number; seed: number; coins: number; cards: number; worth: number; sets: number; place: string | null; seconds: number; played: string }

export const games = () => ask<Saved[]>('games')
export const rename = (id: number, name: string) => ask<void>(`players/${id}/save`, 'POST', { name })

/** Notes down where the player is and how many seconds more they have played. It is to get there even if the page is just being closed. */
export function note(id: number, place: string, more: number): Promise<boolean> {
  return fetch(`/api/world/players/${id}/save`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ place, more }), keepalive: true }).then(a => a.ok, () => false)
}

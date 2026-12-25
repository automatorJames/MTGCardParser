import type { System } from './system.ts'
import type { Sim } from '../sim.ts'

// What the player has been told, so that nobody tells them twice.

export interface Guide extends System {
  /** Whether this is the first anyone says of something; from now on it isn't. */
  first(of: string): boolean
  has(of: string): boolean
}
export const guideOf = (sim: Sim): Guide => sim.system<Guide>('guide')

export function guide(): Guide {
  let told = new Set<string>()
  return {
    name: 'guide',
    first(of) { if (told.has(of)) return false; told.add(of); return true },
    has: of => told.has(of),
    save: () => [...told].slice(-60),
    load(_, saved) { told = new Set(saved as string[]) },
  }
}

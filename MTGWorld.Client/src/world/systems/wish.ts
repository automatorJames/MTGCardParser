import type { Site } from '../area.ts'
import { criers } from '../guardians/crier.ts'
import type { Sim } from '../sim.ts'
import type { System } from './system.ts'

/** The one card the player wishes for, as far as it is talked about: the crier has it, and the paper. What comes of it is for the game's server to say (Books/Wish.cs). */
export interface Wishing extends System {
  card: string | null
  /** The town nearby where there is one to be had just now, if there is. */
  town: Site | null
  /** The page has heard. A crier who stands there already has it too, then. */
  heard(sim: Sim, card: string | null, town: number | null): void
}
export const wishingOf = (sim: Sim): Wishing => sim.system<Wishing>('wish')

export function wish(): Wishing {
  const me: Wishing = {
    name: 'wish', card: null, town: null,
    heard(sim, card, town) {
      me.card = card
      me.town = sim.world.sites.find(s => s.kind === 'town' && s.id === town) ?? null
      criers(sim, sim.area)
    },
  }
  return me
}

const SOUGHT = ['Wanted! One {card}! A duelist in this town is looking for it! Shops, take note!', 'Hear ye! Does anybody have a {card}? Look under the bed! Look under the dog!', 'Still wanted: one {card}, for an empty pocket in somebody\u2019s album! No shop has one yet!']
const SEEN = ['Hear ye! A {card}, seen in the case at {town}! In good health! It won\u2019t be there long!', 'You there! You wished for {card}, didn\u2019t you? There\u2019s one in the shop at {town}!', 'A {card} has turned up in {town}! Whoever wished for it had better run! No running in the square!']
/** What the crier makes of it, or nothing where there is no wish. n is which of the ways of saying it. */
export function cried(w: Wishing | undefined, n: number): string[] {
  if (!w?.card) return []
  const all = w.town ? SEEN : SOUGHT
  return [all[n % all.length].replace('{card}', w.card).replace('{town}', w.town?.name ?? '').replace(/\b([Aa]) (?=[AEIOU])/g, '$1n ')]
}

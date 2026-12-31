import type { Kids, Shout } from '../../world/systems/kids.ts'
import type { Show } from './show.ts'

/** How long one of them is to be read, in seconds. */
const LONG = 1.75
const INKS = ['#ffe9a8', '#bfe8ff', '#ffc8d8', '#c8f0b8']

/** What the children in a card shop shout, over the head of whoever it is. */
export const kids = (): Show => {
  let heard: Shout | null = null, age = 0
  return {
    name: 'kids',
    overlay(sim, over, view, dt) {
      const { shout } = sim.system<Kids>('kids')
      if (shout !== heard) { heard = shout; age = 0 } else age += dt
      if (!heard || age > LONG || sim.speech) return
      const { who, says } = heard, at = view.project(who.x, who.y, 2.05 * who.size + 0.5)
      // It pops up, as shouting does, and fades.
      if (at) { over.g.textAlign = 'center'; over.text(says, at.x, at.y, Math.round(16 * (1 + 0.25 * Math.max(0, 1 - age * 8))), Math.min(1, (LONG - age) * 4), INKS[(who.kid ?? 0) % INKS.length]) }
    },
  }
}

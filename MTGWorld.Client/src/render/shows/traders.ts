import type { Traders } from '../../world/systems/traders.ts'
import type { Show } from './show.ts'
import { swapSign } from './swapping.ts'

/** The sign for a swap over the head of everybody in a card shop or a hall who wants to trade, until they have. */
export const traders = (): Show => {
  let clock = 0
  return {
    name: 'traders',
    overlay(sim, over, view, dt) {
      const { here } = sim.system<Traders>('traders')
      if (here.length) clock += dt
      here.forEach((a, i) => {
        if (!sim.actors.includes(a) || sim.speech?.of === a || (a.serves && sim.speech?.of === a.serves)) return
        const p = view.project(a.x, a.y, 2.05 * a.size + 0.25)
        // Not all of them at once, and in other colors.
        if (p) swapSign(over.g, p.x, p.y, clock + i * 0.9, i ? ['#c05a78', '#5a9a4a'] : undefined)
      })
    },
  }
}

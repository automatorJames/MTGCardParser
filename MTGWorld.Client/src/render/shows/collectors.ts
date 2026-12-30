import type { Collectors } from '../../world/systems/collectors.ts'
import type { Show } from './show.ts'
import { swapSign } from './swapping.ts'

/** The sign for a swap over the head of one who collects, for as long as they haven't swapped today. */
export const collectors = (): Show => {
  let clock = 0
  return {
    name: 'collectors',
    overlay(sim, over, view, dt) {
      const { here, swapped } = sim.system<Collectors>('collectors')
      if (!here || swapped.get(here.is.key) === sim.day || !sim.actors.includes(here.who) || sim.speech?.of === here.who) return
      const p = view.project(here.who.x, here.who.y, 2.05 * here.who.size + 0.25)
      if (!p) return
      clock += dt
      swapSign(over.g, p.x, p.y, clock)
    },
  }
}

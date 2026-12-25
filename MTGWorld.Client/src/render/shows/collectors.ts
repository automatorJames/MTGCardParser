import type { Collectors } from '../../world/systems/collectors.ts'
import type { Show } from './show.ts'

/** Two small cards going round each other over the head of one who collects, for as long as they haven't swapped today. */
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
      const { g } = over, k = 3, turn = Math.floor(clock * 6) / 6
      // The one behind first.
      const cards = [0, 1].map(i => ({ x: Math.round(Math.cos(turn * 2.2 + i * Math.PI) * 4), z: Math.sin(turn * 2.2 + i * Math.PI), c: ['#e0b040', '#3f86c8'][i] })).sort((a, b) => a.z - b.z)
      for (const { x, z, c } of cards) {
        const u = Math.round(p.x) + (x - 3) * k, v = Math.round(p.y) + Math.round(z * 1.5 - 14) * k
        g.fillStyle = '#2a2030'; g.fillRect(u - k, v - k, 8 * k, 10 * k)
        g.fillStyle = '#fff6dc'; g.fillRect(u, v, 6 * k, 8 * k)
        g.fillStyle = c; g.fillRect(u + k, v + k, 4 * k, 3 * k)
        g.fillStyle = '#b8a888'; g.fillRect(u + k, v + 5 * k, 4 * k, k)
      }
    },
  }
}

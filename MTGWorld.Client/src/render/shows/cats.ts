import type { Cats } from '../../world/systems/cats.ts'
import type { Show } from './show.ts'

/** One can see that a cat is asleep, and hear it, nearly. */
export const cats = (): Show => ({
  name: 'cats',
  overlay(sim, { g }, view) {
    const all = (sim.systems.find(s => s.name === 'cats') as Cats | undefined)?.here ?? []
    for (const c of all) {
      if (c.doing !== 'sleep' || Math.hypot(c.who.x - sim.player.x, c.who.y - sim.player.y) > 12) continue
      for (let i = 0; i < 2; i++) {
        const t = (sim.time * 0.45 + i / 2 + c.who.id * 0.3) % 1, p = view.project(c.who.x + 0.25 + t * 0.35, c.who.y, 0.55 + t * 0.7)
        if (!p) continue
        const s = Math.round(4 + t * 5), x = Math.round(p.x), y = Math.round(p.y)
        g.globalAlpha = Math.sin(t * Math.PI)
        for (const [d, color] of [[2, '#1d1426'], [0, '#fff6dc']] as const) { g.fillStyle = color; g.fillRect(x - d, y - d, s + d * 2, 2 + d * 2); g.fillRect(x - d, y + s - d, s + d * 2, 2 + d * 2); for (let k = 0; k < s; k += 2) g.fillRect(x + s - 2 - k * ((s - 2) / s) - d, y + k - d, 3 + d * 2, 2 + d * 2) }
        g.globalAlpha = 1
      }
    }
  },
})

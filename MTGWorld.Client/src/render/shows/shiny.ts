import { heightOf } from '../../art/bestiary.ts'
import { hex } from '../../art/pixels.ts'
import type { Show } from './show.ts'

/** A star of four points, the size in pixels from its middle to its tips. */
export function star(g: CanvasRenderingContext2D, x: number, y: number, r: number, color: string) {
  x = Math.round(x); y = Math.round(y); r = Math.round(r)
  g.fillStyle = color
  g.fillRect(x - 1, y - r, 2, r * 2); g.fillRect(x - r, y - 1, r * 2, 2)
  if (r > 5) g.fillRect(x - 3, y - 3, 6, 6)
}

const COLORS = ['#ffffff', '#fff2a8', '#ffc7ee', '#b8f4ff']

/** Glitter over whoever is a shiny one. */
export const shiny = (): Show => ({
  name: 'shiny',
  happened(h, over) { if (h.kind === 'glitter') over.burst(h.x, h.y, 7, hex('#fff2a8'), 1.1, 2.6, 4, 1) },
  overlay(sim, { g }, view) {
    for (const a of sim.actors) {
      if (!a.look.startsWith('shiny/') || Math.hypot(a.x - sim.player.x, a.y - sim.player.y) > 24) continue
      const tall = heightOf(a.look) * a.size
      // Each star has its own time to come and go, and comes back somewhere else.
      for (let i = 0; i < 7; i++) {
        const t = sim.time * 0.9 + i / 7 + a.id, n = Math.floor(t), age = t - n, s = n * 12.9898 + i * 78.233, u = Math.sin(s) * 43758.5453, v = Math.sin(s + 4.1) * 24634.6345
        const p = view.project(a.x + ((u - Math.floor(u)) - 0.5) * (0.7 + tall * 0.6), a.y, a.z + 0.15 + (v - Math.floor(v)) * tall)
        if (p) star(g, p.x, p.y, Math.sin(age * Math.PI) * 9, COLORS[(n + i) % 4])
      }
    }
  },
})

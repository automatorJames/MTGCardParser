import { hex } from '../../art/pixels.ts'
import { SINGING, type Stones } from '../../world/systems/stones.ts'
import { star } from './shiny.ts'
import type { Show } from './show.ts'

/** Each singing stone has a color of its own, from the lowest to the highest. */
const COLORS = ['#7fa8ff', '#6fe3d0', '#a6ee7a', '#ffe066', '#ff9ac2']

/** The stones that sing light up as they do, and one that is waited for, after a few wrong ones, glimmers. */
export const stones = (): Show => ({
  name: 'stones',
  happened(h, over) {
    if (h.kind === 'resound') over.burst(h.x, h.y, 6, hex(COLORS[h.force]), 0.9, 2.8, 4, 1.1)
    else if (h.kind === 'bonk') over.cry('bonk', h.x, h.y, { up: 1.7, size: 22 })
    else if (h.kind === 'chorus') for (let i = 0; i < 5; i++) over.burst(h.x + SINGING[i].x, h.y + SINGING[i].y, 16, hex(COLORS[i]), 1.6, 6, 6, 1)
  },
  overlay(sim, { g }, view) {
    const me = sim.systems.find(s => s.name === 'stones') as Stones | undefined, ring = me?.ring ?? sim.near
    if (!me || !ring || ring.kind !== 'shrine') return
    g.save()
    SINGING.forEach((s, i) => {
      const p = view.project(ring.x + s.x, ring.y + s.y, 0.75), low = view.project(ring.x + s.x, ring.y + s.y, 0)
      if (!p || !low) return
      const since = sim.time - me.rung[i], lit = Math.max(0, 1 - since / 0.7), hint = me.doing === 'wait' && me.missed > 1 && me.tune[me.got] === i ? 0.35 + 0.25 * Math.sin(sim.time * 6) : 0
      const glow = Math.max(lit, hint, me.ring ? 0.16 : 0), r = (low.y - p.y) * (0.8 + lit * 0.9)
      if (glow <= 0) return
      g.globalCompositeOperation = 'lighter'
      const light = g.createRadialGradient(p.x, p.y, 2, p.x, p.y, r)
      light.addColorStop(0, `${COLORS[i]}${Math.round(glow * 210).toString(16).padStart(2, '0')}`); light.addColorStop(1, `${COLORS[i]}00`)
      g.fillStyle = light
      g.fillRect(p.x - r, p.y - r, r * 2, r * 2)
      g.globalCompositeOperation = 'source-over'
      if (lit > 0.3) star(g, p.x, p.y, lit * 14, '#ffffff')
      // A note floats up out of it.
      if (since < 0.9) {
        const y = p.y - 26 - since * 46, x = p.x + Math.sin(since * 6 + i) * 6
        g.globalAlpha = 1 - since / 0.9
        for (const [d, c] of [[2, '#1d1426'], [0, COLORS[i]]] as const) { g.fillStyle = c; g.fillRect(x - 6 - d, y - d, 9 + d * 2, 7 + d * 2); g.fillRect(x + 1 - d, y - 14 - d, 3 + d * 2, 16 + d * 2); g.fillRect(x + 1 - d, y - 14 - d, 9 + d * 2, 4 + d * 2) }
        g.globalAlpha = 1
      }
    })
    // How much of it there is, and how much has been given back.
    const top = me.ring && me.doing !== 'play' ? view.project(ring.x, ring.y, 2.5) : null
    if (top) for (let n = 0; n < me.long(); n++) {
      const x = Math.round(top.x + (n - (me.long() - 1) / 2) * 20)
      g.fillStyle = '#1d1426'; g.fillRect(x - 7, top.y - 7, 14, 14)
      g.fillStyle = n < me.got ? COLORS[me.tune[n]] : '#5a4d68'; g.fillRect(x - 4, top.y - 4, 8, 8)
    }
    g.restore()
  },
})

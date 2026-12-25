import { fishingOn } from '../../world/systems/fishing.ts'
import type { Show } from './show.ts'

/** The rod, the line and the bob, which are drawn flat over the picture, as fine lines would be lost in it. */
export function fishing(): Show {
  let clock = 0
  return {
    name: 'fishing',
    happened(h, over) {
      if (h.kind === 'plop') { over.ripple(h.x, h.y, 0.7); over.burst(h.x, h.y, 6, [226, 246, 255], 0.7, 1.8, 4) }
      if (h.kind === 'nibble') over.ripple(h.x, h.y, 0.45)
      if (h.kind === 'bite') { over.ripple(h.x, h.y, 1.1); over.burst(h.x, h.y, 14, [226, 246, 255], 1.1, 2.8, 5); over.cry('!', h.x, h.y, { up: 0.9, size: 34, color: '#ff5a3c' }) }
      if (h.kind === 'haul') { over.ripple(h.x, h.y, 1.4); over.burst(h.x, h.y, 26, [226, 246, 255], 1.4, 4.4, 6) }
    },
    overlay(sim, over, view, dt) {
      const { line: l } = fishingOn(sim), { g } = over, p = sim.player
      clock += dt
      if (!l) return
      const dx = Math.cos(l.way), dy = Math.sin(l.way), side = Math.abs(dx) > 0.5
      // Thrown back over the shoulder for a moment, and then out; and up again with whatever is on it.
      const swing = l.phase === 'cast' ? Math.min(1, l.t / 0.25) : 1, up = l.phase === 'haul' ? 1.1 : l.phase === 'bite' ? 0.35 : 0
      const hand = view.project(p.x + dx * 0.25 + (side ? 0 : 0.3), p.y + dy * 0.1, 0.75), tip = view.project(p.x + dx * (0.25 + 1.05 * swing) + (side ? 0 : 0.42), p.y + dy * (0.2 + 0.8 * swing), 1.75 - 0.3 * swing + up * 0.35)
      const t = l.phase === 'cast' ? Math.min(1, l.t / 0.55) : 1, hauled = l.phase === 'haul' ? Math.min(1, l.t / 0.5) : 0
      const bx = p.x + (l.x - p.x) * t * (1 - hauled), by = p.y + (l.y - p.y) * t * (1 - hauled), down = l.phase === 'bite' ? 0.24 : l.dip > 0 ? 0.1 : 0
      const bob = view.project(bx, by, (l.phase === 'cast' ? Math.sin(t * Math.PI) * 1.3 : 0) + (hauled ? Math.sin(hauled * Math.PI) * 1.6 + 0.5 : 0.02) - down + (l.phase === 'wait' ? Math.sin(clock * 2.4) * 0.025 : 0))
      if (!hand || !tip || !bob) return
      g.lineCap = 'round'
      for (const [w, c] of [[7, '#20182a'], [3.5, '#c89a5e']] as const) { g.strokeStyle = c; g.lineWidth = w; g.beginPath(); g.moveTo(hand.x, hand.y); g.quadraticCurveTo((hand.x + tip.x) / 2 + (up ? -4 : 0), (hand.y + tip.y) / 2 - 8 - up * 14, tip.x, tip.y); g.stroke() }
      const slack = l.phase === 'wait' ? 26 : l.phase === 'cast' ? 34 * t : 2
      g.strokeStyle = '#f4f1ffcc'; g.lineWidth = 1.5; g.beginPath(); g.moveTo(tip.x, tip.y); g.quadraticCurveTo((tip.x + bob.x) / 2, (tip.y + bob.y) / 2 + slack, bob.x, bob.y - 8); g.stroke()
      if (l.phase === 'bite') return
      for (const [x, y, w, h, c] of [[-6, -13, 12, 16, '#20182a'], [-4, -11, 8, 6, '#e0483c'], [-4, -5, 8, 6, '#fff6dc'], [-1, -17, 3, 5, '#20182a']] as const) { g.fillStyle = c; g.fillRect(Math.round(bob.x + x), Math.round(bob.y + y), w, l.dip > 0 && y > -6 ? h / 2 : h) }
    },
  }
}

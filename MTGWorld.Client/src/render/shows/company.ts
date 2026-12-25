import type { Overlay } from '../../overlay.ts'
import { companyOn } from '../../world/systems/company.ts'
import { heightOf } from '../../art/bestiary.ts'
import type { Show } from './show.ts'

const HEART = ['.##.##.', '#######', '#######', '.#####.', '..###..', '...#...']

/** Draws a small picture of rows, each mark a square so large, with a dark edge. */
export function stamp(over: Overlay, rows: string[], x: number, y: number, k: number, color: string, alpha = 1) {
  const { g } = over, w = rows[0].length
  g.globalAlpha = alpha
  for (const pass of [0, 1]) rows.forEach((row, j) => [...row].forEach((c, i) => {
    if (c !== '#') return
    g.fillStyle = pass ? color : '#20182a'
    const u = Math.round(x + (i - w / 2) * k), v = Math.round(y + j * k)
    if (pass) g.fillRect(u, v, k, k); else g.fillRect(u - 2, v - 2, k + 4, k + 4)
  }))
  g.globalAlpha = 1
}

/** What is to be seen of the small one that follows the player: hearts, dirt, and sleep. */
export function company(): Show {
  let hearts: { x: number; y: number; age: number; way: number }[] = [], clock = 0
  return {
    name: 'company',
    happened(h, over) {
      if (h.kind === 'pet') for (let i = 0; i < 3; i++) hearts.push({ x: h.x, y: h.y, age: -i * 0.16, way: (i - 1) * 0.35 })
      if (h.kind === 'scrabble') over.burst(h.x, h.y, 5, [122, 88, 60], 1.6, 2.4, 5)
      if (h.kind === 'poof') over.burst(h.x, h.y, 14, [236, 230, 244], 1.8, 1.4, 6)
    },
    overlay(sim, over, view, dt) {
      clock += dt
      const { pet, doing, look } = companyOn(sim)
      hearts = hearts.filter(h => (h.age += dt) < 1.1)
      for (const h of hearts) { const at = h.age > 0 && view.project(h.x + h.way * h.age, h.y, 0.8 + h.age * 0.9); if (at) stamp(over, HEART, at.x, at.y, 3, '#ff6f91', Math.min(1, (1.1 - h.age) * 3)) }
      if (!pet || doing !== 'naps') return
      const top = heightOf(look!) * pet.size
      for (let i = 0; i < 3; i++) { const t = (clock * 0.45 + i / 3) % 1, at = view.project(pet.x + 0.15 + t * 0.4, pet.y, top + t * 0.7); if (at) over.text('z', at.x, at.y, 12 + t * 12, Math.sin(t * Math.PI), '#e6dcf2') }
    },
  }
}

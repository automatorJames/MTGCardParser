import { Model } from '../../../art/models.ts'
import { COLOR_ACCENT } from '../../../art/palette.ts'
import { hex, lit, type RGB } from '../../../art/pixels.ts'
import { type Light, shaft } from '../inside.ts'
import type { Stage, V3 } from './frame.ts'

// What makes a castle of a dungeon: banners of whoever has it now, a carpet up to their champion, suits of armor that would
// like it to be thought they are only that, and daylight from windows somewhere up out of sight.

const GOLD = hex('#e2b84c'), STEEL = hex('#a9afbd')

function banner(m: Model, x: number, z: number, c: RGB) {
  m.tube([x - 0.42, 1.86, z + 0.1], [x + 0.42, 1.86, z + 0.1], 0.03, 0.03, 6, GOLD)
  const cloth = (x0: number, x1: number, y0: number, y1: number, k: number, out = 0.1) => m.quad([x + x0, y0, z + out], [x + x1, y0, z + out], [x + x1, y1, z + out], [x + x0, y1, z + out], lit(c, k))
  for (let i = 0; i < 6; i++) { const u = -0.34 + i * 0.113; cloth(u, u + 0.113, 0.72, 1.84, i % 2 ? 0.92 : 1.06) }
  for (const s of [-1, 1]) m.tri(...([[x + (s < 0 ? -0.34 : 0), 0.72, z + 0.1], [x + (s < 0 ? -0.17 : 0.17), 0.48, z + 0.1], [x + (s < 0 ? 0 : 0.34), 0.72, z + 0.1]] as [V3, V3, V3]), c)
  // A crown on it, a little large for anybody.
  m.box(x - 0.17, 1.16, z + 0.105, 0.34, 0.11, 0.012, GOLD); for (const u of [-0.13, 0, 0.13]) m.tri([x + u - 0.05, 1.27, z + 0.115], [x + u + 0.05, 1.27, z + 0.115], [x + u, 1.42, z + 0.115], GOLD)
}
function armor(c: RGB, r: () => number): Model {
  const m = new Model()
  m.box(-0.26, 0, -0.22, 0.52, 0.14, 0.44, lit(STEEL, 0.55)); for (const s of [-1, 1]) { m.tube([s * 0.1, 0.14, 0], [s * 0.1, 0.55, 0], 0.075, 0.085, 7, STEEL); m.box(s * 0.1 - 0.07, 0.14, -0.05, 0.14, 0.07, 0.2, lit(STEEL, 0.85)); m.tube([s * 0.27, 0.98, 0], [s * 0.3, 0.6, 0.08], 0.065, 0.06, 7, lit(STEEL, 0.95)); m.soft(s * 0.25, 1.02, 0, 0.12, 0.1, 0.12, lit(STEEL, 1.15), r) }
  m.tube([0, 0.52, 0], [0, 1.06, 0], 0.17, 0.23, 9, lit(STEEL, 1.05)); m.box(-0.16, 0.42, -0.1, 0.32, 0.16, 0.2, c); m.soft(0, 1.24, 0, 0.145, 0.17, 0.15, lit(STEEL, 1.12), r); m.box(-0.1, 1.23, 0.11, 0.2, 0.035, 0.05, hex('#1a1420')); m.soft(0, 1.45, -0.05, 0.05, 0.15, 0.13, c, r)
  m.tube([0.34, 0, 0.12], [0.34, 1.7, 0.12], 0.025, 0.025, 6, hex('#7a5638')); m.box(0.24, 1.45, 0.11, 0.2, 0.26, 0.02, lit(STEEL, 1.2))
  return m
}

export function dress(s: Stage, r: () => number) {
  const { d, kit, area } = s, c = hex(COLOR_ACCENT[d.land]), m = new Model(), last = d.rooms.find(o => o.role === 'boss')!
  for (const w of s.walls) if (w.front && w.i % 3 === 1 && s.walls.some(o => o.j === w.j && o.i === w.i - 1 && o.front) && s.walls.some(o => o.j === w.j && o.i === w.i + 1 && o.front)) banner(m, w.i + 0.5, w.j + 1.24, c)
  // The carpet, from the door of the last room up to the great chest.
  const x = last.x, y1 = last.y1 + 1
  m.box(x - 0.8, 0.005, last.y0 + 2, 1.6, 0.012, y1 - last.y0 - 2, lit(GOLD, 0.85)); m.box(x - 0.68, 0.008, last.y0 + 2, 1.36, 0.014, y1 - last.y0 - 2, lit(c, 0.8))
  kit.add(m)
  for (const [i, k] of [[last.x0 + 1, 1.5], [last.x1, 1.5], [last.x0 + 1, 5.5], [last.x1, 5.5]] as const) if (!area.sites.some(o => Math.hypot(o.x - i, o.y - last.y0 - k) < 1)) s.put(armor(c, r), i + (i > last.x ? 0.4 : -0.4), last.y0 + k)
  for (const o of d.rooms) if (o.role !== 'entry') for (const u of [-2.6, 1.4]) kit.group.add(kit.soft(shaft([[o.x + u, 2.6, o.y0], [o.x + u + 1.2, 2.6, o.y0]], [[o.x + u + 0.6, 0.02, o.y0 + 3.4], [o.x + u + 2.1, 0.02, o.y0 + 3.4]], '#fff0c8'), 0.08))
}
/** The same light, by day. */
export const daylight = (m: Light): Light => ({ ...m, light: m.light.map(v => Math.round(v * 0.45 + 255 * 0.55)) as RGB, bright: Math.min(0.75, m.bright * 1.7), haze: m.haze * 0.5 })

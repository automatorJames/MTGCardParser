import { Model } from '../models.ts'
import { COLOR_ACCENT } from '../palette.ts'
import { hex, lit, mix } from '../pixels.ts'

/** A small kiosk with today's paper hung out along the front, a stack of it, and a globe on top that has seen better maps. */
export function newsstandModel(region: number): Model {
  const m = new Model(), own = hex(COLOR_ACCENT[region] ?? '#b98adf'), wood = mix(hex('#3f5a4e'), own, 0.25), dark = lit(wood, 0.6), page = hex('#f1e8cf'), ink = hex('#3a3340'), brass = hex('#d9a441')
  m.box(-0.62, 0, -0.38, 1.24, 0.72, 0.62, wood); m.box(-0.68, 0.72, -0.42, 1.36, 0.07, 0.76, lit(wood, 1.3))
  for (const x of [-0.6, 0.52]) m.box(x, 0.79, -0.36, 0.08, 0.95, 0.08, dark)
  m.box(-0.6, 0.79, -0.38, 1.2, 0.95, 0.05, dark)
  // Panels along the bottom, and the name in marks above.
  for (let i = 0; i < 3; i++) m.box(-0.54 + i * 0.37, 0.12, 0.235, 0.32, 0.48, 0.02, lit(wood, 0.78))
  m.quad([-0.78, 1.72, 0.42], [0.78, 1.72, 0.42], [0.78, 2.02, -0.44], [-0.78, 2.02, -0.44], own); m.quad([0.78, 1.7, 0.42], [-0.78, 1.7, 0.42], [-0.78, 2.0, -0.44], [0.78, 2.0, -0.44], lit(own, 0.55))
  m.box(-0.78, 1.55, 0.4, 1.56, 0.2, 0.04, page); for (let i = 0; i < 9; i++) if (i !== 3) m.box(-0.66 + i * 0.15, 1.6, 0.44, 0.09, 0.1, 0.01, ink)
  // Three of the latest, pegged to a string.
  for (let i = 0; i < 3; i++) {
    const x = -0.5 + i * 0.36, y = 0.98 + (i % 2) * 0.05
    m.box(x, y, -0.3, 0.28, 0.44, 0.02, page); m.box(x + 0.03, y + 0.35, -0.278, 0.22, 0.05, 0.01, ink); m.box(x + 0.03, y + 0.17, -0.278, 0.1, 0.14, 0.01, lit(ink, 1.2))
    for (let j = 0; j < 3; j++) m.box(x + 0.16, y + 0.17 + j * 0.05, -0.278, 0.09, 0.02, 0.01, lit(ink, 1.3))
    m.box(x + 0.12, y + 0.42, -0.28, 0.03, 0.06, 0.02, brass)
  }
  // The rest of them, under a stone in case of news.
  for (let i = 0; i < 6; i++) m.box(-0.45 + (i % 2) * 0.02, 0.79 + i * 0.035, -0.12 + (i % 3) * 0.01, 0.42, 0.032, 0.32, i % 2 ? page : lit(page, 0.88))
  m.box(-0.3, 1.0, 0, 0.13, 0.08, 0.11, hex('#8d94a3')); m.box(-0.4, 1.0, -0.06, 0.32, 0.005, 0.05, ink)
  m.tube([0.35, 0.79, 0.02], [0.35, 0.92, 0.02], 0.09, 0.09, 8, brass); m.tube([0.35, 0.92, 0.02], [0.35, 0.95, 0.02], 0.1, 0.1, 8, lit(brass, 0.6))
  m.tube([0, 1.86, -0.05], [0, 2.05, -0.05], 0.03, 0.03, 6, brass)
  m.soft(0, 2.24, -0.05, 0.2, 0.2, 0.2, hex('#7fb0c8'), () => 0.5); m.box(-0.12, 2.24, 0.12, 0.14, 0.12, 0.03, hex('#7fae62')); m.box(0.05, 2.14, 0.11, 0.1, 0.08, 0.03, hex('#7fae62'))
  return m
}

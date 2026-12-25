import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { COLOR_ACCENT } from '../palette.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'

const WOOD = hex('#8a5a3a'), DARK = hex('#4a2f26'), BRASS = hex('#d9a441'), INK = hex('#2b2233'), CREAM = hex('#f3e6c4')

/** A hat for a shelf: a brim, a crown and a band, or a cone with a star's worth of glow on top. */
function hat(m: Model, x: number, y: number, z: number, k: number, c: RGB, band: RGB, cone = false) {
  m.tube([x, y, z], [x, y + 0.03 * k, z], 0.2 * k, 0.2 * k, 10, c)
  if (cone) { m.tube([x, y + 0.03 * k, z], [x + 0.03, y + 0.42 * k, z], 0.13 * k, 0, 9, c); m.box(x + 0.03 - 0.03 * k, y + 0.4 * k, z - 0.03 * k, 0.06 * k, 0.06 * k, 0.06 * k, band, 'glow') }
  else { m.tube([x, y + 0.03 * k, z], [x, y + 0.24 * k, z], 0.115 * k, 0.135 * k, 10, c); m.tube([x, y + 0.045 * k, z], [x, y + 0.09 * k, z], 0.125 * k, 0.128 * k, 10, band) }
}

/** The hatter's cart: a striped awning over two shelves of hats, a mirror at one end, and a hat on the roof that nobody could wear. */
export function hatterModel(region: number): Model {
  const m = new Model(), r = rng(31), own = hex(COLOR_ACCENT[region] ?? '#b98adf'), cloth = mix(own, hex('#7a3f8f'), 0.45), many = ['#d8573f', '#3f8fb0', '#e5b83f', '#5f9a4c', '#8d5fb5', '#e88aa8', '#46405a'].map(hex)
  // The cart, on wheels that haven't turned in years.
  m.box(-1.25, 0.32, -0.3, 2.5, 0.5, 0.75, WOOD); m.box(-1.32, 0.8, -0.36, 2.64, 0.08, 0.88, lit(WOOD, 1.25))
  for (let i = 0; i < 5; i++) m.box(-1.2 + i * 0.5, 0.38, 0.44, 0.4, 0.38, 0.03, i % 2 ? cloth : CREAM)
  for (const x of [-0.85, 0.85]) { m.tube([x, 0.32, 0.46], [x, 0.32, 0.56], 0.32, 0.32, 12, DARK); m.tube([x, 0.32, 0.55], [x, 0.32, 0.6], 0.22, 0.22, 12, WOOD); m.tube([x, 0.32, 0.59], [x, 0.32, 0.64], 0.07, 0.07, 8, BRASS) }
  // Posts, the shelf behind and the awning.
  for (const x of [-1.22, 1.14]) { m.box(x, 0.88, -0.32, 0.08, 1.5, 0.08, DARK); m.box(x, 0.88, 0.36, 0.08, 1.15, 0.08, DARK) }
  m.box(-1.2, 0.88, -0.36, 2.4, 1.3, 0.05, lit(WOOD, 0.72)); m.box(-1.18, 1.42, -0.32, 2.36, 0.05, 0.36, lit(WOOD, 1.15))
  for (let i = 0; i < 8; i++) {
    const x = -1.4 + i * 0.35, X = x + 0.35, c = i % 2 ? CREAM : cloth
    m.quad([x, 2.02, 0.72], [X, 2.02, 0.72], [X, 2.46, -0.4], [x, 2.46, -0.4], c); m.quad([X, 2.0, 0.72], [x, 2.0, 0.72], [x, 2.44, -0.4], [X, 2.44, -0.4], lit(c, 0.6))
    m.tri([x, 2.02, 0.72], [x + 0.175, 1.86, 0.73], [X, 2.02, 0.72], lit(c, 0.92))
  }
  for (let i = 0; i < 5; i++) hat(m, -0.95 + i * 0.47, 1.47, -0.14, 0.95 + r() * 0.2, many[(i * 3) % 7], many[(i * 3 + 2) % 7], i === 3)
  for (let i = 0; i < 4; i++) hat(m, -1 + i * 0.5, 0.88 + (i % 2) * 0.1, 0.18, 1.05, many[(i * 2 + 1) % 7], CREAM, i === 1)
  // A mirror on the counter, to be disappointed in.
  m.box(0.86, 0.88, 0.02, 0.34, 0.52, 0.06, BRASS); m.box(0.89, 0.92, 0.075, 0.28, 0.44, 0.02, hex('#cfe9f2'), 'glow')
  // The hat on the roof.
  const y = 2.36
  m.tube([0, y, -0.1], [0.02, y + 0.07, -0.1], 0.72, 0.74, 16, INK); m.tube([0.02, y + 0.06, -0.1], [0.12, y + 0.92, -0.14], 0.43, 0.5, 16, INK); m.tube([0.03, y + 0.1, -0.1], [0.05, y + 0.27, -0.11], 0.452, 0.462, 16, cloth)
  m.quad([0.2, y + 0.16, 0.36], [0.52, y + 0.12, 0.26], [0.58, y + 0.46, 0.24], [0.26, y + 0.5, 0.35], CREAM); m.quad([0.27, y + 0.24, 0.385], [0.47, y + 0.215, 0.32], [0.48, y + 0.26, 0.318], [0.28, y + 0.29, 0.383], INK)
  return m
}

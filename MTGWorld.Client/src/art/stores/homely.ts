import { Model } from '../models.ts'
import { hex, lit, type RGB } from '../pixels.ts'
import { INK, type V3 } from './kit.ts'

// The cat, the hen and the armchair, as they are met in many a house. They are seen no bigger than a thumbnail, so each is made of few large shapes in few plain colors, and looks at whoever comes in.

const mid = () => 0.5, PINK = hex('#e88a90'), WHITE = hex('#fff6e6')
/** What cats come in: the coat, the bib and paws, and the eyes. */
export const COATS: readonly [RGB, RGB, RGB][] = [['#f0963c', '#fff2dc', '#3f8a4a'], ['#3a3644', '#fff6ea', '#f0c040'], ['#a8acb8', '#ffffff', '#3f86c8'], ['#f6ead6', '#ffffff', '#3f86c8'], ['#8a5a3c', '#f0d8b8', '#8ac048'], ['#d8d0c8', '#4a3a3a', '#3f8ac8']].map(c => c.map(hex) as [RGB, RGB, RGB])

/** Her head by itself, looking south: two big ears, two big eyes. shut is for one who sleeps. */
export function catHead(m: Model, x: number, y: number, z: number, k: number, coat = 0, shut = false) {
  const [fur, pale, eyes] = COATS[coat % COATS.length]
  m.soft(x, y, z, 0.25 * k, 0.21 * k, 0.2 * k, fur, mid)
  for (const s of [-1, 1]) {
    const a: V3 = [x + s * 0.06 * k, y + 0.14 * k, z + 0.02 * k], b: V3 = [x + s * 0.25 * k, y + 0.08 * k, z + 0.02 * k], c: V3 = [x + s * 0.23 * k, y + 0.38 * k, z]
    m.tri(a, b, c, fur); m.tri(b, a, c, lit(fur, 0.7))
    const q = (p: V3): V3 => [x + s * 0.18 * k + (p[0] - x - s * 0.18 * k) * 0.55, y + 0.19 * k + (p[1] - y - 0.19 * k) * 0.55, z + 0.03 * k]; m.tri(q(a), q(b), q(c), PINK); m.tri(q(b), q(a), q(c), PINK)
    if (shut) { m.box(x + s * 0.11 * k - 0.055 * k, y + 0.01 * k, z + 0.17 * k, 0.11 * k, 0.025 * k, 0.03 * k, INK) }
    else { m.soft(x + s * 0.11 * k, y + 0.03 * k, z + 0.165 * k, 0.065 * k, 0.075 * k, 0.04 * k, lit(eyes, 1.25), mid); m.box(x + s * 0.11 * k - 0.018 * k, y - 0.02 * k, z + 0.2 * k, 0.036 * k, 0.1 * k, 0.012 * k, INK) }
    for (const j of [0, 1]) m.box(s > 0 ? x + 0.12 * k : x - 0.34 * k, y - (0.05 + j * 0.05) * k, z + 0.17 * k, 0.22 * k, 0.014 * k, 0.012 * k, WHITE)
  }
  m.soft(x, y - 0.075 * k, z + 0.16 * k, 0.1 * k, 0.07 * k, 0.07 * k, pale, mid); m.box(x - 0.03 * k, y - 0.045 * k, z + 0.215 * k, 0.06 * k, 0.035 * k, 0.02 * k, PINK)
}
/** She sits, with her tail about her; or lies with her head up. Three stripes, or none, by the coat. */
export function cat(m: Model, x: number, y: number, z: number, k = 1, coat = 0, pose: 'sits' | 'lies' = 'sits', shut = false, headless = false) {
  const [fur, pale] = COATS[coat % COATS.length], dark = lit(fur, 0.68)
  if (pose === 'sits') {
    m.soft(x, y + 0.24 * k, z - 0.04 * k, 0.25 * k, 0.27 * k, 0.24 * k, fur, mid); m.soft(x, y + 0.42 * k, z, 0.17 * k, 0.24 * k, 0.16 * k, fur, mid); m.soft(x, y + 0.38 * k, z + 0.09 * k, 0.11 * k, 0.18 * k, 0.1 * k, pale, mid)
    for (const s of [-1, 1]) { m.tube([x + s * 0.08 * k, y + 0.3 * k, z + 0.13 * k], [x + s * 0.08 * k, y + 0.03 * k, z + 0.19 * k], 0.055 * k, 0.055 * k, 7, fur); m.soft(x + s * 0.08 * k, y + 0.035 * k, z + 0.22 * k, 0.07 * k, 0.045 * k, 0.08 * k, pale, mid) }
    const t: V3[] = [[0.16, 0.06, -0.14], [0.36, 0.05, -0.04], [0.42, 0.06, 0.14], [0.3, 0.06, 0.26]]; for (let i = 1; i < 4; i++) m.tube([x + t[i - 1][0] * k, y + t[i - 1][1] * k, z + t[i - 1][2] * k], [x + t[i][0] * k, y + t[i][1] * k, z + t[i][2] * k], 0.06 * k, 0.058 * k, 7, i === 3 ? pale : fur)
    if (!headless) catHead(m, x, y + 0.74 * k, z + 0.05 * k, k * 1.08, coat, shut)
  } else {
    m.soft(x + 0.1 * k, y + 0.17 * k, z, 0.42 * k, 0.19 * k, 0.24 * k, fur, mid); if (coat % 2 === 0) for (let i = 0; i < 3; i++) m.tube([x + (0.08 + i * 0.13) * k, y + 0.18 * k, z - 0.02 * k], [x + (0.13 + i * 0.13) * k, y + 0.18 * k, z - 0.02 * k], 0.196 * k, 0.19 * k, 12, dark)
    for (const s of [0, 1]) m.soft(x - (0.36 - s * 0.16) * k, y + 0.045 * k, z + 0.22 * k, 0.07 * k, 0.05 * k, 0.12 * k, pale, mid)
    const t: V3[] = [[0.46, 0.12, 0], [0.62, 0.08, 0.14], [0.52, 0.07, 0.28], [0.3, 0.07, 0.3]]; for (let i = 1; i < 4; i++) m.tube([x + t[i - 1][0] * k, y + t[i - 1][1] * k, z + t[i - 1][2] * k], [x + t[i][0] * k, y + t[i][1] * k, z + t[i][2] * k], 0.06 * k, 0.055 * k, 7, i === 3 ? pale : fur)
    if (!headless) catHead(m, x - 0.26 * k, y + 0.36 * k, z + 0.1 * k, k * 1.08, coat, shut)
  }
}
export function hen(m: Model, x: number, y: number, z: number, k = 1, c: RGB = WHITE, sits = false) {
  const up = sits ? 0 : 0.14, red = hex('#e0463a'), beak = hex('#f0a030')
  m.soft(x, y + (0.2 + up) * k, z, 0.25 * k, 0.2 * k, 0.19 * k, c, mid); m.tube([x - 0.16 * k, y + (0.24 + up) * k, z], [x - 0.34 * k, y + (0.48 + up) * k, z], 0.11 * k, 0.05 * k, 6, lit(c, 0.82)); m.tube([x + 0.12 * k, y + (0.24 + up) * k, z], [x + 0.2 * k, y + (0.5 + up) * k, z], 0.12 * k, 0.09 * k, 8, c); m.soft(x + 0.21 * k, y + (0.54 + up) * k, z, 0.11 * k, 0.11 * k, 0.1 * k, c, mid)
  for (const j of [0, 1, 2]) m.soft(x + (0.15 + j * 0.06) * k, y + (0.66 + up) * k, z, 0.04 * k, 0.05 * k, 0.03 * k, red, mid); m.tube([x + 0.3 * k, y + (0.54 + up) * k, z], [x + 0.42 * k, y + (0.51 + up) * k, z], 0.05 * k, 0.005, 5, beak); m.soft(x + 0.3 * k, y + (0.45 + up) * k, z, 0.03 * k, 0.05 * k, 0.03 * k, red, mid); m.box(x + 0.22 * k, y + (0.55 + up) * k, z + 0.085 * k, 0.045 * k, 0.045 * k, 0.03 * k, INK)
  m.soft(x - 0.02 * k, y + (0.22 + up) * k, z + 0.16 * k, 0.15 * k, 0.1 * k, 0.05 * k, lit(c, 0.88), mid); if (!sits) for (const s of [-1, 1]) m.tube([x, y + 0.18 * k, z + s * 0.07 * k], [x + 0.02 * k, y, z + s * 0.07 * k], 0.018 * k, 0.018 * k, 4, beak)
}
/** A wing chair, that faces south: one color for the chair, a pale one for the seat. */
export function chair(m: Model, c: RGB = hex('#c8483c'), seat: RGB = hex('#ffe2b0')) {
  const rim = lit(c, 1.22), dark = lit(c, 0.72), WOOD = hex('#4a2f22')
  for (const x of [-0.45, 0.45]) for (const z of [-0.32, 0.36]) m.box(x - 0.05, 0, z - 0.05, 0.1, 0.16, 0.1, WOOD)
  m.box(-0.5, 0.14, -0.4, 1.0, 0.22, 0.82, dark); m.box(-0.36, 0.36, -0.2, 0.72, 0.16, 0.64, seat)
  m.box(-0.48, 0.3, -0.46, 0.96, 0.92, 0.2, c); m.tube([-0.48, 1.22, -0.36], [0.48, 1.22, -0.36], 0.13, 0.13, 10, rim); m.box(-0.34, 0.56, -0.265, 0.68, 0.56, 0.03, lit(c, 1.1))
  for (const s of [-1, 1]) { m.box(s * 0.47 - 0.11, 0.16, -0.4, 0.22, 0.5, 0.84, c); m.tube([s * 0.47, 0.68, -0.34], [s * 0.47, 0.68, 0.45], 0.14, 0.14, 10, rim); m.box(s * 0.5 - 0.07, 0.7, -0.44, 0.14, 0.5, 0.3, c) }
}

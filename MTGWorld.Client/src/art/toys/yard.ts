import { Model } from '../models.ts'
import { COLOR_ACCENT } from '../palette.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'

// What stands before the card shops (world/towns/yard.ts).

const WOOD = hex('#8a5f3a'), DARK = hex('#5a3d28'), CREAM = hex('#f6efdf'), STRAW = hex('#d9b75c'), INK = hex('#2d2835')
const CARDS = ['#f3ead0', '#3f86c8', '#4a4152', '#d0503a', '#4a9a52', '#e2b33c'].map(c => hex(c))

/** A table with a stool on either side and a duel laid out on it, under a parasol in the colors of the land. */
export function tableModel(region: number): Model {
  const m = new Model(), cloth = hex(COLOR_ACCENT[region] ?? '#b98adf'), top = 0.62
  for (const x of [-0.42, 0.34]) for (const z of [-0.26, 0.18]) m.box(x, 0, z, 0.08, top - 0.06, 0.08, DARK)
  m.box(-0.56, top - 0.06, -0.36, 1.12, 0.07, 0.72, WOOD); m.box(-0.48, top + 0.01, -0.3, 0.96, 0.012, 0.6, mix(cloth, INK, 0.35))
  // On each side a row of cards, a deck, and a few in front that have come into play; some of them are turned.
  const card = (x: number, z: number, k: RGB, turned = false) => { const [w, d] = turned ? [0.13, 0.095] : [0.095, 0.13]; m.box(x - w / 2, top + 0.022, z - d / 2, w, 0.008, d, INK); m.box(x - w / 2 + 0.012, top + 0.03, z - d / 2 + 0.012, w - 0.024, 0.006, d - 0.024, k) }
  for (const s of [-1, 1]) {
    for (let i = 0; i < 4; i++) { card(s * 0.36, -0.2 + i * 0.13, CARDS[(i + region) % 6], i === 1 || i === 3); if (i < 3) card(s * 0.16, -0.14 + i * 0.14, CARDS[(i * 2 + region + (s > 0 ? 1 : 3)) % 6], i === 2) }
    m.box(s * 0.36 - 0.05, top + 0.02, s * 0.22 - 0.065, 0.1, 0.09, 0.13, hex('#6b4a2a'))
    m.tube([s * 0.8, 0, 0], [s * 0.8, 0.36, 0], 0.13, 0.15, 7, DARK); m.tube([s * 0.8, 0.36, 0], [s * 0.8, 0.44, 0], 0.22, 0.22, 9, WOOD)
  }
  // A mug, because there is always one, too near to the edge.
  m.tube([0.02, top, 0.27], [0.02, top + 0.13, 0.27], 0.05, 0.055, 7, CREAM)
  m.tube([0, 0, -0.42], [0, 2, -0.42], 0.035, 0.03, 6, DARK)
  const n = 10; for (let i = 0; i < n; i++) { const p = (j: number, r: number, y: number): [number, number, number] => { const a = (j / n) * Math.PI * 2; return [Math.cos(a) * r, y, -0.42 + Math.sin(a) * r] }, k = i % 2 ? CREAM : cloth; m.tri(p(i + 1, 0.92, 1.68), p(i, 0.92, 1.68), [0, 2.06, -0.42], k); m.quad(p(i + 1, 0.94, 1.56), p(i, 0.94, 1.56), p(i, 0.92, 1.68), p(i + 1, 0.92, 1.68), lit(k, 0.86)) }
  return m
}

/** A rack with four brooms in it, in place of the bicycles of other card shops. */
export function rackModel(region: number): Model {
  const m = new Model(), accent = hex(COLOR_ACCENT[region] ?? '#b98adf')
  for (const x of [-0.62, 0.56]) { m.box(x, 0, -0.05, 0.07, 0.72, 0.08, DARK); m.box(x - 0.02, 0, -0.22, 0.1, 0.07, 0.5, DARK) }
  for (const y of [0.3, 0.66]) m.box(-0.62, y, -0.04, 1.25, 0.06, 0.06, WOOD)
  for (const [i, x] of [-0.44, -0.14, 0.16, 0.44].entries()) {
    const t = [0.05, -0.03, 0.06, -0.05][i], tall = [1.5, 1.28, 1.62, 1.36][i], z = 0.1, k = lit(STRAW, [1, 0.85, 1.12, 0.7][i])
    m.tube([x, 0.05, z + 0.02], [x + t * 0.3, 0.42, z], 0.14, 0.06, 7, k); m.tube([x + t * 0.3, 0.38, z], [x + t * 0.35, 0.45, z], 0.07, 0.06, 7, i % 2 ? accent : hex('#c8503f')); m.tube([x + t * 0.35, 0.42, z], [x + t, tall, z - 0.08], 0.03, 0.026, 6, lit(WOOD, [1.2, 0.8, 1, 1.35][i]))
    if (i === 0) m.tube([x + t + 0.06, 1.2, z - 0.02], [x + t + 0.06, 1.3, z - 0.02], 0.07, 0.03, 7, hex('#e6b94c'))
    if (i === 2) { for (let j = 0; j < 3; j++) m.box(x - 0.1 + j * 0.02, 0.5 + j * 0.13, z + 0.04, 0.2 - j * 0.03, 0.035, 0.05, hex('#8d92a0')); m.box(x - 0.05, 0.72, z + 0.07, 0.12, 0.13, 0.05, hex('#e6b94c')) }
  }
  return m
}

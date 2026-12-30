import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { boards, front, plot, sides } from '../stores/kit.ts'
import type { PieceArt } from './index.ts'

// The one room of the player's parents: everything in it has been mended, or ought to be.

const WOOD = hex('#8a7358'), DARK = hex('#4a3a2c'), PALE = hex('#a89070'), IRON = hex('#4a4650'), RUST = hex('#8a5a3a'), STRAW = hex('#c8a860'), CREAM = hex('#d8ccb0'), WALL = hex('#8f8068'), SACK = hex('#a8926c')
const RAGS = ['#8a6a5a', '#6a7a80', '#a08a60', '#7a6478', '#8f9a78'].map(hex)

export function hovelShell(region: number, w: number, h: number, seed: number): Model {
  const m = new Model(), r = rng(seed * 5 + 3), top = 2.35
  plot(m, region, w, h, hex('#8a7c6c'), seed)
  boards(m, w, h, hex('#7a6248'), 6)
  // Earth where boards are missing, and one that was laid across.
  for (const [x, z, a, b] of [[2.9, 2.6, 0.9, 0.34], [5.1, 5.1, 1.1, 0.36], [1.5, 3.4, 0.6, 0.34]]) m.box(x, 0.001, z, a, 0.004, b, hex('#4f3f30'))
  m.box(5.0, 0.004, 5.2, 0.4, 0.03, 0.2, PALE)
  // Boards behind, with daylight or the dark between them.
  m.box(0.75, 0, 0.7, w - 1.5, top, 0.2, hex('#3a3040')); m.box(0.7, top, 0.64, w - 1.4, 0.1, 0.42, DARK)
  for (let i = 0, n = Math.round((w - 2) / 0.29); i < n; i++) { const wide = (w - 2) / n, x = 1 + i * wide; m.box(x + 0.012, 0, 0.9, wide - 0.024 - (r() < 0.15 ? 0.05 : 0), top - r() * 0.08, 0.1, lit(WALL, 0.82 + r() * 0.3)) }
  m.box(1, 1.24, 1, w - 2, 0.09, 0.05, DARK)
  for (const x of [3.35, w - 1.14]) m.box(x, 0, 1, 0.13, top, 0.08, DARK)
  // A window with a sack for one of its panes; sheets of paper where the draft comes in.
  m.box(3.95, 1.0, 1, 0.98, 0.84, 0.06, DARK); m.box(4.02, 1.07, 1.03, 0.84, 0.7, 0.05, hex('#8a92b8'), 'glow'); m.box(4.42, 1.07, 1.05, 0.05, 0.7, 0.05, DARK); m.box(4.02, 1.4, 1.05, 0.84, 0.05, 0.05, DARK); m.box(4.47, 1.45, 1.06, 0.4, 0.33, 0.04, SACK)
  for (const [x, y, k] of [[2.62, 1.62, 0.34], [6.72, 1.5, 0.3], [5.3, 0.5, 0.36]]) { m.box(x, y, 1.0, k, k * 1.2, 0.012, lit(CREAM, 0.95)); for (let i = 0; i < 4; i++) m.box(x + 0.05, y + k * 0.25 * i + 0.06, 1.012, k - 0.1 - r() * 0.08, 0.018, 0.003, hex('#8f826a')) }
  sides(m, w, h, top, WALL, DARK, { low: 0.42 })
  for (const s of [0, 1]) for (let z = 1.2; z < h * 0.52; z += 0.62) m.box(s ? w - 1.02 : 1, 0, z, 0.02, top - 0.05, 0.03, lit(WALL, 0.6))
  front(m, w, h, WALL, DARK, hex('#ffcf80'), [hex('#6a5a48'), hex('#8a7a60')])
  return m
}

const stool = (m: Model, x: number, z: number, k = 1) => { for (const a of [0.6, 2.7, 4.8]) m.tube([x + Math.cos(a) * 0.17, 0, z + Math.sin(a) * 0.17], [x + Math.cos(a) * 0.1, 0.34 * k, z + Math.sin(a) * 0.1], 0.025, 0.03, 5, DARK); m.tube([x, 0.34 * k, z], [x, 0.4 * k, z], 0.2, 0.2, 9, WOOD) }
const plate = (m: Model, x: number, y: number, z: number, c: RGB) => { m.tube([x, y, z], [x, y + 0.02, z], 0.09, 0.13, 10, c) }
/** A bed with its head to the north: so wide, so long, on legs or on the floor. */
const bed = (m: Model, w: number, l: number, up: number, seed: number) => {
  const r = rng(seed), x = -w / 2, z = -l / 2
  if (up) { for (const [u, v] of [[0, 0], [w - 0.1, 0], [0, l - 0.1], [w - 0.1, l - 0.1]]) m.box(x + u, 0, z + v, 0.1, up + 0.12, 0.1, DARK); m.box(x, up - 0.02, z, w, 0.09, l, WOOD); m.box(x, up, z - 0.04, w, 0.5, 0.06, lit(WOOD, 0.9)) }
  m.box(x + 0.05, up + 0.07, z + 0.05, w - 0.1, 0.13, l - 0.1, STRAW)
  for (let i = 0; i < 26; i++) { const a = r() * 6.28, d = r() < 0.5; m.box(d ? x + r() * w : r() < 0.5 ? x - 0.05 : x + w - 0.05, up + 0.05 + r() * 0.1, d ? z + l - 0.06 : z + r() * l, 0.03 + Math.abs(Math.cos(a)) * 0.12, 0.02, 0.03 + Math.abs(Math.sin(a)) * 0.12, lit(STRAW, 0.85 + r() * 0.3)) }
  m.soft(0, up + 0.25, z + 0.26, w * 0.32, 0.07, 0.15, lit(CREAM, 0.92), r, 0.06)
  // A blanket of whatever there was, which doesn't reach the end.
  const n = Math.max(3, Math.round(w / 0.3)), long = Math.floor((l - 0.75) / 0.3)
  for (let j = 0; j < long; j++) for (let i = 0; i < n; i++) m.box(x + 0.02 + (i * (w - 0.04)) / n, up + 0.2, z + 0.5 + j * 0.3, (w - 0.04) / n - 0.006, 0.03 + r() * 0.015, 0.294, lit(RAGS[(i * 2 + j * 3 + (i * j) % 2) % 5], 0.85 + r() * 0.25))
}

export const HOVEL: PieceArt[] = [
  { piece: 'poor stove', model: () => {
    const m = new Model(), r = rng(4)
    for (const [x, z] of [[-0.36, -0.2], [0.3, -0.2], [-0.36, 0.26], [0.3, 0.26]]) m.box(x, 0, z, 0.07, 0.16, 0.07, IRON)
    m.box(-0.42, 0.16, -0.26, 0.84, 0.56, 0.6, IRON); m.box(-0.46, 0.72, -0.3, 0.92, 0.05, 0.68, lit(IRON, 1.25)); m.box(-0.24, 0.26, 0.33, 0.48, 0.3, 0.03, lit(IRON, 0.7)); m.box(-0.2, 0.3, 0.355, 0.4, 0.2, 0.015, hex('#ff8a3a'), 'glow')
    for (let i = 0; i < 4; i++) m.box(-0.17 + i * 0.1, 0.29, 0.365, 0.025, 0.22, 0.012, IRON)
    m.box(-0.42, 0.44, 0.335, 0.14, 0.16, 0.01, RUST)
    m.tube([-0.2, 0.77, -0.1], [-0.2, 1.7, -0.16], 0.08, 0.08, 8, IRON); m.tube([-0.2, 1.7, -0.16], [-0.12, 2.45, -0.3], 0.08, 0.08, 8, lit(IRON, 1.15)); m.tube([-0.205, 1.62, -0.15], [-0.195, 1.78, -0.17], 0.1, 0.1, 8, RUST)
    // Soup, most of which is water, and a kettle with a dent.
    m.tube([0.2, 0.77, 0.04], [0.2, 1.0, 0.04], 0.17, 0.19, 10, lit(IRON, 0.85)); m.tube([0.2, 0.97, 0.04], [0.2, 0.985, 0.04], 0.17, 0.17, 10, hex('#8f9a6a')); m.tube([0.3, 0.95, 0.08], [0.46, 1.16, 0.14], 0.015, 0.015, 4, PALE)
    // What there is to burn.
    for (const [x, y, z] of [[0.66, 0.06, -0.05], [0.8, 0.06, -0.05], [0.73, 0.17, -0.05]]) m.tube([x, y, z - 0.2], [x, y, z + 0.2], 0.06, 0.055, 6, lit(DARK, 1.2 + r() * 0.2))
    return m
  } },
  { piece: 'poor bed', model: () => { const m = new Model(); bed(m, 1.7, 2.05, 0.26, 8); m.box(0.5, 0, 0.9, 0.18, 0.14, 0.18, hex('#a09488'), 'brick'); return m } },
  { piece: 'poor cot', model: () => { const m = new Model(); bed(m, 0.92, 1.8, 0, 3); m.box(-0.5, 0, -1.02, 1, 0.3, 0.1, lit(WOOD, 0.95)); return m } },
  { piece: 'poor table', model: () => {
    const m = new Model()
    // A door that no longer has a house, on two trestles and a pile of bricks.
    for (const x of [-0.6, 0.42]) for (const s of [-1, 1]) m.tube([x + 0.05, 0, s * 0.3], [x + 0.05, 0.6, s * 0.12], 0.03, 0.03, 5, DARK)
    m.quad([-0.86, 0.66, 0.42], [0.86, 0.62, 0.42], [0.86, 0.62, -0.42], [-0.86, 0.66, -0.42], WOOD); m.box(-0.86, 0.59, -0.42, 1.72, 0.045, 0.84, lit(WOOD, 0.85)); for (const z of [-0.14, 0.14]) m.box(-0.85, 0.655, z, 1.7, 0.004, 0.02, DARK)
    m.tube([0.74, 0.65, 0.05], [0.74, 0.69, 0.05], 0.04, 0.04, 8, hex('#c0a860'))
    for (const [x, z, c] of [[-0.55, 0.14, CREAM], [0.02, -0.18, RAGS[1]], [0.3, 0.2, CREAM]] as const) plate(m, x, 0.665, z, c)
    m.soft(-0.2, 0.71, 0.05, 0.13, 0.06, 0.09, hex('#9a7a4a'), rng(2), 0.05); m.tube([0.52, 0.65, -0.16], [0.52, 0.76, -0.16], 0.03, 0.028, 6, CREAM); m.box(0.508, 0.77, -0.172, 0.024, 0.06, 0.024, hex('#ffd070'), 'glow')
    stool(m, -0.55, 0.78); stool(m, 0.45, 0.82, 1.1); m.box(-0.2, 0, -0.95, 0.42, 0.36, 0.34, PALE); m.box(-0.22, 0.12, -0.96, 0.46, 0.03, 0.36, DARK)
    return m
  } },
  { piece: 'leak', model: () => { const m = new Model(); m.tube([0, 0, 0], [0, 0.3, 0], 0.19, 0.24, 11, lit(WOOD, 1.05)); for (const y of [0.05, 0.2]) m.tube([0, y, 0], [0, y + 0.03, 0], 0.215 + y * 0.12, 0.22 + y * 0.12, 11, IRON); m.tube([0, 0.24, 0], [0, 0.25, 0], 0.21, 0.21, 11, hex('#6a9ab0')); m.box(-0.34, 0.001, -0.3, 0.7, 0.004, 0.62, hex('#54483c')); return m } },
  { piece: 'poor sacks', model: () => { const m = new Model(), r = rng(6); m.soft(-0.14, 0.24, 0, 0.26, 0.28, 0.22, SACK, r, 0.05); m.soft(-0.14, 0.52, 0, 0.09, 0.08, 0.08, SACK, r, 0.04); m.soft(0.22, 0.13, 0.12, 0.22, 0.14, 0.2, lit(SACK, 0.85), r, 0.08); for (let i = 0; i < 4; i++) m.soft(0.1 + r() * 0.36, 0.05, 0.36 + r() * 0.16, 0.055, 0.045, 0.05, hex('#c0a070'), r, 0.1); return m } },
  { piece: 'poor line', model: () => {
    const m = new Model()
    for (const s of [-1, 1]) m.tube([s * 1.35, 2.08, 0], [s * 0.5, 1.98, 0], 0.01, 0.01, 4, CREAM); m.tube([-0.5, 1.98, 0], [0.5, 1.98, 0], 0.01, 0.01, 4, CREAM)
    for (const [x, w, tall, c] of [[-0.95, 0.3, 0.42, RAGS[0]], [-0.45, 0.2, 0.3, CREAM], [-0.16, 0.2, 0.28, mix(CREAM, RAGS[2], 0.4)], [0.4, 0.42, 0.5, RAGS[1]], [1.0, 0.16, 0.24, RAGS[3]]] as const) m.box(x - w / 2, 2.0 - tall - Math.max(0, 0.4 - Math.abs(x)) * 0.02, -0.015, w, tall, 0.03, c)
    return m
  } },
]

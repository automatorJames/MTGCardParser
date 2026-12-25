import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { PieceArt } from './index.ts'

// What stands in a smithy, each made about the origin.

const WOOD = hex('#8a5c3a'), DARK = hex('#4f3524'), IRON = hex('#5b6070'), PALE = hex('#a3a9b8'), BLACK = hex('#2c2a34'), STONE = hex('#7c7480'), CREAM = hex('#f3e8cd'), GOLD = hex('#e8bc58'), RED = hex('#a8344a')

function forge(): Model {
  const m = new Model(), r = rng(3)
  // Courses of stone about a mouth with coals in it, under a hood that goes up out of sight.
  for (let j = 0; j < 3; j++) for (let i = 0; i < 6; i++) m.box(-0.98 + i * 0.33 - (j % 2) * 0.05, j * 0.24, -0.42, 0.31, 0.225, 0.84, lit(STONE, 0.82 + r() * 0.3))
  m.box(-1.02, 0.72, -0.46, 2.04, 0.08, 0.92, lit(STONE, 0.7)); m.box(-0.62, 0.78, -0.3, 1.24, 0.05, 0.66, BLACK)
  for (let i = 0; i < 34; i++) { const x = -0.56 + r() * 1.05, z = -0.24 + r() * 0.5, s = 0.07 + r() * 0.07, hot = 1 - Math.hypot(x, z * 1.6) * 1.3 + r() * 0.3; m.box(x, 0.82 + r() * 0.03, z, s, s * 0.8, s, hot > 0.75 ? hex('#ffd25a') : hot > 0.4 ? hex('#f0742a') : hot > 0.2 ? hex('#a8341e') : BLACK, hot > 0.4 ? 'glow' : undefined) }
  for (const x of [-0.98, 0.76]) m.box(x, 0.8, -0.42, 0.22, 0.62, 0.8, lit(STONE, 0.95))
  m.quad([-1.04, 1.4, 0.44], [1.04, 1.4, 0.44], [0.42, 2.15, 0.08], [-0.42, 2.15, 0.08], lit(IRON, 0.75)); m.quad([1.04, 1.4, 0.44], [1.04, 1.4, -0.46], [0.42, 2.15, -0.46], [0.42, 2.15, 0.08], lit(IRON, 0.6)); m.quad([-1.04, 1.4, -0.46], [-1.04, 1.4, 0.44], [-0.42, 2.15, 0.08], [-0.42, 2.15, -0.46], lit(IRON, 0.65))
  m.box(-1.06, 1.36, -0.46, 2.12, 0.07, 0.94, PALE); m.box(-0.42, 2.15, -0.46, 0.84, 0.75, 0.54, lit(IRON, 0.7))
  // The bellows at the side, and the tongs across the front.
  m.box(1.06, 0.5, -0.3, 0.3, 0.06, 0.6, WOOD); m.box(1.08, 0.56, -0.27, 0.26, 0.2, 0.5, RED); m.box(1.06, 0.76, -0.3, 0.3, 0.06, 0.6, WOOD); m.tube([0.98, 0.7, 0], [1.1, 0.68, 0], 0.03, 0.05, 6, PALE)
  m.box(-0.4, 0.62, 0.43, 0.62, 0.035, 0.03, PALE); m.box(-0.4, 0.56, 0.43, 0.6, 0.03, 0.03, PALE)
  return m
}

function anvil(): Model {
  const m = new Model()
  m.tube([0, 0, 0], [0, 0.42, 0], 0.34, 0.31, 9, WOOD); m.tube([0, 0.1, 0], [0, 0.16, 0], 0.35, 0.35, 9, BLACK); m.tube([0, 0.415, 0], [0, 0.425, 0], 0.27, 0.27, 9, lit(WOOD, 1.25))
  m.box(-0.22, 0.42, -0.15, 0.44, 0.08, 0.3, IRON); m.box(-0.11, 0.5, -0.09, 0.22, 0.12, 0.18, lit(IRON, 0.8)); m.box(-0.28, 0.62, -0.13, 0.52, 0.14, 0.26, IRON); m.box(-0.28, 0.76, -0.13, 0.52, 0.012, 0.26, PALE)
  m.tube([0.24, 0.7, 0], [0.56, 0.73, 0], 0.08, 0.012, 7, PALE)
  // A shoe on it, still warm, and the hammer laid down.
  for (let i = 0; i < 8; i++) { const a = 0.6 + i * 0.7; m.box(-0.08 + Math.cos(a) * 0.07 - 0.02, 0.772, Math.sin(a) * 0.075 - 0.02, 0.04, 0.02, 0.04, i < 3 ? hex('#ffb04a') : hex('#d8502a'), 'glow') }
  m.box(0.1, 0.772, -0.02, 0.09, 0.07, 0.13, BLACK); m.box(0.13, 0.79, 0.1, 0.03, 0.03, 0.26, WOOD)
  return m
}

/** The bench: on the left a screw press with a card in it, under the lamp; on the right brushes, paint, a candle, and some cards that aren't dry yet. */
function bench(): Model {
  const m = new Model(), card = (x: number, z: number, c: RGB) => { m.box(x, 0.812, z, 0.17, 0.006, 0.24, BLACK); m.box(x + 0.02, 0.818, z + 0.02, 0.13, 0.004, 0.1, c); m.box(x + 0.02, 0.818, z + 0.14, 0.13, 0.004, 0.08, CREAM) }
  for (const x of [-1.72, 1.6]) for (const z of [-0.4, 0.3]) m.box(x, 0, z, 0.12, 0.74, 0.12, DARK)
  m.box(-1.7, 0.2, -0.36, 3.4, 0.06, 0.74, lit(DARK, 0.85)); m.box(-1.82, 0.74, -0.46, 3.64, 0.07, 0.92, WOOD); for (let i = 1; i < 4; i++) m.box(-1.82, 0.811, -0.46 + i * 0.23, 3.64, 0.002, 0.012, DARK)
  m.box(-1.4, 0.26, -0.2, 0.5, 0.3, 0.4, lit(WOOD, 0.8)); m.box(0.4, 0.26, -0.2, 0.7, 0.2, 0.4, BLACK)
  // The press.
  m.box(-1.36, 0.81, -0.32, 0.74, 0.08, 0.6, IRON); m.box(-1.32, 0.81, -0.12, 0.08, 0.86, 0.14, IRON); m.box(-0.74, 0.81, -0.12, 0.08, 0.86, 0.14, IRON); m.box(-1.36, 1.62, -0.14, 0.74, 0.1, 0.18, PALE)
  m.box(-1.13, 0.892, -0.1, 0.28, 0.01, 0.4, CREAM); m.box(-1.11, 0.9, -0.08, 0.24, 0.006, 0.34, hex('#4a9a52')); m.box(-1.22, 1.06, -0.24, 0.46, 0.09, 0.44, BLACK); m.tube([-0.99, 1.14, -0.04], [-0.99, 1.92, -0.04], 0.045, 0.045, 8, PALE)
  m.box(-1.26, 1.9, -0.06, 0.54, 0.04, 0.04, GOLD); for (const x of [-1.28, -0.74]) m.box(x, 1.87, -0.09, 0.08, 0.1, 0.1, RED)
  // The other end.
  card(0.05, -0.05, hex('#c0392b')); card(0.3, 0.02, hex('#3f86c8')); card(0.55, -0.06, hex('#efe6c8')); m.box(0.82, 0.812, -0.02, 0.17, 0.006, 0.24, CREAM)
  for (const [x, c] of [[0.34, '#d0503a'], [0.5, '#3f86c8'], [0.66, '#f0c040'], [0.82, '#4a9a52']] as const) { m.tube([x, 0.81, -0.3], [x, 0.9, -0.3], 0.055, 0.055, 7, CREAM); m.tube([x, 0.9, -0.3], [x, 0.91, -0.3], 0.045, 0.045, 7, hex(c)) }
  m.tube([1.1, 0.81, -0.24], [1.1, 0.97, -0.24], 0.07, 0.08, 7, STONE); for (const [a, b, c] of [[-0.05, 0.03, '#d0503a'], [0.04, -0.02, '#3a3342'], [0.01, 0.06, '#c99a63']] as const) m.tube([1.1, 0.9, -0.24], [1.1 + a * 1.6, 1.26, -0.24 + b], 0.012, 0.014, 5, hex(c))
  m.tube([1.42, 0.81, 0.02], [1.42, 0.83, 0.02], 0.1, 0.1, 8, GOLD); m.tube([1.42, 0.83, 0.02], [1.42, 1.02, 0.02], 0.04, 0.036, 7, CREAM); m.tube([1.42, 1.03, 0.02], [1.42, 1.13, 0.02], 0.026, 0, 6, hex('#ffd25a'), 'glow')
  // Tools on the wall over it, each with its own nail.
  m.box(-0.4, 1.36, -0.52, 2.1, 0.06, 0.06, DARK)
  for (const [x, long, head] of [[-0.25, 0.4, 0.2], [0.05, 0.32, 0.12], [0.35, 0.44, 0.24], [0.65, 0.3, 0.1], [0.95, 0.4, 0.18], [1.3, 0.34, 0.14]]) { m.box(x, 1.36 - long, -0.5, 0.035, long, 0.035, WOOD); m.box(x - head / 2 + 0.017, 1.34 - long, -0.52, head, 0.09, 0.08, x === 0.65 ? GOLD : PALE) }
  return m
}

function mail(): Model {
  const m = new Model()
  m.box(-0.3, 0, -0.06, 0.6, 0.06, 0.12, DARK); m.box(-0.06, 0, -0.3, 0.12, 0.06, 0.6, DARK); m.box(-0.04, 0, -0.04, 0.08, 1.2, 0.08, WOOD)
  m.tube([0, 0.5, 0], [0, 0.82, 0], 0.32, 0.23, 9, lit(IRON, 0.85)); m.tube([0, 0.82, 0], [0, 1.26, 0], 0.23, 0.33, 9, PALE); m.tube([0, 1.26, 0], [0, 1.36, 0], 0.33, 0.12, 9, mix(PALE, IRON, 0.4)); m.tube([0, 0.8, 0], [0, 0.86, 0], 0.25, 0.25, 9, RED)
  for (const s of [-1, 1]) { m.blob(s * 0.35, 1.22, 0, 0.14, 0.12, 0.15, PALE, () => 0.5); m.tube([s * 0.37, 1.16, 0], [s * 0.42, 0.78, 0.04], 0.08, 0.06, 7, IRON) }
  m.tube([0, 1.38, 0], [0, 1.6, 0], 0.15, 0.17, 9, IRON); m.tube([0, 1.6, 0], [0, 1.76, 0], 0.17, 0.05, 9, PALE); m.box(-0.13, 1.5, 0.12, 0.26, 0.035, 0.06, BLACK); m.tube([0, 1.74, 0], [-0.1, 1.98, -0.12], 0.05, 0.02, 5, RED)
  return m
}

function coals(): Model {
  const m = new Model(), r = rng(8)
  m.box(-0.42, 0, -0.38, 0.84, 0.3, 0.05, WOOD); m.box(-0.42, 0, 0.33, 0.84, 0.3, 0.05, WOOD); m.box(-0.42, 0, -0.38, 0.05, 0.3, 0.76, DARK); m.box(0.37, 0, -0.38, 0.05, 0.3, 0.76, DARK)
  for (let i = 0; i < 26; i++) { const x = (r() - 0.5) * 0.62, z = (r() - 0.5) * 0.56; m.blob(x, 0.2 + (0.45 - Math.hypot(x, z)) * 0.42, z, 0.09, 0.08, 0.09, lit(BLACK, 0.7 + r() * 0.6), r, 0.4) }
  m.box(0.16, 0.3, 0.05, 0.035, 0.7, 0.035, WOOD)
  return m
}

export const SMITHY: PieceArt[] = [
  { piece: 'forge', model: forge }, { piece: 'anvil', model: anvil }, { piece: 'smithsbench', model: bench }, { piece: 'mail', model: mail }, { piece: 'coals', model: coals },
]

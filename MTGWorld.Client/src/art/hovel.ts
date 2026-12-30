import { Model } from './models.ts'
import { BUILD } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'
import { rng } from '../world/rng.ts'

const WOOD = hex('#8a7358'), DARK = hex('#4a3a2c'), STRAW = hex('#b89a58'), MUD = hex('#7a664e'), CLOTH = hex('#a89a80')

/** Where its chimney ends, for the smoke. */
export const FLUE = { x: 0.78, up: 1.82, y: -0.42 }

/**
 * The house of the player's parents, from outside: crooked boards, a roof with a hole in it and a patch over another, a window nailed shut, and one
 * with a light in it. It is of the land's own wood and colors, only a good deal older.
 */
export function hovelModel(region: number): Model {
  const m = new Model(), r = rng(region * 7 + 5), c = BUILD[region], wall = mix(lit(c.wall, 0.72), WOOD, 0.55), roof = mix(lit(c.roof, 0.7), STRAW, 0.45)
  const W = 2.3, D = 1.5, H = 0.86, X = -W / 2, Z = -0.95
  // Trodden earth, and stones that somebody once meant to make a path of.
  m.box(X - 0.25, 0, Z - 0.1, W + 0.5, 0.02, D + 0.5, lit(MUD, 0.95))
  for (const [x, z] of [[-0.42, 0.98], [-0.6, 1.3], [-0.38, 1.62]]) m.tube([x, 0, z], [x, 0.035, z], 0.17, 0.15, 7, lit(c.stone, 0.8 + r() * 0.15))
  // The walls are boards of all sorts, none of them quite as long as the next.
  m.box(X + 0.04, 0, Z + 0.04, W - 0.08, H, D - 0.08, lit(wall, 0.6))
  for (let i = 0, n = 13; i < n; i++) {
    const wide = W / n, x = X + i * wide, up = r() * 0.09
    if (Math.abs(x + wide / 2 + 0.42) > 0.24) m.box(x + 0.008, r() < 0.2 ? 0.12 : 0, Z + D - 0.05, wide - 0.016, H - up, 0.06, lit(wall, 0.82 + r() * 0.32))
  }
  for (const s of [0, 1]) for (let i = 0, n = 8; i < n; i++) m.box(s ? X + W - 0.05 : X - 0.01, 0, Z + (i * D) / n + 0.008, 0.06, H - r() * 0.07, D / n - 0.016, lit(wall, 0.78 + r() * 0.3))
  // The door hangs on one hinge.
  m.box(-0.63, 0, Z + D - 0.02, 0.05, 0.74, 0.06, DARK); m.box(-0.23, 0, Z + D - 0.02, 0.05, 0.74, 0.06, DARK); m.box(-0.66, 0.72, Z + D - 0.02, 0.52, 0.06, 0.07, DARK)
  m.quad([-0.57, 0.0, Z + D + 0.05], [-0.24, 0.05, Z + D + 0.05], [-0.27, 0.72, Z + D + 0.03], [-0.6, 0.67, Z + D + 0.03], lit(MUD, 0.85))
  m.box(-0.33, 0.33, Z + D + 0.05, 0.04, 0.04, 0.03, hex('#c0a860'))
  // A window with a light in it, and one that is boarded up.
  m.box(0.12, 0.3, Z + D, 0.38, 0.34, 0.03, DARK); m.box(0.16, 0.34, Z + D + 0.015, 0.3, 0.26, 0.03, c.glow, 'glow'); m.box(0.295, 0.34, Z + D + 0.03, 0.03, 0.26, 0.025, DARK); m.box(0.16, 0.45, Z + D + 0.03, 0.3, 0.03, 0.025, DARK)
  m.box(0.32, 0.47, Z + D + 0.03, 0.14, 0.14, 0.03, CLOTH)
  m.box(0.74, 0.32, Z + D, 0.32, 0.3, 0.02, DARK)
  for (const [y, lean] of [[0.36, 0.05], [0.5, -0.05]]) m.quad([0.68, y, Z + D + 0.045], [1.12, y + lean, Z + D + 0.045], [1.12, y + lean + 0.08, Z + D + 0.045], [0.68, y + 0.08, Z + D + 0.045], lit(WOOD, 1.15))
  m.gable(X, H - 0.02, Z, W, D, 0.62, roof, lit(wall, 0.85))
  // The roof: thatch that has slipped here and there, a hole, a patch, and a stone on a rope so that the wind doesn't have it.
  const slope = (x: number, t: number, off = 0.02): [number, number, number] => [x, H - 0.02 + 0.62 * t + off, Z + D - (D / 2) * t]
  const patch = (x: number, t: number, w: number, k: number, col: RGB, off = 0.03) => m.quad(slope(x, t, off), slope(x + w, t, off), slope(x + w, t + k, off), slope(x, t + k, off), col)
  for (let i = 0; i < 26; i++) patch(X - 0.05 + r() * (W - 0.2), r() * 0.8, 0.12 + r() * 0.2, 0.1 + r() * 0.1, lit(roof, 0.7 + r() * 0.5), 0.015 + r() * 0.01)
  patch(-0.12, 0.42, 0.34, 0.3, hex('#1c1620'), 0.035); patch(-0.95, 0.3, 0.42, 0.4, lit(CLOTH, 0.95), 0.035); patch(-0.99, 0.62, 0.5, 0.07, DARK, 0.04); patch(0.42, 0.12, 0.36, 0.34, lit(WOOD, 1.1), 0.035)
  m.tube([1.02, 0.3, Z + D + 0.13], [1.02, H + 0.52, Z + D / 2 + 0.08], 0.014, 0.014, 4, hex('#c8b890')); m.soft(1.02, 0.24, Z + D + 0.13, 0.1, 0.12, 0.09, lit(c.stone, 0.85), r)
  // A stovepipe that has been mended.
  const { x: px, up: top, y: pz } = FLUE
  m.tube([px, H + 0.1, pz], [px - 0.04, H + 0.6, pz], 0.075, 0.075, 8, hex('#5a5560')); m.tube([px - 0.04, H + 0.6, pz], [px + 0.02, top, pz], 0.08, 0.075, 8, hex('#6a6570')); m.tube([px - 0.05, H + 0.56, pz], [px - 0.03, H + 0.66, pz], 0.095, 0.095, 8, hex('#8a5a3a'))
  m.tube([px + 0.02, top, pz], [px + 0.02, top + 0.06, pz], 0.12, 0.06, 8, hex('#5a5560'))
  // What stands about: a barrel for the rain, wood that is too little for the winter, and washing on a line.
  m.tube([-1.36, 0, 0.42], [-1.36, 0.36, 0.42], 0.15, 0.17, 9, lit(WOOD, 0.9)); m.tube([-1.36, 0.1, 0.42], [-1.36, 0.14, 0.42], 0.17, 0.175, 9, DARK); m.tube([-1.36, 0.36, 0.42], [-1.36, 0.365, 0.42], 0.14, 0.14, 9, hex('#4f7a90'))
  for (const [z, y] of [[0.14, 0.05], [0.26, 0.05], [0.2, 0.14]]) m.tube([1.22, y, z], [1.62, y, z], 0.055, 0.055, 6, lit(DARK, 1.35))
  m.tube([1.3, 0, 1.02], [1.3, 0.78, 1.0], 0.03, 0.025, 5, DARK); m.tube([1.14, 0.7, 0.42], [1.3, 0.72, 1.0], 0.008, 0.008, 4, hex('#d8cca8'))
  for (const [t, tall, col] of [[0.3, 0.3, '#c8b8a0'], [0.65, 0.22, '#9a7a8a']] as const) { const x = 1.14 + 0.16 * t, z = 0.42 + 0.58 * t; m.quad([x, 0.7 - tall, z - 0.1], [x + 0.03, 0.7 - tall, z + 0.1], [x + 0.03, 0.71, z + 0.1], [x, 0.7, z - 0.1], hex(col)); m.quad([x + 0.03, 0.7 - tall, z + 0.1], [x, 0.7 - tall, z - 0.1], [x, 0.7, z - 0.1], [x + 0.03, 0.71, z + 0.1], hex(col)) }
  return m
}

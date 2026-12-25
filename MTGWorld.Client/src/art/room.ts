import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { BUILD, COLOR_ACCENT, MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

const WOOD = hex('#9a6a42'), DARK = hex('#5d3d28'), PALE = hex('#c99a63'), BRICK = hex('#a09488')

/** The walls and the floor of a room of any size, open at the front like the cottage's (cottage.ts), for one that has none of its own. The way out is in the middle of the front, as enclose has it. */
export function roomModel(region: number, w: number, h: number): Model {
  const m = new Model(), r = rng(w * 7 + h), wall = mix(hex('#ecd9b4'), BUILD[region].wall, 0.35), accent = hex(COLOR_ACCENT[region]), top = 2.6, x1 = w - 1, z1 = h - 1, mid = Math.floor(w / 2) + 0.5
  m.box(-0.5, -0.75, 0, w + 1, 0.25, h + 1.2, lit(MOODS[region].ground[1], 0.95))
  for (let i = 0; i < 3; i++) m.box(mid - 0.48 + (i % 2) * 0.12, -0.5, h - 0.55 + i * 0.56, 0.86, 0.06, 0.44, lit(BRICK, 0.95 + i * 0.05))
  m.box(0.6, -0.55, 0.6, w - 1.2, 0.5, h - 1.25, BRICK, 'brick'); m.box(mid - 0.65, -0.3, h - 0.7, 1.3, 0.3, 0.3, lit(BRICK, 1.1), 'brick')
  for (let z = 1, row = 0; z < z1 + 0.25; z += 0.365, row++)
    for (let x = 1 - (row % 3) * 0.8; x < x1; ) {
      const long = 1.7 + r() * 1.1, a = Math.max(1, x), b = Math.min(x1, x + long)
      if (b > a) m.box(a, -0.05, z, b - a - 0.012, 0.05, 0.353, lit(WOOD, 0.86 + r() * 0.26))
      x += long
    }
  // Behind, plaster over boards, with posts and a beam.
  m.box(0.75, 0, 0.72, w - 1.5, top, 0.28, wall)
  const boards = (from: number, to: number, put: (a: number, wide: number, c: RGB) => void) => { const n = Math.round((to - from) / 0.3), wide = (to - from) / n; for (let i = 0; i < n; i++) put(from + i * wide, wide - 0.015, lit(PALE, 0.8 + r() * 0.16)) }
  boards(1, x1, (a, wide, c) => m.box(a, 0, 1, wide, 0.8, 0.04, c))
  m.box(1, 0.8, 1, w - 2, 0.06, 0.07, DARK); m.box(1, top - 0.1, 1, w - 2, 0.17, 0.09, DARK); m.box(0.72, top, 0.7, w - 1.44, 0.08, 0.34, DARK)
  const bays = Math.max(2, Math.round((w - 2) / 3))
  for (let i = 0; i <= bays; i++) m.box(1 + ((w - 2.14) * i) / bays, 0, 1, 0.14, top, 0.07, DARK)
  // The side walls come down towards the front, so as to hide nothing.
  for (const s of [-1, 1]) {
    const inner = s < 0 ? 1 : x1, outer = s < 0 ? 0.75 : x1 + 0.25, line: [number, number][] = [[1, top], [h * 0.58, top], [h * 0.71, 1.95], [h * 0.82, 1.1], [h - 0.75, 0.5]]
    for (let i = 0; i < line.length - 1; i++) {
      const [za, ha] = line[i], [zb, hb] = line[i + 1], lo = Math.min(inner, outer) - 0.03, hi = Math.max(inner, outer) + 0.03
      const face = (x: number, flip: boolean, c: RGB) => (flip ? m.quad([x, 0, za], [x, 0, zb], [x, hb, zb], [x, ha, za], c) : m.quad([x, 0, zb], [x, 0, za], [x, ha, za], [x, hb, zb], c))
      face(inner, s < 0, wall); face(outer, s > 0, lit(wall, 0.9))
      m.quad([lo, hb, zb], [hi, hb, zb], [hi, ha, za], [lo, ha, za], DARK)
    }
    m.box(Math.min(inner, outer), 0, h - 0.76, 0.25, 0.5, 0.02, DARK)
    boards(1, h * 0.84, (a, wide, c) => m.box(s < 0 ? 1 : x1 - 0.04, 0, a, 0.04, a > h * 0.77 ? 0.62 : 0.8, wide, c))
    m.box(s < 0 ? 1 : x1 - 0.07, 0.8, 1, 0.07, 0.06, h * 0.75, DARK)
  }
  // What is left of the front, and a mat before the way out.
  for (const [x, wide] of [[1, mid - 1.65], [mid + 0.65, w - mid - 1.65]]) { m.box(x, 0, z1 + 0.02, wide, 0.26, 0.2, wall); m.box(x, 0.26, z1, wide, 0.05, 0.25, DARK) }
  for (const x of [mid - 0.72, mid + 0.58]) { m.box(x, 0, z1 - 0.02, 0.16, 0.62, 0.28, DARK); m.box(x + 0.02, 0.62, z1 + 0.06, 0.12, 0.14, 0.12, hex('#ffe6a0'), 'glow') }
  m.box(mid - 0.48, 0, z1 - 0.58, 0.96, 0.025, 0.5, mix(accent, DARK, 0.4)); m.box(mid - 0.42, 0.02, z1 - 0.53, 0.84, 0.012, 0.4, mix(accent, PALE, 0.4))
  return m
}

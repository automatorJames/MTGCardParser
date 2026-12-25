import type { StallKey } from '../world/market/cast.ts'
import { SELLERS } from '../world/market/cast.ts'
import { Model } from './models.ts'
import { hex, lit, type RGB } from './pixels.ts'

// The night market's stalls (render/shows/market.ts puts them up). Each has its counter in the middle and its front to the south.
// The awning leans back over whoever keeps it, or one would see nothing of them from above.

const WOOD = hex('#7a5238'), DARK = hex('#4a3028'), CREAM = hex('#f3ead2'), BRASS = hex('#d9a441'), IRON = hex('#5a5668'), INK = hex('#2b2233')
const FLAME: RGB = [255, 214, 130]

/** How far along his counter the cook has his pot. */
export const POT = -0.68

/** Posts, a back cloth, and a striped roof with a scalloped hem. */
function awning(m: Model, wide: number, [a, b]: readonly [string, string], high = 2.35) {
  const n = 8, w = (wide * 2) / n, one = hex(a), two = hex(b), z0 = -0.42, z1 = -1.42, back = high - 0.42
  for (const x of [-wide + 0.06, wide - 0.14]) { m.box(x, 0, -1.4, 0.08, back, 0.08, DARK); m.box(x, 0, -0.5, 0.08, high, 0.08, DARK) }
  for (let i = 0; i < n; i++) {
    const x = -wide + i * w, X = x + w, c = i % 2 ? two : one, y = high
    m.quad([x, y, z0], [X, y, z0], [X, back, z1], [x, back, z1], c); m.quad([X, y - 0.02, z0], [x, y - 0.02, z0], [x, back - 0.02, z1], [X, back - 0.02, z1], lit(c, 0.55))
    m.quad([x, y - 0.13, z0], [X, y - 0.13, z0], [X, y, z0], [x, y, z0], lit(c, 1.08)); m.tri([x, y - 0.13, z0], [x + w / 2, y - 0.29, z0], [X, y - 0.13, z0], lit(c, 0.94))
    m.quad([x, 0.05, z1], [X, 0.05, z1], [X, back, z1], [x, back, z1], lit(c, 0.62))
  }
}
/** The counter, with a cloth hung over its front. */
function counter(m: Model, wide: number, cloth: RGB, wood = WOOD) {
  m.box(-wide, 0, -0.28, wide * 2, 0.78, 0.55, wood); m.box(-wide - 0.06, 0.78, -0.34, wide * 2 + 0.12, 0.07, 0.68, lit(wood, 1.25))
  m.quad([-wide * 0.72, 0.2, 0.355], [wide * 0.72, 0.2, 0.355], [wide * 0.72, 0.84, 0.355], [-wide * 0.72, 0.84, 0.355], cloth)
  m.quad([-wide * 0.72, 0.2, 0.36], [wide * 0.72, 0.2, 0.36], [wide * 0.72, 0.27, 0.36], [-wide * 0.72, 0.27, 0.36], lit(cloth, 1.35))
}
/** A card lying or leaning: its face, and a picture on it. */
function card(m: Model, x: number, y: number, z: number, k: number, face: RGB, lean = 0.12) {
  const w = 0.09 * k, h = 0.25 * k
  m.quad([x - w, y, z], [x + w, y, z], [x + w, y + h, z - lean * k], [x - w, y + h, z - lean * k], INK)
  m.quad([x - w * 0.8, y + h * 0.42, z - lean * k * 0.4 + 0.012], [x + w * 0.8, y + h * 0.42, z - lean * k * 0.4 + 0.012], [x + w * 0.8, y + h * 0.9, z - lean * k * 0.9 + 0.012], [x - w * 0.8, y + h * 0.9, z - lean * k * 0.9 + 0.012], face)
}
const FACES = ['#d8573f', '#3f8fb0', '#e5b83f', '#5f9a4c', '#8d5fb5', '#e8e0d0'].map(hex)
const jar = (m: Model, x: number, y: number, z: number, k: number, c: RGB, lid = DARK) => { m.tube([x, y, z], [x, y + 0.2 * k, z], 0.08 * k, 0.08 * k, 8, c, 'glow'); m.tube([x, y + 0.2 * k, z], [x, y + 0.25 * k, z], 0.06 * k, 0.06 * k, 8, lid) }

const STALLS: Record<StallKey, (m: Model, cloth: readonly [string, string]) => void> = {
  pawn(m, cloth) {
    counter(m, 1.15, hex('#5a2f44')); awning(m, 1.3, cloth)
    // Three balls, a clock that has stopped at a good time, and a birdcage with a sock in it.
    m.tube([-1.24, 2.3, -0.42], [-1.24, 2.3, 0.1], 0.03, 0.03, 6, IRON)
    for (const [x, y, z] of [[-1.24, 1.98, 0.06], [-1.36, 2.16, 0.06], [-1.12, 2.16, 0.06]]) { m.tube([x, y - 0.09, z], [x, y, z], 0.03, 0.1, 9, BRASS); m.tube([x, y, z], [x, y + 0.09, z], 0.1, 0.03, 9, lit(BRASS, 1.2)) }
    m.box(0.7, 0.85, -0.16, 0.24, 0.46, 0.18, DARK); m.quad([0.74, 1.04, 0.03], [0.9, 1.04, 0.03], [0.9, 1.24, 0.03], [0.74, 1.24, 0.03], CREAM); m.gable(0.68, 1.31, -0.18, 0.28, 0.22, 0.12, WOOD, WOOD)
    m.tube([-0.82, 0.85, -0.06], [-0.82, 0.89, -0.06], 0.17, 0.17, 10, BRASS); for (let i = 0; i < 8; i++) { const a = (i / 8) * Math.PI * 2; m.tube([-0.82 + Math.cos(a) * 0.15, 0.89, -0.06 + Math.sin(a) * 0.15], [-0.82, 1.26, -0.06], 0.012, 0.012, 4, BRASS) }
    m.box(-0.87, 0.89, -0.1, 0.1, 0.16, 0.08, hex('#d86a5a'))
    for (let i = 0; i < 4; i++) card(m, -0.42 + i * 0.27, 0.86, 0.14, 1, FACES[(i * 2 + 1) % 6])
    m.box(1.3, 0, -0.2, 0.42, 0.36, 0.42, WOOD); m.box(1.36, 0.36, -0.12, 0.3, 0.24, 0.3, lit(WOOD, 0.8)); m.box(1.42, 0.6, -0.06, 0.05, 0.3, 0.05, hex('#c8ccd8'))
  },
  odd(m, cloth) {
    counter(m, 1.1, hex('#3a2f66')); awning(m, 1.3, cloth, 2.55)
    // Moonlight, in jars, and the moon it was let out of.
    for (const [x, z, k, c] of [[-0.86, 0, 1.2, '#bfe0ff'], [-0.6, 0.14, 0.9, '#ffd0f0'], [0.8, 0.04, 1.3, '#d8ffd0']] as [number, number, number, string][]) jar(m, x, 0.85, z, k, hex(c))
    for (let i = 0; i < 7; i++) { const a = -0.9 + i * 0.52, x = Math.cos(a) * 0.3, y = Math.sin(a) * 0.3; m.box(0.02 + x * -1 - 0.06, 2.92 + y - 0.06, -0.5, 0.12, 0.12, 0.08, [255, 240, 190], 'glow') }
    m.box(-0.3, 0.85, -0.14, 0.62, 0.05, 0.34, hex('#4a5aa0')); m.box(-0.24, 0.9, -0.1, 0.5, 0.012, 0.26, hex('#f7e08e'))
    for (const [x, c] of [[0.42, '#d8573f'], [0.54, '#e5b83f']] as [number, string][]) m.box(x, 0.85, 0.12, 0.09, 0.09, 0.09, hex(c))
    for (const x of [-1.2, 1.12]) { m.tube([x + 0.04, 2.1, -0.4], [x + 0.04, 1.8, -0.4], 0.008, 0.008, 4, IRON); m.box(x, 1.72, -0.44, 0.08, 0.08, 0.08, hex('#bfe0ff'), 'glow') }
  },
  doubt(m, cloth) {
    // A cart, from which one can leave in a hurry.
    counter(m, 1.15, hex('#7a3a1e'), lit(WOOD, 1.1)); awning(m, 1.3, cloth, 2.3)
    for (const x of [-0.92, 0.92]) { m.tube([x, 0.3, 0.36], [x, 0.3, 0.45], 0.31, 0.31, 12, DARK); m.tube([x, 0.3, 0.44], [x, 0.3, 0.47], 0.21, 0.21, 12, WOOD); m.tube([x, 0.3, 0.47], [x, 0.3, 0.5], 0.06, 0.06, 8, BRASS) }
    for (let i = 0; i < 7; i++) card(m, -0.88 + i * 0.29, 0.86, 0.2 - (i % 2) * 0.16, 1.15, FACES[i % 6], 0.1)
    // The word HONEST, which has been painted out and in again.
    m.box(-0.62, 2.36, -0.44, 1.24, 0.3, 0.05, CREAM); for (let i = 0; i < 6; i++) m.box(-0.52 + i * 0.18, 2.42 + (i % 2) * 0.02, -0.39, 0.1, 0.17, 0.02, hex('#c23b4a'))
    m.box(1.22, 0, -0.1, 0.36, 0.3, 0.3, WOOD); m.tube([1.4, 0.3, 0.05], [1.4, 0.52, 0.05], 0.11, 0.09, 8, hex('#e3c57c'))
  },
  fence(m, cloth) {
    counter(m, 0.95, hex('#23263c'), hex('#4c4458')); awning(m, 1.12, cloth, 2.1)
    // Boxes that say nothing about what is in them, and one that says it's nothing.
    m.box(-1.5, 0, -0.1, 0.42, 0.42, 0.42, hex('#8a7a62')); m.box(-1.44, 0.42, -0.04, 0.3, 0.28, 0.3, hex('#a08c6c')); m.box(1.06, 0, -0.16, 0.46, 0.34, 0.46, hex('#8a7a62')); m.quad([1.14, 0.1, 0.31], [1.42, 0.1, 0.31], [1.42, 0.24, 0.31], [1.14, 0.24, 0.31], CREAM)
    m.box(-0.66, 0.85, -0.12, 0.34, 0.2, 0.26, hex('#a08c6c')); m.quad([-0.08, 0.86, 0.22], [0.5, 0.86, 0.22], [0.5, 0.86, -0.12], [-0.08, 0.86, -0.12], CREAM); for (let i = 0; i < 3; i++) m.box(0 + i * 0.16, 0.862, -0.04 + (i % 2) * 0.08, 0.1, 0.01, 0.14, hex('#8a6a4a'))
    m.tube([0.74, 0.85, 0], [0.74, 1.02, 0], 0.045, 0.035, 7, CREAM); m.tube([0.74, 1.02, 0], [0.74, 1.1, 0], 0.025, 0, 6, FLAME, 'glow')
  },
  soup(m, cloth) {
    counter(m, 1.05, hex('#3a6a44')); awning(m, 1.2, cloth, 2.4)
    // The pot, the fire under it, the bowls, and a bench.
    m.tube([POT, 0.85, 0], [POT, 0.92, 0], 0.26, 0.28, 12, [255, 150, 70], 'glow'); m.tube([POT, 0.92, 0], [POT, 1.24, 0], 0.3, 0.35, 14, IRON); m.tube([POT, 1.24, 0], [POT, 1.28, 0], 0.37, 0.37, 14, lit(IRON, 1.3)); m.tube([POT, 1.28, 0], [POT, 1.285, 0], 0.32, 0.32, 14, hex('#8f8a4c'), 'glow')
    for (let i = 0; i < 3; i++) { const x = 0.28 + (i % 2) * 0.3, y = 0.85 + (i > 1 ? 0.1 : 0); m.tube([x, y, 0.06], [x, y + 0.1, 0.06], 0.07, 0.12, 9, CREAM) }
    m.box(0.72, 0.85, -0.18, 0.2, 0.3, 0.2, hex('#c98a4a'))
    m.box(-0.8, 0.26, 0.92, 1.6, 0.06, 0.26, lit(WOOD, 1.2)); for (const x of [-0.7, 0.62]) m.box(x, 0, 0.98, 0.08, 0.26, 0.16, DARK)
  },
}
export const stallModel = (key: StallKey): Model => { const m = new Model(); STALLS[key](m, SELLERS[key].cloth); return m }

/** The pole in the middle, and a string of small lamps from it to each stall. to is where those are, from the pole. */
export function poleModel(to: readonly { x: number; y: number }[]): Model {
  const m = new Model(), top = 3.7, many = ['#ffd68a', '#ff9f7a', '#ffe9b0', '#a8e0ff', '#ffb8d8'].map(hex)
  m.tube([0, 0, 0], [0, top, 0], 0.09, 0.06, 7, DARK); m.box(-0.34, 0, -0.34, 0.68, 0.3, 0.68, hex('#8a8494')); m.tube([0, top, 0], [0, top + 0.26, 0], 0.13, 0.02, 7, BRASS)
  to.forEach((t, j) => {
    const at = (k: number): [number, number, number] => [t.x * k, top - 0.1 + (2.45 - top) * k - Math.sin(k * Math.PI) * 0.42, (t.y - 0.45) * k]
    for (let i = 0; i < 6; i++) m.tube(at(i / 6), at((i + 1) / 6), 0.012, 0.012, 4, INK)
    for (let i = 1; i < 6; i++) { const [x, y, z] = at(i / 6), c = many[(i + j * 2) % 5]; m.tube([x, y - 0.17, z], [x, y - 0.09, z], 0.03, 0.075, 7, c, 'glow'); m.tube([x, y - 0.09, z], [x, y - 0.02, z], 0.075, 0.03, 7, c, 'glow') }
  })
  return m
}
/** A lantern to hang by its ring, which is the origin. */
export function lanternModel(): Model {
  const m = new Model()
  m.tube([0, -0.14, 0], [0, 0, 0], 0.01, 0.01, 4, IRON); m.box(-0.12, -0.18, -0.12, 0.24, 0.05, 0.24, IRON); m.box(-0.1, -0.46, -0.1, 0.2, 0.28, 0.2, FLAME, 'glow'); m.box(-0.12, -0.5, -0.12, 0.24, 0.05, 0.24, IRON)
  return m
}

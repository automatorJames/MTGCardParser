import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// How the eighteen sights look, by their numbers (world/toys/sights). Each stands on the ground at the origin, seen from the
// south, on three tiles square. still is what never moves; parts are what does, each about a middle of its own, and are
// moved by render/shows/sights.

type V3 = [number, number, number]
export interface Part { model: Model; at: V3 }
interface Looks { still(): Model; parts?(): Part[] }

const part = (at: V3, build: (m: Model) => void): Part => { const model = new Model(); build(model); return { model, at } }
const made = (build: (m: Model) => void) => (): Model => { const m = new Model(); build(m); return m }
/** A ring of stones, so that a thing sits in the ground and not on it. */
const stones = (m: Model, r: number, n: number, c: RGB, seed = 1) => { const k = rng(seed); for (let i = 0; i < n; i++) { const a = (i / n) * 6.283 + k() * 0.3, s = 0.14 + k() * 0.16; m.soft(Math.cos(a) * r, s * 0.4, Math.sin(a) * r, s * 1.2, s, s, lit(c, 0.88 + k() * 0.24), k, 0.3) } }
/** A pipe through many points. */
const pipe = (m: Model, pts: V3[], r: (i: number) => number, sides: number, c: RGB | ((i: number) => RGB), skin?: 'glow') => { for (let i = 0; i < pts.length - 1; i++) m.tube(pts[i], pts[i + 1], r(i), r(i + 1), sides, typeof c === 'function' ? c(i) : c, skin) }

const IVORY = hex('#f2ead2'), EBONY = hex('#33283a'), BONE = hex('#e4dac0'), WOOD = hex('#7d5636'), BRASS = hex('#d8a441'), INK = hex('#241c2c'), RED = hex('#c8432f')

/** A chessman, standing so high up. */
function man(m: Model, kind: string, x: number, z: number, c: RGB, up = 0.27) {
  const s = 0.95, ring = (y: number, a: number, h: number, b = a) => m.tube([x, up + y * s, z], [x, up + (y + h) * s, z], a, b, 9, c)
  ring(0, 0.16, 0.08); ring(0.08, 0.12, 0.3, 0.06)
  if (kind === 'p') { m.soft(x, up + 0.46 * s, z, 0.105, 0.105, 0.105, c, rng(1)); return }
  ring(0.38, 0.07, 0.3, 0.06); ring(0.66, 0.12, 0.05)
  if (kind === 'k') { ring(0.7, 0.08, 0.16, 0.13); m.box(x - 0.025, up + 0.84 * s, z - 0.025, 0.05, 0.24, 0.05, c); m.box(x - 0.08, up + 0.93 * s, z - 0.025, 0.16, 0.05, 0.05, c) }
  else if (kind === 'q') { ring(0.7, 0.07, 0.18, 0.15); m.soft(x, up + 0.94 * s, z, 0.055, 0.055, 0.055, c, rng(1)) }
  else if (kind === 'r') { ring(0.6, 0.13, 0.18); for (let i = 0; i < 4; i++) m.box(x + Math.cos(i * 1.571) * 0.1 - 0.035, up + 0.78 * s, z + Math.sin(i * 1.571) * 0.1 - 0.035, 0.07, 0.08, 0.07, c) }
  else if (kind === 'b') m.soft(x, up + 0.76 * s, z, 0.09, 0.15, 0.09, c, rng(1))
  else { m.box(x - 0.07, up + 0.62 * s, z - 0.06, 0.14, 0.22, 0.14, c); m.box(x - 0.06, up + 0.7 * s, z + 0.04, 0.12, 0.12, 0.17, c); m.box(x - 0.055, up + 0.83 * s, z - 0.05, 0.04, 0.08, 0.05, c); m.box(x + 0.015, up + 0.83 * s, z - 0.05, 0.04, 0.08, 0.05, c) }
}
/** White to play and mate in two: the same as in the paper (ui/screens/mulligan), white pawns and all. */
const PROBLEM = ['r..k..Rr', 'pp.b.ppp', '..n.p...', '.q.pP...', 'P..P.nQ.', '.PN..P..', 'P.P.BPPP', 'B..RK...']

/** A long curved feather, of barbs side by side with a few of them parted. */
function feather(m: Model) {
  const n = 26, at = (t: number): V3 => [Math.sin(t * 1.5) * 1.5 - 0.35, t * 5.2, -0.25 * t * t], white = hex('#fdf6e6'), gold = hex('#f0cf86')
  pipe(m, Array.from({ length: 14 }, (_, i) => at(i / 13)), i => 0.075 * (1 - i / 15), 6, hex('#e8d8a8'))
  for (let i = 4; i < n; i++) {
    const t = i / n, [x, y, z] = at(t), wide = Math.sin(Math.min(1, (t - 0.1) * 1.25) * Math.PI) ** 0.6 * 0.95 + 0.06, c = lit(mix(gold, white, Math.min(1, t * 1.7)), 0.93 + (i % 3) * 0.05)
    for (const s of [-1, 1]) {
      if (s > 0 && (i === 12 || i === 19)) continue
      const w = wide * (s < 0 ? 1.1 : 0.8), a: V3 = [x, y - 0.12, z + 0.01], b: V3 = [x, y + 0.13, z + 0.01], d: V3 = [x + s * w, y + 0.52, z - 0.12], e: V3 = [x + s * w * 0.95, y + 0.28, z - 0.1]
      const up: [V3, V3, V3] = [[0.1 * s, 0.75, 0.66], [0.3 * s, 0.75, 0.58], [0.3 * s, 0.75, 0.58]]; for (const [q, u, v] of [[a, e, d], [a, d, b], [b, d, e], [b, e, a]]) m.tri(q, u, v, c, 'plain', up)
    }
  }
}

function lighthouse(m: Model) {
  const shell = hex('#5f7f5a'), skin = hex('#8faa72'), r = rng(9)
  m.soft(0, 0.5, 0, 1.75, 1.15, 1.45, shell, r, 0.2, hex('#7da860')); m.tube([0, 0.3, 0], [0, 0.46, 0], 1.74, 1.72, 18, hex('#c9bd8c'))
  for (let i = 0; i < 9; i++) { const a = i * 0.698, u = 1.24; m.soft(Math.cos(a) * u, 0.98, Math.sin(a) * u * 0.83, 0.32, 0.16, 0.27, lit(shell, 1.12), r) }
  for (const [x, z] of [[-1.45, 0.95], [1.45, 0.95], [-1.5, -0.7], [1.5, -0.7]]) m.soft(x, 0.18, z, 0.5, 0.17, 0.34, skin, r)
  // Her head, eyes shut, to the south.
  m.soft(0.35, 0.5, 1.72, 0.42, 0.36, 0.46, skin, r); for (const s of [-1, 1]) m.box(0.35 + s * 0.25 - 0.07, 0.6, 2.07, 0.14, 0.03, 0.05, INK); m.box(0.17, 0.38, 2.15, 0.36, 0.025, 0.04, lit(skin, 0.6))
  for (let i = 0; i < 6; i++) { const y = 1.45 + i * 0.52, a = 0.62 - i * 0.045; m.tube([0, y, 0], [0, y + 0.52, 0], a, a - 0.045, 14, i % 2 ? RED : hex('#f6efe0')) }
  m.box(-0.14, 1.6, 0.56, 0.28, 0.5, 0.08, WOOD); for (const [y, x] of [[2.6, 0.1], [3.6, -0.1]]) m.box(x - 0.08, y, 0.42, 0.16, 0.24, 0.08, hex('#ffe08a'), 'glow')
  m.tube([0, 4.57, 0], [0, 4.67, 0], 0.55, 0.55, 14, INK); for (let i = 0; i < 10; i++) m.box(Math.cos(i * 0.628) * 0.5 - 0.015, 4.67, Math.sin(i * 0.628) * 0.5 - 0.015, 0.03, 0.2, 0.03, INK)
  m.tube([0, 4.67, 0], [0, 5.12, 0], 0.26, 0.26, 10, hex('#fff2b8'), 'glow'); m.tube([0, 5.12, 0], [0, 5.55, 0], 0.42, 0, 12, RED)
}

/** The wave: it lies from east to west and curls over to the south, with fingers of foam, so that one looks into it. */
function wave(m: Model) {
  const deep = hex('#1f4a86'), blue = hex('#3f7fbe'), pale = hex('#a8d8ea'), foam = hex('#f6fbff'), r = rng(16)
  // Its outline, a depth and a height at a time: from the back foot up, over, and down inside the curl to the front.
  const line: [number, number][] = [[-1.7, 0], [-1.4, 1.2], [-1.05, 2.4], [-0.6, 3.4], [0.0, 4.15], [0.65, 4.4], [1.2, 4.1], [1.42, 3.55], [1.05, 3.6], [0.5, 3.45], [0.0, 2.85], [-0.2, 2.0], [-0.05, 1.15], [0.5, 0.45], [1.3, 0.12], [1.75, 0]]
  const rows = 14, tall = (i: number) => 0.52 + 0.48 * Math.sin(Math.min(1, 0.16 + (i / rows) * 0.95) * Math.PI) ** 0.8, p = (i: number, [z, y]: [number, number]): V3 => [-1.9 + (i / rows) * 3.8 + z * 0.12, y * tall(i), z * (0.7 + tall(i) * 0.3) + Math.sin(i * 0.8) * 0.06]
  for (let j = 0; j < rows; j++) {
    for (let i = 0; i < line.length - 1; i++) {
      // Streaks run up the inside of it.
      const c = i < 4 ? deep : i < 8 ? foam : i < 9 ? pale : (j * 5) % 3 === 0 ? pale : i < 13 ? blue : deep
      m.quad(p(j, line[i + 1]), p(j + 1, line[i + 1]), p(j + 1, line[i]), p(j, line[i]), lit(c, 0.92 + ((i * 3 + j * 5) % 4) * 0.05))
      m.quad(p(j, line[i]), p(j + 1, line[i]), p(j + 1, line[i + 1]), p(j, line[i + 1]), lit(c, 0.9))
    }
    for (let q = 0; q < 3; q++) { const n = 5 + Math.floor(r() * 3), [x, y, z] = p(j + r(), line[n]), k = 0.13 + r() * 0.16; m.soft(x, y, z, k * 1.2, k, k, foam, r) }
    for (let q = 0; q < 2; q++) { const [x, y, z] = p(j + r(), line[7]), l = 0.3 + r() * 0.5; m.tube([x, y + 0.06, z - 0.05], [x + 0.08, y - l * 0.55, z + 0.22], 0.12, 0.05, 5, foam); m.tube([x + 0.08, y - l * 0.55, z + 0.22], [x + 0.02, y - l, z + 0.12], 0.05, 0.005, 5, foam) }
  }
  for (const [e, s] of [[0, -1], [rows, 1]]) for (let i = 0; i < 7; i++) { const q = [line[15 - i], line[14 - i], line[i + 1], line[i]].map(o => p(e, o)); if (s < 0) q.reverse(); m.quad(q[0], q[1], q[2], q[3], lit(i < 3 ? deep : blue, 0.95)) }
  for (let i = 0; i < 26; i++) m.soft(-1.95 + r() * 3.9, 0.05, 1.45 + r() * 0.5, 0.16 + r() * 0.16, 0.1, 0.16, foam, r)
  // The surfer, who has been on the way down it since it stopped.
  const x = -0.55, y = 1.35, z = 0.45, skin = hex('#d89a6a')
  m.box(x - 0.45, y, z - 0.14, 0.95, 0.06, 0.28, hex('#e8b83f')); m.box(x - 0.1, y + 0.06, z - 0.05, 0.1, 0.24, 0.1, skin); m.box(x + 0.12, y + 0.06, z - 0.05, 0.1, 0.24, 0.1, skin); m.box(x - 0.1, y + 0.26, z - 0.08, 0.32, 0.16, 0.16, hex('#c8573f')); m.box(x - 0.05, y + 0.42, z - 0.07, 0.22, 0.24, 0.14, skin); m.box(x - 0.36, y + 0.56, z - 0.03, 0.84, 0.07, 0.07, skin); m.soft(x + 0.06, y + 0.78, z, 0.12, 0.13, 0.12, skin, r); m.box(x - 0.05, y + 0.84, z - 0.12, 0.22, 0.09, 0.2, hex('#e8c050'))
}

function skull(m: Model) {
  const r = rng(6), dark = hex('#2a2030')
  m.soft(0, 2.2, -0.15, 1.42, 1.35, 1.4, BONE, r, 0.12); m.soft(0, 1.45, 0.45, 1.0, 0.72, 0.85, BONE, r)
  for (const s of [-1, 1]) { m.soft(s * 0.5, 1.98, 1.14, 0.36, 0.38, 0.22, dark, r); m.soft(s * 0.5, 1.95, 1.3, 0.09, 0.09, 0.09, hex('#ffd27a'), r); m.soft(s * 1.0, 1.55, 0.6, 0.25, 0.26, 0.42, lit(BONE, 0.95), r) }
  m.tri([-0.16, 1.32, 1.34], [0.16, 1.32, 1.34], [0, 1.72, 1.32], dark)
  for (let i = 0; i < 7; i++) m.box(-0.56 + i * 0.165, 0.76, 1.02 - Math.abs(i - 3) * 0.05, 0.14, 0.26, 0.16, lit(IVORY, 0.94 + (i % 2) * 0.08))
  // A crack, neatly mended.
  for (const [x, y] of [[0.55, 3.15], [0.68, 2.95], [0.6, 2.78]]) m.box(x, y, 0.72 + (3.2 - y) * 0.45, 0.2, 0.05, 0.06, BRASS)
  stones(m, 1.65, 9, hex('#5a5468'), 4)
}

function rocket(m: Model) {
  const body = hex('#a8683c'), r = rng(3)
  for (let i = 0; i < 5; i++) { const y = 0.75 + i * 0.6, a = 0.58 + Math.sin(((i + 0.5) / 5) * Math.PI) * 0.14; m.tube([0, y, 0], [0, y + 0.6, 0], a, 0.58 + Math.sin(((i + 1.5) / 5) * Math.PI) * 0.1, 11, i % 2 ? body : lit(body, 1.14)); m.tube([0, y - 0.03, 0], [0, y + 0.05, 0], a + 0.05, a + 0.05, 11, hex('#6a6470')) }
  m.tube([0, 3.75, 0], [0.06, 4.75, 0], 0.56, 0.04, 11, RED); m.soft(0.06, 4.8, 0, 0.1, 0.1, 0.1, hex('#ffd95a'), r)
  for (const a of [0.5, 2.1, 3.7, 5.3]) { const x = Math.cos(a), z = Math.sin(a); for (const f of [0, 1]) { const q: V3[] = [[x * 0.5, 1.7, z * 0.5], [x * 1.15, 0.9, z * 1.15], [x * 1.2, 0.35, z * 1.2], [x * 0.5, 0.8, z * 0.5]]; if (f) q.reverse(); m.quad(q[0], q[1], q[2], q[3], hex('#5f8a3f')) } }
  // A window with a face at it, a patch, and the right way up, marked.
  m.tube([0, 2.75, 0.6], [0, 2.75, 0.74], 0.27, 0.27, 12, hex('#6a6470')); m.tube([0, 2.75, 0.72], [0, 2.75, 0.76], 0.2, 0.2, 12, hex('#6fae4a')); for (const s of [-1, 1]) { m.box(s * 0.08 - 0.03, 2.77, 0.75, 0.06, 0.07, 0.03, hex('#fff0a0'), 'glow'); m.tri([s * 0.18, 2.78, 0.74], [s * 0.42, 2.9, 0.72], [s * 0.18, 2.68, 0.74], hex('#6fae4a')); m.tri([s * 0.18, 2.68, 0.74], [s * 0.42, 2.9, 0.72], [s * 0.18, 2.78, 0.74], hex('#6fae4a')) }
  m.box(-0.1, 2.62, 0.75, 0.2, 0.03, 0.03, INK); m.box(-0.5, 1.45, 0.56, 0.36, 0.3, 0.06, hex('#c9a05a')); m.box(0.2, 1.7, 0.6, 0.07, 0.42, 0.06, IVORY); m.tri([0.1, 2.08, 0.66], [0.37, 2.08, 0.66], [0.235, 2.32, 0.63], IVORY)
  m.tube([0, 0.45, 0], [0, 0.78, 0], 0.46, 0.3, 11, hex('#6a6470'))
}

const CAP = hex('#cf4a3a')
const SIGHTS: readonly Looks[] = [
  { still: made(m => {
    m.box(-1.75, 0, -1.75, 3.5, 0.2, 3.5, hex('#7a5236')); m.box(-1.66, 0.2, -1.66, 3.32, 0.04, 3.32, hex('#5a3a28'))
    for (let j = 0; j < 8; j++) for (let i = 0; i < 8; i++) {
      const x = -1.6 + i * 0.4, z = -1.6 + j * 0.4, c = PROBLEM[j][i]
      m.box(x, 0.22, z, 0.4, 0.05, 0.4, (i + j) % 2 ? hex('#8a9a78') : hex('#f0e6c8'))
      // The one at the front in the middle is the one that moves.
      if (c !== '.' && !(j === 6 && i === 2)) man(m, c.toLowerCase(), x + 0.2, z + 0.2, c === c.toLowerCase() ? EBONY : IVORY)
    }
    // Somebody's chair, long since empty, and a clock that has run out on both sides.
    m.box(2.0, 0, -0.35, 0.5, 0.4, 0.5, WOOD); m.box(2.42, 0.4, -0.35, 0.09, 0.6, 0.5, WOOD); m.box(1.82, 0, 0.6, 0.62, 0.42, 0.3, lit(WOOD, 1.2)); for (const x of [1.98, 2.28]) { m.tube([x, 0.21, 0.9], [x, 0.21, 0.93], 0.12, 0.12, 10, IVORY); m.box(x - 0.01, 0.21, 0.93, 0.02, 0.1, 0.01, RED) }
  }), parts: () => [part([-0.6, 0.27, 1.0], m => man(m, 'p', 0, 0, IVORY, 0))] },
  { still: made(m => { stones(m, 0.75, 8, hex('#e6dcc0'), 2); m.soft(0, 0, 0, 0.8, 0.28, 0.8, hex('#d8cc9c'), rng(2)); for (let i = 0; i < 9; i++) { const a = i * 0.7; m.tube([Math.cos(a) * 1.15, 0, Math.sin(a) * 1.15], [Math.cos(a) * 1.2, 0.35, Math.sin(a) * 1.2], 0.02, 0.01, 4, hex('#7f9a4c')); m.soft(Math.cos(a) * 1.2, 0.38, Math.sin(a) * 1.2, 0.08, 0.06, 0.08, i % 2 ? hex('#fff6dc') : hex('#ffd98a'), rng(i)) } }), parts: () => [part([0, 0.1, 0], feather)] },
  { still: made(m => {
    const s = hex('#e0d4b4'); m.tube([0, 0, 0], [0, 0.22, 0], 1.75, 1.7, 24, lit(s, 0.9)); m.tube([0, 0.22, 0], [0, 0.42, 0], 1.45, 1.4, 24, s); m.tube([0, 0.42, 0], [0, 0.45, 0], 1.3, 1.3, 24, hex('#f0e6c8'))
    for (let i = 0; i < 12; i++) { const a = i * 0.5236; m.box(Math.cos(a) * 1.12 - 0.05, 0.45, Math.sin(a) * 1.12 - 0.05, i % 3 ? 0.08 : 0.16, 0.03, i % 3 ? 0.08 : 0.16, i % 3 ? BRASS : RED) }
    // Four small creatures, one of whom has been holding it up since morning.
    for (const [x, z] of [[-1.5, 1.5], [1.5, 1.5]]) { m.soft(x, 0.25, z, 0.24, 0.26, 0.22, hex('#b8ad94'), rng(3)); m.soft(x, 0.6, z + 0.05, 0.17, 0.17, 0.17, hex('#b8ad94'), rng(4)); m.box(x - 0.09, 0.6, z + 0.2, 0.05, 0.03, 0.03, INK); m.box(x + 0.04, 0.6, z + 0.2, 0.05, 0.03, 0.03, INK) }
  }), parts: () => [part([0, 0.44, 0], m => { for (const f of [0, 1]) { const q: V3[] = [[0.035 - f * 0.07, 0, -1.0], [0.035 - f * 0.07, 0, 0.85], [0.035 - f * 0.07, 2.75, -1.0]]; if (f) m.tri(q[0], q[1], q[2], BRASS); else m.tri(q[2], q[1], q[0], BRASS) } m.quad([-0.035, 0, 0.85], [0.035, 0, 0.85], [0.035, 2.75, -1], [-0.035, 2.75, -1], lit(BRASS, 1.2)); m.quad([0.035, 0, -1], [-0.035, 0, -1], [-0.035, 2.75, -1], [0.035, 2.75, -1], lit(BRASS, 0.8)); m.soft(0, 2.85, -1, 0.17, 0.17, 0.17, hex('#ffd95a'), rng(1)) })] },
  { still: made(m => {
    for (const x of [-0.95, 0.95]) { m.box(x - 0.13, 0, -0.95, 0.26, 0.42, 1.9, WOOD); m.box(x - 0.13, 0.42, -0.95, 0.26, 0.4, 0.3, WOOD); m.box(x - 0.13, 0.42, 0.65, 0.26, 0.4, 0.3, WOOD) }
    m.tube([2.12, 1.55, 0], [2.62, 1.55, 0], 0.33, 0.37, 10, hex('#c89a62')); m.box(-0.4, 0.08, 0.96, 0.8, 0.26, 0.05, BRASS); m.box(-0.3, 0.2, 1.0, 0.6, 0.03, 0.02, INK)
  }), parts: () => [part([-0.15, 1.12, 0], m => {
    const h = hex('#8a5232'); m.box(-0.62, 0, -0.17, 1.24, 0.24, 0.34, h); m.quad([0.62, 0, 0.17], [0.62, 0, -0.17], [0.95, 0.3, 0], [0.62, 0.24, 0.17], h); m.quad([0.62, 0, -0.17], [0.62, 0, 0.17], [0.62, 0.24, 0.17], [0.95, 0.3, 0], h); m.box(-0.7, 0.2, -0.2, 0.36, 0.2, 0.4, lit(h, 1.2)); m.box(-0.64, 0.12, 0.17, 1.2, 0.04, 0.02, IVORY)
    for (const [x, t] of [[-0.35, 0.95], [0.05, 1.12], [0.42, 0.9]]) { m.box(x - 0.015, 0.2, -0.015, 0.03, t, 0.03, WOOD); for (const [y, w] of [[0.36, 0.33], [0.72, 0.24]]) { m.box(x - 0.02, y, -w, 0.05, 0.28, w * 2, hex('#f6eed8')) } m.box(x, t + 0.12, 0, 0.16, 0.07, 0.015, RED) }
  })] },
  { still: made(m => { const s = rng(5); for (let i = 0; i < 12; i++) m.soft(Math.cos(i * 0.55) * 1.95, 0.02, Math.sin(i * 0.55) * 1.7, 0.3, 0.07, 0.25, hex('#e0cf9c'), s) }), parts: () => [part([0, 0, 0], lighthouse)] },
  { still: made(wave), parts: () => [part([0.7, 3.0, 1.55], m => { m.soft(0, 0, 0, 0.09, 0.12, 0.09, hex('#d8f2ff'), rng(1)); m.tube([0, 0.08, 0], [0, 0.26, 0], 0.07, 0, 6, hex('#d8f2ff')) })] },
  { still: made(skull), parts: () => [part([0, 0.7, 0.35], m => { m.soft(0, -0.3, 0.32, 0.72, 0.34, 0.5, BONE, rng(8)); for (let i = 0; i < 6; i++) m.box(-0.47 + i * 0.165, -0.13, 0.62 - Math.abs(i - 2.5) * 0.06, 0.13, 0.2, 0.14, lit(IVORY, 0.92 + (i % 2) * 0.08)) })] },
  { still: made(m => {
    const wax = hex('#ded6c8'), r = rng(12); m.tube([0, 0, 0], [0, 0.12, 0], 1.5, 1.62, 18, hex('#5a5468')); m.tube([0, 0.12, 0], [0, 0.26, 0], 1.68, 1.72, 18, hex('#6d667e')); m.tube([1.75, 0.2, 0], [2.15, 0.2, 0], 0.09, 0.09, 6, hex('#6d667e')); m.tube([0, 0.2, 0], [0, 3.7, 0], 0.88, 0.76, 16, wax)
    m.tube([0, 3.68, 0], [0, 3.72, 0], 0.62, 0.62, 14, hex('#f8e2b0'), 'glow'); for (let i = 0; i < 15; i++) { const a = i * 0.419, l = 0.5 + r() * 2.2; m.soft(Math.cos(a) * 0.76, 3.7 - l * 0.02, Math.sin(a) * 0.76, 0.17, 0.12, 0.17, lit(wax, 1.05), r); m.tube([Math.cos(a) * 0.78, 3.7, Math.sin(a) * 0.78], [Math.cos(a) * 0.86, 3.7 - l, Math.sin(a) * 0.86], 0.1, 0.09, 6, lit(wax, 1.03)); m.soft(Math.cos(a) * 0.87, 3.7 - l, Math.sin(a) * 0.87, 0.12, 0.17, 0.12, lit(wax, 1.05), r) }
    m.soft(0, 0.25, 0, 1.25, 0.22, 1.25, wax, r); m.tube([0, 3.65, 0], [0.05, 4.05, 0], 0.05, 0.035, 5, INK)
  }) },
  { still: made(m => {
    const r = rng(7); m.box(-1.5, 0, -0.55, 3, 1.0, 0.95, hex('#4a4258')); m.box(-1.6, 0.95, -0.62, 3.2, 0.12, 1.1, hex('#5d5470')); m.box(-1.05, 0.72, 0.38, 2.1, 0.1, 0.42, hex('#5d5470'))
    for (let i = 0; i < 14; i++) m.box(-0.98 + i * 0.142, 0.82, 0.42, 0.125, 0.05, 0.36, IVORY); for (const i of [0, 1, 3, 4, 5, 7, 8, 10, 11, 12]) m.box(-0.89 + i * 0.142, 0.86, 0.42, 0.07, 0.05, 0.2, INK)
    m.box(-0.45, 0, 1.15, 0.9, 0.42, 0.32, lit(BONE, 0.85)); for (const s of [-1, 1]) { m.soft(s * 1.62, 1.35, 0.1, 0.27, 0.3, 0.27, BONE, r); for (const e of [-1, 1]) m.box(s * 1.62 + e * 0.1 - 0.05, 1.34, 0.32, 0.1, 0.1, 0.06, INK); m.tube([s * 1.62, 1.62, 0.1], [s * 1.62, 1.85, 0.1], 0.06, 0.05, 6, hex('#efe6d0')); m.soft(s * 1.62, 1.95, 0.1, 0.07, 0.12, 0.07, hex('#b58adf'), r) }
  }), parts: () => [-1.2, -0.8, -0.4, 0, 0.4, 0.8, 1.2].map((x, i) => part([x, 1.05, -0.15], m => { const h = 3.3 - Math.abs(i - 3) * 0.55; m.tube([0, 0, 0], [0, h, 0], 0.13, 0.13, 8, lit(BONE, 0.94 + (i % 2) * 0.08)); for (const s of [-1, 1]) m.soft(s * 0.1, h + 0.05, 0, 0.14, 0.14, 0.14, BONE, rng(i)); m.box(-0.06, 0.3, 0.1, 0.12, 0.16, 0.05, INK); m.tube([0, h * 0.5, 0], [0, h * 0.5 + 0.08, 0], 0.16, 0.16, 8, hex('#8a6ab0')) })) },
  { still: made(m => {
    for (const x of [-1.2, 1.12]) { m.box(x, 0, -0.75, 0.12, 4.0, 0.12, WOOD); for (const y of [1.1, 2.3, 3.5]) m.box(x > 0 ? 0.55 : -1.2, y, -0.75, 0.7, 0.1, 0.1, lit(WOOD, 1.15)) }
    m.box(-1.3, 0, -0.9, 2.6, 0.16, 2.0, lit(WOOD, 0.9)); for (let i = 0; i < 7; i++) m.box(-1.28 + i * 0.37, 0.16, -0.88, 0.33, 0.04, 1.96, lit(WOOD, 1 + (i % 2) * 0.12)); m.soft(0, 0.18, 0, 0.8, 0.06, 0.7, INK, rng(1))
    for (const [x, z, c] of [[1.7, 1.0, '#c8432f'], [1.95, 0.6, '#5f8a3f'], [1.55, 0.55, '#c8432f']] as const) { m.tube([x, 0, z], [x, 0.55, z], 0.2, 0.2, 9, hex(c)); m.box(x - 0.12, 0.2, z + 0.17, 0.24, 0.16, 0.05, IVORY) }
    m.box(-1.95, 0, 1.0, 0.08, 0.9, 0.08, WOOD); m.box(-2.3, 0.6, 1.08, 0.8, 0.5, 0.05, IVORY); m.box(-2.2, 0.92, 1.13, 0.55, 0.07, 0.02, RED); m.box(-2.2, 0.76, 1.13, 0.4, 0.05, 0.02, INK)
  }), parts: () => [part([0, 0.05, 0], rocket)] },
  { still: made(m => { const r = rng(21); for (let i = 0; i < 16; i++) { const a = i * 0.393; m.soft(Math.cos(a) * 1.35, 0.25, Math.sin(a) * 1.25, 0.42, 0.34 + (i % 3) * 0.1, 0.36, lit(hex('#5a3f42'), 0.85 + r() * 0.35), r, 0.35) } m.soft(0, 0.05, 0, 1.2, 0.22, 1.1, hex('#e8641f'), r); for (let i = 0; i < 9; i++) m.box(Math.cos(i * 0.7) * 1.05, 0.22, Math.sin(i * 0.7) * 0.98, 0.1, 0.1, 0.1, hex('#ffb04a'), 'glow') }), parts: () => [part([0, 0.2, 0], m => {
    const c = hex('#b8402f'); let was: [number, number] = [0, 0.02]
    for (let i = 1; i <= 12; i++) { const a = (i / 12) * Math.PI, y = 1.55 - Math.cos(a) * 1.55, w = Math.sin(a) * (1.18 - y * 0.09); m.tube([0, was[0], 0], [0, y, 0], Math.max(0.01, was[1]), i === 12 ? 0 : w, 16, lit(c, 0.8 + i * 0.035)); was = [y, w] }
    for (let i = 0; i < 34; i++) { const k = rng(i * 7 + 3), t = 0.14 + k() * 0.7, a = k() * 6.283, y = 1.55 - Math.cos(t * Math.PI) * 1.55, w = Math.sin(t * Math.PI) * (1.18 - y * 0.09); m.soft(Math.cos(a) * w * 0.99, y, Math.sin(a) * w * 0.99, 0.1 + (i % 3) * 0.05, 0.1 + (i % 2) * 0.05, 0.1 + (i % 3) * 0.04, i % 4 ? hex('#7a2430') : hex('#e88a4a'), rng(i)) }
  })] },
  { still: made(m => { const r = rng(33); m.soft(0, 0.6, 0, 1.55, 0.85, 1.35, hex('#a8644a'), r, 0.35); m.soft(0.1, 1.45, 0, 0.75, 0.75, 0.7, hex('#b87a52'), r, 0.3); m.soft(0.05, 2.05, 0, 0.34, 0.36, 0.34, hex('#a8644a'), r, 0.25); stones(m, 1.7, 7, hex('#a8644a'), 8) }), parts: () => [part([0.05, 2.35, 0], m => { const r = rng(35); m.soft(0.25, 1.05, 0, 1.7, 1.08, 1.3, hex('#b8704e'), r, 0.38); m.soft(-0.2, 1.75, 0, 1.0, 0.5, 0.85, hex('#c98a5e'), r, 0.3); m.box(0.6, 2.16, 0.1, 0.32, 0.07, 0.1, hex('#6fae4a')); m.box(0.9, 2.19, 0.11, 0.1, 0.09, 0.08, hex('#6fae4a')); m.box(0.42, 2.16, 0.13, 0.2, 0.03, 0.04, hex('#5f9a3f')) })] },
  { still: made(m => {
    const r = rng(41), bark = hex('#7a5638'), leaf = hex('#4f9a46')
    pipe(m, [[0, 0, -0.9], [0.05, 1.2, -1], [-0.1, 2.6, -1], [0.1, 3.9, -1.1]], i => 0.62 - i * 0.09, 10, i => lit(bark, 0.95 + i * 0.05)); for (const a of [0.4, 1.7, 2.9, 4.3, 5.4]) m.tube([Math.cos(a) * 0.4, 0.35, -0.9 + Math.sin(a) * 0.4], [Math.cos(a) * 1.15, 0, -0.9 + Math.sin(a) * 0.9], 0.24, 0.06, 6, bark)
    pipe(m, [[0, 3.4, -1], [0.1, 3.95, -0.3], [0, 4.1, 0.75], [0.05, 4.15, 1.5]], i => 0.26 - i * 0.045, 7, bark)
    for (const [x, y, z, s] of [[0, 5.3, -1.2, 1.7], [-1.5, 4.7, -1.2, 1.2], [1.55, 4.8, -1.3, 1.25], [0.5, 6.1, -1.5, 1.2], [-0.8, 5.9, -0.9, 1.05], [1.0, 5.4, -0.3, 0.9], [-1.1, 5.1, -0.2, 0.9]]) m.soft(x, y, z, s, s * 0.74, s * 0.9, lit(leaf, 0.9 + r() * 0.24), r, 0.22)
    // A sign somebody carved, a heart with nobody's name in it yet, and a door for someone small.
    m.box(-0.16, 1.55, -0.5, 0.14, 0.14, 0.06, hex('#e8a0a8')); m.box(0.02, 1.55, -0.5, 0.14, 0.14, 0.06, hex('#e8a0a8')); m.box(-0.08, 1.45, -0.5, 0.16, 0.12, 0.06, hex('#e8a0a8')); m.box(0.16, 0.05, -0.36, 0.26, 0.38, 0.08, RED); m.box(0.34, 0.22, -0.3, 0.04, 0.04, 0.04, BRASS); m.box(-0.25, 0.75, -0.42, 0.16, 0.16, 0.06, hex('#ffe08a'), 'glow')
  }), parts: () => [part([0, 4.1, 0.95], m => { for (const x of [-0.42, 0.42]) m.box(x - 0.02, -3.4, -0.02, 0.04, 3.4, 0.04, hex('#c9a96a')); m.box(-0.55, -3.46, -0.18, 1.1, 0.08, 0.36, lit(WOOD, 1.25)) })] },
  { still: made(m => { const r = rng(43), s = hex('#efe2c4'); m.tube([0, 0, 0], [0.05, 0.9, 0], 0.62, 0.42, 14, s); m.tube([0.05, 0.9, 0], [0, 1.7, 0], 0.42, 0.52, 14, lit(s, 1.04)); m.tube([0, 1.18, 0], [0, 1.3, 0], 0.62, 0.45, 14, lit(s, 0.9)); for (const [x, z, k] of [[-1.35, 0.8, 0.5], [1.4, 0.5, 0.62], [-1.1, -1.0, 0.4], [1.0, 1.35, 0.32]]) { m.tube([x, 0, z], [x, k, z], 0.1 * k + 0.04, 0.08 * k + 0.03, 7, s); m.soft(x, k, z, 0.5 * k, 0.32 * k, 0.5 * k, CAP, r); m.soft(x + 0.12 * k, k * 1.22, z + 0.2 * k, 0.09 * k, 0.07 * k, 0.09 * k, IVORY, r) } }), parts: () => [part([0, 1.6, 0], m => {
    let was: [number, number] = [0, 1.75]; for (let i = 1; i <= 7; i++) { const a = (i / 7) * 1.571, y = Math.sin(a) * 0.85, w = Math.cos(a) * 1.75; m.tube([0, was[0], 0], [0, y, 0], was[1], i === 7 ? 0 : w, 20, lit(CAP, 0.86 + i * 0.045)); was = [y, w] } m.tube([0, -0.12, 0], [0, 0, 0], 0.6, 1.74, 20, hex('#e8cfa0'))
    for (let i = 0; i < 13; i++) { const ring = i < 1 ? [1.45, 0, 1] : i < 6 ? [0.85, i, 5] : [0.32, i - 5.6, 7], t = ring[0], a = (ring[1] / ring[2]) * 6.283, y = Math.sin(t) * 0.86, w = Math.cos(t) * 1.76, z = 0.17 + ((i * 5) % 4) * 0.04; m.soft(Math.cos(a) * w, y, Math.sin(a) * w, z, z * (0.35 + Math.cos(t) * 0.5), z, IVORY, rng(i)) }
  })] },
  { still: made(m => {
    const r = rng(47), hill = hex('#5f9a48'), skin = hex('#8fb072'); m.soft(0, 0.05, -0.35, 2.0, 0.85, 1.6, hill, r, 0.15); m.soft(-1.35, 0.1, 0.5, 0.8, 0.5, 0.75, lit(hill, 0.94), r, 0.15); m.soft(1.35, 0.1, 0.5, 0.8, 0.5, 0.75, lit(hill, 1.04), r, 0.15)
    // Two eyelids, brows of bracken, and the mouth, which is where the path goes round.
    for (const s of [-1, 1]) { m.soft(s * 1.0, 0.82, -0.35, 0.42, 0.26, 0.32, skin, r); m.box(s * 1.0 - 0.32, 0.76, -0.05, 0.64, 0.045, 0.05, hex('#3a4a2c')); for (let i = 0; i < 7; i++) m.tube([s * 1.0 - 0.36 + i * 0.12, 1.02, -0.4], [s * 1.0 - 0.42 + i * 0.14, 1.3 + (i % 3) * 0.07, -0.42], 0.045, 0.01, 4, hex('#8a6a3a')) }
    for (let i = 0; i < 16; i++) { const s = i % 2 ? 1 : -1, t = i / 16; m.tube([s * 0.15, 0.62, 1.0], [s * (0.5 + t * 1.0), 0.22 + (i % 3) * 0.08, 1.25 + (i % 4) * 0.08], 0.09, 0.015, 5, lit(hex('#a8844a'), 0.85 + (i % 4) * 0.1)) }
  }), parts: () => [part([0, 0.6, 0.45], m => { const r = rng(48), skin = hex('#a4bf80'); m.tube([0, 1.15, -0.6], [0, 0.55, 0.15], 0.3, 0.5, 11, skin); m.soft(0, 0.5, 0.3, 0.62, 0.55, 0.58, skin, r); for (const s of [-1, 1]) { m.soft(s * 0.48, 0.32, 0.22, 0.32, 0.3, 0.38, lit(skin, 0.96), r); m.soft(s * 0.3, 0.16, 0.6, 0.15, 0.13, 0.14, hex('#2f3a26'), r) } m.soft(0.28, 0.85, 0.52, 0.08, 0.08, 0.08, hex('#7f9a5c'), r) })] },
  { still: made(m => {
    const g = hex('#a8a4b8'); m.tube([0, 0, 0], [0, 0.25, 0], 1.75, 1.7, 8, lit(g, 0.8)); m.tube([0, 0.25, 0], [0, 0.95, 0], 1.3, 1.15, 8, g); for (let i = 0; i < 16; i++) { const a = i * 0.3927; if (i % 2) m.tube([Math.cos(a) * 1.42, 0.25, Math.sin(a) * 1.42], [Math.cos(a) * 1.42, 0.3, Math.sin(a) * 1.42], 0.24, 0.24, 4, hex('#f0c040')); else m.tube([Math.cos(a) * 1.42, 0.25, Math.sin(a) * 1.42], [Math.cos(a) * 1.42, 0.3, Math.sin(a) * 1.42], 0.24, 0.24, 4, INK) }
    m.tube([0, 0.95, 0], [0, 1.08, 0], 1.0, 0.98, 20, hex('#5a5468'))
    for (const x of [-1.05, 0.95]) m.box(x, 0, -1.55, 0.1, 2.5, 0.1, hex('#6a6478')); m.box(-1.45, 1.95, -1.48, 2.9, 1.05, 0.08, hex('#f4f0e4')); m.box(-1.45, 2.93, -1.46, 2.9, 0.09, 0.09, INK); m.box(-1.45, 1.93, -1.46, 2.9, 0.09, 0.09, INK)
    for (const [y, w] of [[2.72, 1.9], [2.56, 1.3]]) for (let x = -w / 2 - 0.35; x < w / 2 - 0.35; x += 0.19) m.box(x, y, -1.4, 0.13, 0.09, 0.02, INK)
    // Nought.
    for (const [x, y, w, h] of [[0.85, 2.72, 0.4, 0.09], [0.85, 2.14, 0.4, 0.09], [0.8, 2.2, 0.1, 0.55], [1.2, 2.2, 0.1, 0.55]]) m.box(x, y, -1.4, w, h, 0.03, RED)
  }), parts: () => [part([0, 1.05, 0], m => { m.tube([0, 0, 0], [0, 0.35, 0], 0.82, 0.82, 20, hex('#d8301f')); m.tube([0, 0.35, 0], [0, 0.48, 0], 0.82, 0.62, 20, hex('#f0503a')); m.tube([0, 0.48, 0], [0, 0.52, 0], 0.62, 0, 20, hex('#ff7a5c')) })] },
  { still: made(m => {
    const b = hex('#2c2a3a'); m.box(-1.0, 0, -0.75, 2.0, 0.25, 1.1, lit(b, 1.35)); m.box(-0.85, 0.25, -0.6, 1.7, 5.0, 0.75, b); m.box(-0.87, 5.2, -0.62, 1.74, 0.06, 0.79, lit(b, 1.6)); for (const x of [-0.86, 0.8]) m.box(x, 0.25, 0.12, 0.06, 5.0, 0.05, lit(b, 1.5))
    // The socket, by its foot, with the look that sockets have.
    m.box(1.15, 0, -0.35, 0.95, 1.05, 0.3, hex('#e6e2d4')); m.box(1.36, 0.55, -0.06, 0.12, 0.26, 0.03, INK); m.box(1.76, 0.55, -0.06, 0.12, 0.26, 0.03, INK); m.tube([1.62, 0.26, -0.06], [1.62, 0.26, -0.03], 0.1, 0.1, 9, INK)
    pipe(m, [[-0.95, 0.1, 0.2], [-1.35, 0.08, 0.7], [-1.0, 0.08, 1.25], [-0.2, 0.08, 1.35], [0.4, 0.08, 1.0], [0.9, 0.1, 1.15]], () => 0.08, 6, INK)
  }), parts: () => [
    part([1.62, 0.12, 1.25], m => { m.box(-0.34, 0, -0.1, 0.68, 0.5, 0.45, hex('#e6e2d4')); m.box(-0.26, 0.2, -0.42, 0.11, 0.2, 0.34, BRASS); m.box(0.15, 0.2, -0.42, 0.11, 0.2, 0.34, BRASS); m.tube([0, 0.22, 0.35], [-0.6, 0.0, 0.2], 0.1, 0.08, 6, INK) }),
    part([0, 0, 0], m => { const r = rng(60); for (let j = 0; j < 15; j++) for (let i = 0; i < 6; i++) if (r() < 0.55) m.box(-0.66 + i * 0.22, 0.6 + j * 0.3, 0.15, 0.12 + (r() < 0.3 ? 0.1 : 0), 0.12, 0.03, hex(['#7fe0d0', '#9ff0b0', '#ffd98a', '#7fb8ff'][Math.floor(r() * 4)]), 'glow') }),
    part([0, 0, 0], m => { m.box(0.52, 4.9, 0.15, 0.1, 0.1, 0.03, hex('#ff5a3c'), 'glow') }),
  ] },
  { still: made(m => {
    m.tube([0, 0, 0], [0, 0.18, 0], 1.6, 1.5, 20, hex('#6a5a48')); m.tube([0, 0.18, 0], [0, 0.32, 0], 1.2, 1.1, 20, BRASS); m.tube([0, 0.3, 0], [0, 2.5, 0], 0.13, 0.1, 10, BRASS); for (const y of [0.9, 1.5, 2.1]) m.tube([0, y, 0], [0, y + 0.14, 0], 0.22, 0.22, 10, lit(BRASS, 0.85))
    for (let i = 0; i < 14; i++) { const a = i * 0.449; m.box(Math.cos(a) * 1.18 - 0.07, 0.2, Math.sin(a) * 1.18 - 0.07, 0.14, 0.12, 0.14, lit(BRASS, 0.85)) } m.soft(0, 2.85, 0, 0.42, 0.42, 0.42, hex('#ffcf5a'), rng(1)); for (let i = 0; i < 10; i++) { const a = i * 0.628; m.tube([Math.cos(a) * 0.4, 2.85 + Math.sin(a) * 0.4, 0], [Math.cos(a) * 0.72, 2.85 + Math.sin(a) * 0.72, 0], 0.07, 0, 4, hex('#ffe08a'), 'glow') }
    m.tube([1.35, 0.3, 0.6], [1.75, 0.55, 0.8], 0.05, 0.05, 6, BRASS); m.box(1.68, 0.4, 0.74, 0.12, 0.42, 0.12, RED)
  }), parts: () => ([[0.75, 0.13, '#c9a0ff', 2.7], [1.1, 0.2, '#e8703a', 2.35], [1.5, 0.24, '#4d9fe0', 1.95], [1.95, 0.34, '#d8b070', 1.5], [2.35, 0.2, '#7fc08a', 1.1]] as const).map(([far, size, c, y], i) => part([0, y, 0], m => { m.tube([0, 0, 0], [far, 0, 0], 0.035, 0.03, 5, BRASS); m.tube([far, 0, 0], [far, 0.35, 0], 0.03, 0.03, 5, BRASS); m.soft(far, 0.35 + size, 0, size, size, size, hex(c), rng(i)); if (i === 3) m.tube([far, 0.35 + size - 0.02, 0], [far, 0.35 + size + 0.02, 0], size * 1.75, size * 1.6, 16, hex('#e8d8b0')); if (i === 2) m.box(far - 0.03, 0.35 + size * 2, -0.02, 0.05, 0.2, 0.04, RED) })) },
]

export const sightModel = (which: number): Model => SIGHTS[which].still()
export const sightParts = (which: number): Part[] => SIGHTS[which].parts?.() ?? []

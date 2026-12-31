import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { type Loose, part } from '../../towns/kit.ts'
import { card, disc, FRAMES, GOLD, INK, letters, long, some, upright, type V3 } from '../kit.ts'
import { mid, type Odd, TAU, WHITE } from './kit.ts'

// The machines to play at in the shops of the land without a color: cabinets with games of their own invention, a table where a ball rolls
// among cards, a claw, a puck, and two beasts of light that fight over a table. They face south; what stands along a wall has it 0.4 behind.

export const STEEL = hex('#8e98a4'), DARK = hex('#323a48'), PALE = hex('#cdd5da'), GLASS = hex('#12222e'), RUBBER = hex('#22222e')
export const NEON = { cyan: hex('#58e8e0'), pink: hex('#ff6ab8'), yellow: hex('#ffd24a'), lime: hex('#8af060'), violet: hex('#b08aff'), orange: hex('#ff9a4a'), red: hex('#ff5a5a') }
/** Letters that shine, by their middle. */
export const neon = (m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB, lights = true) => letters(m, text, x - long(text, k) / 2, y, z, k, c, lights ? 'glow' : undefined)

/** A picture of small squares by the middle of its foot, that shines: a letter is a color of ink, a dot nothing. With deep it is as thick as that. */
export function dots(m: Model, rows: string[], ink: Record<string, RGB>, k: number, x = 0, y = 0, z = 0, deep = 0) {
  rows.forEach((row, j) => {
    for (let i = 0; i < row.length;) {
      const c = ink[row[i]]
      let n = 1
      while (row[i + n] === row[i]) n++
      if (c) { const X = x + (i - row.length / 2) * k, Y = y + (rows.length - 1 - j) * k; if (deep) m.box(X, Y, z - deep / 2, n * k, k, deep, c, 'glow'); else m.quad([X, Y, z], [X + n * k, Y, z], [X + n * k, Y + k, z], [X, Y + k, z], c, 'glow') }
      i += n
    }
  })
}

// ---- The cabinets

/** One that is seen on a screen: how it is painted, and where it is at a time, from the middle across and from the foot up, in halves of the screen's width and in its height. */
interface Sprite { rows: string[]; at(t: number): [number, number]; k?: number }
interface Game { key: string; title: string; c: RGB; light: RGB; sky: RGB; ground: RGB; ink: Record<string, RGB>; scene: Sprite[]; sprites: Sprite[] }
const still = (u: number, v: number) => (): [number, number] => [u, v]
const hop = (t: number) => Math.abs(Math.sin(t * Math.PI))
const GAMES: Game[] = [
  { // Goats, that are to get onto a cart, and are against it.
    key: 'goats', title: 'GOATS', c: hex('#3f8a5a'), light: NEON.lime, sky: hex('#24508a'), ground: hex('#3f9a4a'), ink: { w: WHITE, b: hex('#8a5432'), y: NEON.yellow, k: INK },
    scene: [{ rows: ['bbbbbbb', 'b.b.b.b', 'bbbbbbb', '.k...k.'], at: still(0.6, 0.18) }],
    sprites: [0, 1].map(i => ({ rows: ['w....', 'ww..w', '.wwww', '.w..w'], at: (t: number): [number, number] => { const u = (t * 0.45 + i * 0.5) % 1; return u < 0.75 ? [-0.8 + u * 1.55, 0.18 + hop(u * 4) * 0.2] : [0.36 - (u - 0.75) * 5, 0.2 + hop((u - 0.75) * 4) * 0.5] } })),
  },
  { // A queue, in which one stands.
    key: 'queue', title: 'QUEUE', c: hex('#b8863a'), light: NEON.yellow, sky: hex('#3a3252'), ground: hex('#6a5f86'), ink: { a: NEON.cyan, p: hex('#ffd0a0'), g: hex('#9a90b8'), y: NEON.yellow, r: NEON.red },
    scene: [{ rows: ['yyyyy', 'y...y', 'yyyyy', 'yyyyy', 'yyyyy'], at: still(0.72, 0.18) }, ...[-0.45, -0.1, 0.25].map(u => ({ rows: ['p', 'g', 'g'], at: still(u, 0.18) }))],
    sprites: [{ rows: ['p', 'a', 'a'], at: t => { const n = Math.floor(t / 1.6) % 4; return [n === 3 ? -0.8 + (t % 1.6) * 0.03 : -0.8 + n * 0.02, 0.18 + (t % 1.6 < 0.2 ? 0.05 : 0)] } }, { rows: ['rrr.r', 'r.r.r', 'rrr.r'], k: 0.02, at: still(-0.5, 0.72) }],
  },
  { // A moat with somebody in it, and somebody who is about to be.
    key: 'moat', title: 'MOAT 2', c: hex('#3a5a98'), light: NEON.cyan, sky: hex('#5a3a6a'), ground: hex('#2f7ac0'), ink: { g: NEON.lime, r: NEON.red, w: WHITE, s: PALE, p: hex('#ffd0a0') },
    scene: [{ rows: ['s.s.s', 'sssss', 'ss.ss', 'ss.ss', 'sssss'], at: still(0.68, 0.18) }, { rows: ['sss', 'sss'], at: still(-0.85, 0.1) }],
    sprites: [{ rows: ['.g....', 'ggwwww', 'gggggg'], at: t => [Math.sin(t * 0.8) * 0.35, 0.06] }, { rows: ['.r.', '.p.', 'sss', '.s.', 's.s'], at: t => { const u = (t * 0.4) % 1; return [-0.85 + u * 1.05, u < 0.55 ? 0.26 + hop(u / 0.55) * 0.42 : 0.26 - (u - 0.55) * 1.4] } }],
  },
  { // Onions that fall, and a pot that is never quite there.
    key: 'soup', title: 'SOUP!', c: hex('#b8503a'), light: NEON.orange, sky: hex('#4a2436'), ground: hex('#8a4a3a'), ink: { y: NEON.yellow, g: NEON.lime, s: PALE, o: NEON.orange, w: WHITE },
    scene: [{ rows: ['w.w.w.w'], at: still(-0.4, 0.8), k: 0.02 }],
    sprites: [{ rows: ['ooooooo', 's.....s', 'sssssss', '.sssss.'], at: t => [Math.sin(t * 1.1) * 0.6, 0.1] }, ...[0, 1, 2].map(i => ({ rows: ['.g.', 'yyy', 'yyy'], at: (t: number): [number, number] => { const u = (t * 0.5 + i / 3) % 1; return [Math.sin((Math.floor(t * 0.5 + i / 3) * 3 + i) * 2.3) * 0.75, 0.85 - u * 0.7] } }))],
  },
  { // A dragon on what it owns, and somebody with a form.
    key: 'taxes', title: 'TAXES', c: hex('#8a3a6a'), light: NEON.pink, sky: hex('#201c3a'), ground: hex('#5a4a3a'), ink: { r: NEON.red, y: NEON.yellow, w: WHITE, b: hex('#6ab0ff'), p: hex('#ffd0a0') },
    scene: [{ rows: ['...y...', '.yyyyy.', 'yyyyyyy'], at: still(0.52, 0.18) }, { rows: ['rr....', 'wr....', 'rrr..r', '..rrrr', '..r.r.'], at: still(0.5, 0.38) }],
    sprites: [{ rows: ['.p.', 'bbw', '.b.', 'b.b'], at: t => { const u = (t * 0.3) % 1; return u < 0.62 ? [-0.85 + u * 1.2, 0.18 + hop(u * 9) * 0.04] : [-0.1 - (u - 0.62) * 2, 0.18 + hop((u - 0.62) * 2.6) * 0.45] } }, { rows: ['y.y', '.yy', 'y.y'], at: t => { const u = (t * 0.3) % 1; return u > 0.52 && u < 0.7 ? [0.16 - (u - 0.52) * 1.6, 0.42] : [9, -9] } }],
  },
  { // A race that began in spring.
    key: 'snails', title: 'SNAIL', c: hex('#6a4a9a'), light: NEON.violet, sky: hex('#3a7a9a'), ground: hex('#5a5a68'), ink: { p: NEON.pink, y: NEON.yellow, w: WHITE, c: NEON.cyan, k: INK },
    scene: [{ rows: ['wk', 'kw', 'wk', 'kw', 'wk', 'kw', 'wk'], at: still(0.8, 0.12) }, { rows: ['wwww...wwww'], at: still(0, 0.1), k: 0.03 }],
    sprites: [{ rows: ['.pp..w', 'pppp.w', 'ppppww', 'wwwww.'], at: t => [-0.6 + ((t * 0.012) % 1) * 1.2, 0.3] }, { rows: ['.cc..y', 'cccc.y', 'ccccyy', 'yyyyy.'], at: t => [-0.7 + ((t * 0.011 + 0.4) % 1) * 1.2, 0.12] }],
  },
]
const TALL = 0.5, HALF = 0.31, LEAN = 0.13, FOOT = 0.94
const screen = (u: number, v: number, o = 0): V3 => [u, FOOT + v * TALL, 0.12 - v * LEAN + o]

/** A cabinet: its foot, its stick and its buttons, a screen that leans back, and its name in lights. */
function cabinet(m: Model, { title, c, light, sky, ground, ink, scene }: Game) {
  m.box(-0.42, 0, -0.38, 0.84, 0.09, 0.7, RUBBER); m.box(-0.4, 0.09, -0.38, 0.8, 0.67, 0.62, c); m.box(-0.4, 0.7, 0.22, 0.8, 0.07, 0.13, DARK)
  for (const s of [-1, 1]) { const x = s > 0 ? 0.39 : -0.44; m.box(x, 0.05, -0.38, 0.05, 0.9, 0.7, lit(c, 0.78)); m.box(x, 0.95, -0.38, 0.05, 0.92, 0.53, lit(c, 0.78)); m.box(x + (s > 0 ? 0.05 : -0.008), 0.5, -0.3, 0.008, 0.1, 0.46, light, 'glow') }
  m.quad([-0.39, 0.77, 0.35], [0.39, 0.77, 0.35], [0.39, 0.9, 0.12], [-0.39, 0.9, 0.12], DARK)
  m.tube([-0.19, 0.83, 0.24], [-0.17, 0.95, 0.25], 0.014, 0.014, 5, PALE); m.soft(-0.17, 0.97, 0.25, 0.04, 0.04, 0.04, NEON.red, mid); for (let i = 0; i < 3; i++) m.box(0.04 + i * 0.1, 0.825 + (i % 2) * 0.02, 0.23 - (i % 2) * 0.05, 0.06, 0.025, 0.06, [NEON.yellow, NEON.cyan, light][i], 'glow')
  // Behind the screen, and the screen.
  m.box(-0.39, 0.9, -0.38, 0.78, 0.62, 0.36, DARK); m.quad([-0.39, 0.9, 0.12], [0.39, 0.9, 0.12], [0.39, 1.52, -0.03], [-0.39, 1.52, -0.03], INK)
  const face = (u0: number, v0: number, u1: number, v1: number, o: number, q: RGB) => m.quad(screen(u0, v0, o), screen(u1, v0, o), screen(u1, v1, o), screen(u0, v1, o), q, 'glow')
  face(-HALF, 0, HALF, 1, 0.006, lit(sky, 0.8)); face(-HALF, 0, HALF, 0.18, 0.01, lit(ground, 0.85)); face(-HALF, 0.9, -HALF + 0.22, 0.94, 0.01, WHITE); face(HALF - 0.12, 0.9, HALF, 0.94, 0.01, light)
  for (const { rows, at, k = 0.034 } of scene) { const [u, v] = at(0), [x, y, z] = screen(u * HALF, v, 0.02); dots(m, rows, ink, k, x, y, z) }
  // Its name over it; and where the coins go in, and where one hopes that they come out.
  m.box(-0.44, 1.52, -0.38, 0.88, 0.35, 0.53, lit(c, 0.7)); m.box(-0.39, 1.555, 0.15, 0.78, 0.28, 0.012, mix(light, INK, 0.72)); neon(m, title, 0, 1.6, 0.166, title.length > 5 ? 0.031 : 0.036, light)
  m.box(-0.17, 0.2, 0.24, 0.34, 0.4, 0.02, STEEL); for (const s of [-1, 1]) m.box(s * 0.08 - 0.03, 0.42, 0.26, 0.06, 0.1, 0.008, NEON.orange, 'glow'); m.box(-0.09, 0.26, 0.26, 0.18, 0.09, 0.008, INK)
}
const played = (g: Game): Odd => ({
  still: m => cabinet(m, g),
  parts: () => g.sprites.map(({ rows, at, k = 0.034 }) => part([0, 0, 0], m => dots(m, rows, g.ink, k), (o, t) => { const [u, v] = at(t), [x, y, z] = screen(u * HALF, v, 0.026); o.position.x = x; o.position.y = y; o.position.z = z; o.visible = u < 2 })),
})

// ---- The table with the ball: three tiles by four, with the wall behind it

/** A spot on its slope: from the middle across, from the flippers up, and so much over it. */
const slope = (u: number, w: number, o = 0): V3 => [u * 1.24, 0.8 + w * 0.62 + o, 1.72 - w * 3.02]
const BUMPERS: [number, number, RGB][] = [[-0.42, 0.62, NEON.pink], [0.36, 0.66, NEON.cyan], [-0.02, 0.82, NEON.yellow]], FLIPS: [number, number][] = [[-0.42, -1], [0.3, 1]]
/** Where the ball is at each second of its round: up the lane, about the bumpers, and off a flipper twice; and then, as ever, down the middle. */
const ROUND: [number, number, number][] = [[0, 0.93, 0.05], [0.7, 0.93, 0.9], [1.0, 0.5, 0.97], [1.4, 0.02, 0.9], [1.7, -0.36, 0.68], [2.0, 0.28, 0.7], [2.25, 0.03, 0.78], [2.6, 0.72, 0.5], [3.1, 0.2, 0.08], [3.6, -0.5, 0.93], [4.0, -0.75, 0.6], [4.4, -0.4, 0.56], [5.0, -0.3, 0.08], [5.5, 0.32, 0.6], [5.8, -0.38, 0.66], [6.1, 0.0, 0.76], [6.4, 0.3, 0.72], [7.4, -0.05, 0.12], [7.8, -0.05, -0.04], [9, -0.05, -0.04]]
function ballAt(t: number): [number, number] {
  const n = ROUND.findIndex(r => r[0] > t), [a, u, w] = ROUND[n - 1], [b, u1, w1] = ROUND[n], k = (t - a) / (b - a)
  return [u + (u1 - u) * k, w + (w1 - w) * k]
}
const near = (t: number, u: number, w: number, far: number) => { const [x, y] = ballAt(t % 9); return Math.max(0, 1 - Math.hypot(x - u, (y - w) * 2) / far) }
const wurm: Odd = {
  still(m, _, r) {
    const RED = hex('#a8364a')
    for (const s of [-1, 1]) for (const z of [1.55, -1.5]) m.tube([s * 1.2, 0, z], [s * 1.2, 0.5, z], 0.05, 0.07, 6, PALE)
    // The box, and the slope in it, with a picture on it of what one is after.
    for (const s of [-1, 1]) { const x = s * 1.36; m.quad(s > 0 ? [x, 0.36, 1.85] : [x, 0.36, -1.5], s > 0 ? [x, 0.36, -1.5] : [x, 0.36, 1.85], s > 0 ? [x, 1.56, -1.5] : [x, 0.94, 1.85], s > 0 ? [x, 0.94, 1.85] : [x, 1.56, -1.5], RED); m.tube([x, 0.95, 1.85], [x, 1.57, -1.5], 0.05, 0.05, 6, PALE) }
    m.box(-1.38, 0.36, 1.78, 2.76, 0.58, 0.1, RED); m.box(-1.38, 0.94, 1.76, 2.76, 0.05, 0.14, PALE); neon(m, 'PULL', 0.98, 0.6, 1.885, 0.03, NEON.yellow); m.tube([1.15, 0.66, 1.88], [1.15, 0.66, 2.02], 0.025, 0.025, 6, PALE); m.soft(1.15, 0.66, 2.05, 0.06, 0.06, 0.05, NEON.red, mid); m.box(-0.36, 0.44, 1.88, 0.72, 0.36, 0.02, DARK); for (const s of [-1, 1]) m.box(s * 0.17 - 0.04, 0.6, 1.9, 0.08, 0.13, 0.01, NEON.orange, 'glow')
    const on = (u0: number, w0: number, u1: number, w1: number, o: number, c: RGB, glow = false) => m.quad(slope(u0, w0, o), slope(u1, w0, o), slope(u1, w1, o), slope(u0, w1, o), c, glow ? 'glow' : undefined)
    on(-1.06, -0.03, 1.06, 1.03, 0, hex('#1f3a5a')); on(-0.84, 0.02, 0.84, 0.5, 0.006, hex('#2a5a78')); on(-1.02, 0.86, 0.8, 1.0, 0.006, hex('#3a2a5a'))
    // The wurm, in coils from the top to the bottom, with its mouth where the ball goes.
    const coil = (i: number): [number, number] => [Math.sin(i * 0.135) * 0.6 * Math.min(1, i / 22 + 0.1), 0.1 + i * 0.0042], edge = (i: number, s: number): [number, number] => { const [a, b] = coil(i - 0.5), [p, q] = coil(i + 0.5), x = (p - a) * 1.24, z = (q - b) * 3.02, l = Math.hypot(x, z), k = (s * (0.12 - i * 0.0007)) / l, [u, w] = coil(i); return [u - (z * k) / 1.24, w + (x * k) / 3.02] }
    for (let i = 95; i >= 0; i--) { const [a, b, p, q] = [edge(i, -1), edge(i, 1), edge(i + 1, 1), edge(i + 1, -1)], o = 0.03 - i * 0.0002, c = Math.floor(i / 5) % 2 ? hex('#4f9a50') : hex('#74c462'); m.quad(slope(...a, o), slope(...b, o), slope(...p, o), slope(...q, o), c); m.quad(slope(...b, o), slope(...a, o), slope(...q, o), slope(...p, o), c) }
    on(-0.17, 0.045, 0.17, 0.125, 0.034, hex('#7ccc68')); on(-0.11, 0.03, 0.11, 0.075, 0.037, hex('#3a1a2a')); for (const s of [-1, 1]) { on(s * 0.1 - 0.035, 0.095, s * 0.1 + 0.035, 0.12, 0.038, WHITE); on(s * 0.1 - 0.012, 0.095, s * 0.1 + 0.012, 0.11, 0.04, INK) }
    for (const [u, w, c] of [[-0.8, 0.3, NEON.orange], [-0.8, 0.36, NEON.orange], [-0.8, 0.42, NEON.yellow], [0.74, 0.3, NEON.cyan], [0.74, 0.36, NEON.cyan], [0.74, 0.42, NEON.lime], [-0.24, 0.92, NEON.pink], [0.1, 0.92, NEON.pink], [0.44, 0.92, NEON.pink]] as [number, number, RGB][]) on(u - 0.05, w, u + 0.05, w + 0.03, 0.012, c, true)
    // The lane, the gutters to the flippers, posts, and cards that stand at the top to be knocked down.
    m.tube(slope(0.84, 0.0, 0.06), slope(0.84, 0.84, 0.06), 0.03, 0.03, 5, STEEL); for (const s of [-1, 1]) { const a = s < 0 ? -1.0 : 0.8; m.tube(slope(a, 0.3, 0.07), slope(s < 0 ? -0.5 : 0.38, 0.13, 0.07), 0.035, 0.035, 6, NEON.orange) }
    for (let i = 0; i < 5; i++) { const [x, y, z] = slope(-0.86 + i * 0.11, 0.72 + i * 0.045); upright(m, x, y, z, some(r, FRAMES), 0.8) } for (const [u, w] of [[-0.62, 0.45], [0.6, 0.46], [0.62, 0.84]]) { m.tube(slope(u, w), slope(u, w, 0.16), 0.05, 0.04, 7, WHITE); m.soft(...slope(u, w, 0.18), 0.05, 0.03, 0.05, NEON.red, mid) }
    // What stands up behind: its name and its picture.
    m.box(-1.42, 1.2, -1.98, 2.84, 1.62, 0.42, RED); m.box(-1.42, 0, -1.98, 2.84, 1.2, 0.4, lit(RED, 0.7)); m.box(-1.48, 2.82, -2.0, 2.96, 0.1, 0.5, PALE); m.box(-1.32, 1.62, -1.56, 2.64, 1.12, 0.02, hex('#241a3a'))
    neon(m, 'WURM DROP', 0, 2.42, -1.53, 0.05, NEON.yellow); m.box(-1.24, 1.68, -1.545, 1.1, 0.2, 0.02, INK); m.box(0.14, 1.68, -1.545, 1.1, 0.2, 0.02, INK)
    for (let i = 0; i < 9; i++) disc(m, -0.98 + i * 0.245, 2.12 + Math.sin(i * 1.1) * 0.12, -1.535 + i * 0.002, 0.12, i % 2 ? hex('#5fae5a') : hex('#7ccc68'), undefined, 12); disc(m, 1.12, 2.16, -1.51, 0.17, hex('#7ccc68'), undefined, 14); disc(m, 1.18, 2.22, -1.505, 0.045, WHITE, undefined, 8); disc(m, 1.19, 2.22, -1.5, 0.02, INK, undefined, 6); m.box(1.1, 2.07, -1.505, 0.17, 0.03, 0.004, INK)
    for (let i = 0; i < 15; i++) m.box(-1.36 + i * 0.19, 2.86, -1.52, 0.05, 0.05, 0.05, i % 2 ? WHITE : NEON.yellow, 'glow')
  },
  parts: () => [
    ...BUMPERS.map(([u, w, c]) => part(slope(u, w), m => { m.tube([0, 0, 0], [0, 0.12, 0], 0.1, 0.1, 12, WHITE); m.tube([0, 0.12, 0], [0, 0.17, 0], 0.17, 0.13, 14, c, 'glow') }, (o, t) => { const k = 1 + near(t, u, w, 0.26) * 0.55; o.scale.set(k, 1 + (k - 1) * 0.6, k) })),
    ...FLIPS.map(([u, s]) => part(slope(u, 0.115, 0.07), m => { m.tube([0, 0, 0], [-s * 0.34, 0, 0], 0.055, 0.035, 7, NEON.red); m.tube([0, -0.06, 0], [0, 0.05, 0], 0.05, 0.05, 8, WHITE) }, (o, t) => { const k = near(t, s < 0 ? -0.3 : 0.2, 0.08, 0.3); o.rotation.y = s * (0.4 - k * 0.95); o.rotation.x = 0 })),
    part([0, 0, 0], m => m.soft(0, 0.07, 0, 0.07, 0.07, 0.07, PALE, mid), (o, t) => { const u = t % 9, [a, w] = ballAt(u), [x, y, z] = slope(a, w); o.position.x = x; o.position.y = y - (w < 0.02 && u > 7 ? 0.2 : 0); o.position.z = z }),
    // The score goes up with every knock; it is the same score each evening.
    ...['0', '120', '4,480', '9,955'].map((n, i) => part([0.69, 1.73, -1.52], m => neon(m, n, 0, 0, 0, 0.024, NEON.orange), (o, t) => { const u = t % 9; o.visible = i === (u < 1.7 ? 0 : u < 3.4 ? 1 : u < 5.6 ? 2 : 3) })),
    ...['BALL 1', 'OH NO'].map((n, i) => part([-0.69, 1.73, -1.52], m => neon(m, n, 0, 0, 0, 0.024, i ? NEON.red : NEON.lime), (o, t) => { const u = t % 9; o.visible = i ? u > 7.4 && t % 0.4 < 0.25 : u <= 7.4 })),
  ],
}

// ---- Beasts of light over a table

const DRAGON = ['........d.........', '..d....dd.....h.h.', '..dd..ddd....####.', '..ddddddd...##o###', '...dddddd...###www', '....ddddd..###....', '#....dddd.###.....', '##..##########....', '.#############....', '..###bbbbbb##.....', '...##bbbbb##......', '...###...###......', '...##....##.......', '..###...###.......']
const HEN = ['....r.r.......', '...rrrr.......', '...####.......', 'yy##o###......', '.yy####.......', '..r####....##.', '..r#####..###.', '...##########.', '...###dddd###.', '...##dddddd##.', '....##dddd##..', '.....######...', '......y..y....', '.....yy.yy....']
const swing = (t: number, off: number): number => { const u = (t * 0.32 + off) % 1; return u < 0.12 ? Math.sin((u / 0.12) * Math.PI) : 0 }
const shimmer = (o: Loose, t: number) => { o.visible = (t * 7) % 13 > 0.16 }
const arena: Odd = {
  still(m, of, r) {
    disc(m, 0, 0.02, 0, 2.46, lit(DARK, 0.8), undefined, 40, 1.46); for (const [k, c, y] of [[2.36, NEON.cyan, 0.026], [2.3, DARK, 0.032], [1.72, NEON.pink, 0.038], [1.67, lit(DARK, 1.15), 0.044]] as [number, RGB, number][]) disc(m, 0, y, 0, k, c, c === NEON.cyan || c === NEON.pink ? 'glow' : undefined, 40, k * 0.6)
    for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU + 0.13; m.box(Math.cos(a) * 2.02 - 0.05, 0.03, Math.sin(a) * 1.22 - 0.03, 0.1, 0.03, 0.06, i % 3 ? STEEL : NEON.yellow, i % 3 ? undefined : 'glow') }
    // The table, with a game laid out on it, and in its middle the lens that it all comes out of.
    m.tube([0, 0, 0], [0, 0.1, 0], 0.62, 0.5, 14, DARK); m.tube([0, 0.1, 0], [0, 0.56, 0], 0.24, 0.3, 10, STEEL); m.tube([0, 0.56, 0], [0, 0.64, 0], 0.8, 0.98, 8, of.dark, undefined, Math.PI / 8); m.tube([0, 0.64, 0], [0, 0.68, 0], 1.0, 1.0, 8, PALE, undefined, Math.PI / 8); m.tube([0, 0.68, 0], [0, 0.69, 0], 0.93, 0.93, 8, GLASS, undefined, Math.PI / 8)
    for (const s of [-1, 1]) { for (let i = 0; i < 4; i++) card(m, s * 0.7, 0.692, -0.3 + i * 0.2, some(r, FRAMES), r() < 0.3); for (let i = 0; i < 2; i++) card(m, s * 0.45, 0.692, -0.1 + i * 0.22, some(r, FRAMES)); m.tube([s * 1.5, 0, 0], [s * 1.5, 0.34, 0], 0.12, 0.08, 8, STEEL); m.tube([s * 1.5, 0.34, 0], [s * 1.5, 0.41, 0], 0.25, 0.25, 14, s < 0 ? NEON.cyan : NEON.pink) }
    m.tube([0, 0.69, 0], [0, 0.78, 0], 0.26, 0.2, 14, STEEL); m.tube([0, 0.78, 0], [0, 0.79, 0], 0.17, 0.17, 14, hex('#d8fbff'), 'glow')
  },
  parts: () => [
    part([-0.62, 1.62, -0.1], m => dots(m, DRAGON, { '#': hex('#2488a4'), d: hex('#165a7c'), b: hex('#58b4c0'), h: hex('#d8c060'), w: WHITE, o: WHITE }, 0.07, 0, 0, 0, 0.09), (o, t) => { const k = swing(t, 0), hit = swing(t, 0.45); o.position.x += k * 0.34 - hit * 0.14; o.position.y += Math.sin(t * 1.9) * 0.035 + k * 0.1; o.rotation.z = -k * 0.22 + hit * 0.18; o.rotation.y = Math.sin(t * 0.7) * 0.22; shimmer(o, t) }),
    part([0.66, 1.62, -0.1], m => dots(m, HEN, { '#': hex('#b0407a'), d: hex('#74285a'), r: hex('#d8502e'), y: hex('#d09a28'), o: WHITE }, 0.07, 0, 0, 0, 0.09), (o, t) => { const k = swing(t, 0.55), hit = swing(t, 0.9); o.position.x += -k * 0.42 + hit * 0.14; o.position.y += Math.abs(Math.sin(t * 2.6)) * 0.05 + k * 0.16; o.rotation.z = k * 0.3 - hit * 0.16; o.rotation.y = Math.sin(t * 0.6 + 1) * 0.22; shimmer(o, t + 3) }),
    // Sparks of what it is all made of, on their way up; and the points, which are over the heads of both.
    ...Array.from({ length: 7 }, (_, i) => part([0, 0.8, 0], m => m.box(-0.018, 0, -0.018, 0.036, 0.036, 0.036, i % 2 ? NEON.cyan : NEON.pink, 'glow'), (o, t) => { const u = (t * 0.35 + i / 7) % 1, a = i * 2.4 + t * 0.8; o.position.x += Math.cos(a) * u * 0.75; o.position.z += Math.sin(a) * u * 0.4; o.position.y += u * 0.95; o.scale.setScalar(1.2 - u) })),
    ...[['7', -0.62, NEON.cyan], ['41', 0.7, NEON.pink]].map(([n, x, c]) => part([x as number, 2.66, 0], m => neon(m, n as string, 0, 0, 0, 0.045, c as RGB), (o, t) => { o.position.y += Math.sin(t * 1.4 + (x as number)) * 0.03 })),
  ],
}

// ---- The claw, two tiles by two

const PLUSH = [hex('#7ac05a'), hex('#e8703a'), hex('#c87ad8'), hex('#5ab0e0'), hex('#f0c040'), hex('#e85a7a')]
function toy(m: Model, x: number, y: number, z: number, k: number, c: RGB) {
  m.soft(x, y, z, 0.14 * k, 0.13 * k, 0.13 * k, c, mid, 0, undefined, 14, 1); for (const s of [-1, 1]) { m.tube([x + s * 0.08 * k, y + 0.07 * k, z], [x + s * 0.17 * k, y + 0.19 * k, z], 0.045 * k, 0.01, 4, lit(c, 0.85)); m.box(x + s * 0.05 * k - 0.018 * k, y + 0.02 * k, z + 0.12 * k, 0.036 * k, 0.05 * k, 0.015, INK) }
}
/** Where the claw is at a time of its round of ten seconds, how far it is down, and whether it has something. It lets go of it halfway home. */
function claw(t: number): { x: number; z: number; down: number; holds: boolean; fell: number } {
  const n = Math.floor(t / 10), u = t % 10, x1 = Math.sin(n * 2.1) * 0.35 + 0.18, z1 = Math.cos(n * 1.7) * 0.2 - 0.1, ease = (a: number, b: number) => { const k = Math.max(0, Math.min(1, (u - a) / (b - a))); return k * k * (3 - 2 * k) }, out = ease(0.5, 3), back = ease(6.6, 9.2)
  return { x: -0.5 + (x1 + 0.5) * (out - back), z: 0.4 + (z1 - 0.4) * (out - back), down: ease(3.4, 4.6) - ease(5.1, 6.4), holds: u > 4.7 && u < 7.7, fell: u >= 7.7 && u < 8.2 ? (u - 7.7) / 0.5 : 0 }
}
const grabber: Odd = {
  still(m, _, r) {
    const P = hex('#c8508a')
    m.box(-0.86, 0, -0.84, 1.72, 0.08, 1.66, RUBBER); m.box(-0.82, 0.08, -0.8, 1.64, 0.66, 1.56, P); m.box(-0.88, 0.72, -0.86, 1.76, 0.07, 1.68, PALE)
    for (const x of [-0.84, 0.78]) for (const z of [-0.82, 0.7]) m.box(x, 0.79, z, 0.06, 1.12, 0.06, PALE); m.box(-0.8, 0.79, -0.8, 1.6, 1.12, 0.03, hex('#4a3a7a')); for (let i = 0; i < 9; i++) m.box(-0.7 + (i % 3) * 0.55 + (i % 2) * 0.1, 1.0 + Math.floor(i / 3) * 0.28, -0.765, 0.05, 0.05, 0.004, [NEON.yellow, NEON.cyan, NEON.pink][i % 3], 'glow')
    m.box(-0.88, 1.9, -0.86, 1.76, 0.4, 1.66, P); m.box(-0.74, 1.95, 0.8, 1.48, 0.3, 0.014, INK); neon(m, 'CLAW', 0, 1.995, 0.818, 0.044, NEON.yellow); for (let i = 0; i < 10; i++) m.box(-0.84 + i * 0.18, 2.3, 0.7, 0.05, 0.05, 0.05, i % 2 ? WHITE : NEON.pink, 'glow')
    for (let i = 0; i < 17; i++) { const x = -0.12 + r() * 0.8, z = -0.62 + r() * 1.05; toy(m, i > 12 ? x - 0.5 * r() : x, 0.88 + (i > 10 ? 0.14 : 0), z, 0.95 + r() * 0.3, some(r, PLUSH)) } for (let i = 0; i < 3; i++) toy(m, -0.65 + i * 0.22, 0.88, -0.6, 1, PLUSH[i])
    // The hole, the flap, the stick, and a slot.
    m.box(-0.78, 0.79, 0.2, 0.5, 0.02, 0.5, INK); m.box(-0.28, 0.79, 0.18, 0.02, 0.24, 0.52, hex('#a8c8d0')); m.box(-0.7, 0.2, 0.76, 0.5, 0.34, 0.02, INK); m.box(-0.66, 0.4, 0.785, 0.42, 0.12, 0.012, STEEL)
    m.box(0.0, 0.46, 0.76, 0.76, 0.08, 0.2, DARK); m.tube([0.18, 0.54, 0.86], [0.2, 0.68, 0.87], 0.016, 0.016, 5, PALE); m.soft(0.2, 0.7, 0.87, 0.045, 0.045, 0.045, NEON.red, mid); m.box(0.44, 0.54, 0.82, 0.12, 0.03, 0.08, NEON.lime, 'glow'); m.box(0.3, 0.16, 0.76, 0.3, 0.22, 0.02, GOLD); m.box(0.43, 0.2, 0.78, 0.03, 0.13, 0.006, INK)
  },
  parts: () => [
    part([0, 1.84, 0], m => m.box(-0.8, 0, -0.02, 1.6, 0.05, 0.04, STEEL), (o, t) => { o.position.z = claw(t).z }),
    part([0, 1.82, 0], m => m.box(-0.08, 0, -0.08, 0.16, 0.08, 0.16, DARK), (o, t) => { const c = claw(t); o.position.x = c.x; o.position.z = c.z }),
    part([0, 1.84, 0], m => m.box(-0.012, -1, -0.012, 0.024, 1, 0.024, STEEL), (o, t) => { const c = claw(t); o.position.x = c.x; o.position.z = c.z; o.scale.set(1, 0.16 + c.down * 0.5, 1) }),
    part([0, 1.66, 0], m => { m.soft(0, 0, 0, 0.07, 0.05, 0.07, PALE, mid); for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU + 0.5, c = Math.cos(a), s = Math.sin(a); m.tube([c * 0.05, 0, s * 0.05], [c * 0.16, -0.1, s * 0.16], 0.02, 0.018, 5, PALE); m.tube([c * 0.16, -0.1, s * 0.16], [c * 0.07, -0.22, s * 0.07], 0.018, 0.012, 5, PALE) } }, (o, t) => { const c = claw(t); o.position.x = c.x; o.position.z = c.z; o.position.y -= c.down * 0.5; o.rotation.z = Math.sin(t * 4) * 0.05 }),
    part([0, 1.46, 0], m => toy(m, 0, 0, 0, 1, PLUSH[0]), (o, t) => { const c = claw(t), last = claw(Math.floor(t / 10) * 10 + 7.7); o.visible = c.holds || c.fell > 0; o.position.x = c.fell ? last.x : c.x; o.position.z = c.fell ? last.z : c.z; o.position.y -= c.fell ? c.fell * c.fell * 0.52 : c.down * 0.5 }),
    part([0, 0.8, 0.74], m => { m.box(-0.78, 0, 0, 1.56, 1.1, 0.01, WHITE) }, () => {}, 0.1),
  ],
}

/** A table for two with a puck that floats: three tiles by two, and one stands at its ends. */
const puck: Odd = {
  still(m) {
    const B = hex('#3a5a98')
    m.box(-0.9, 0, -0.42, 1.8, 0.1, 0.84, RUBBER); m.box(-0.98, 0.1, -0.5, 1.96, 0.38, 1.0, B); m.box(-1.06, 0.48, -0.58, 2.12, 0.08, 1.16, lit(B, 0.7)); m.box(-0.98, 0.56, -0.5, 1.96, 0.012, 1.0, hex('#dfeef4')); for (const z of [-0.58, 0.5]) m.box(-1.06, 0.56, z, 2.12, 0.09, 0.08, PALE); for (const s of [-1, 1]) for (const z of [-0.5, 0.2]) m.box(s > 0 ? 0.98 : -1.06, 0.56, z, 0.08, 0.09, 0.3, PALE)
    m.box(-0.01, 0.572, -0.5, 0.02, 0.003, 1.0, NEON.red); disc(m, 0, 0.574, 0, 0.2, NEON.cyan, undefined, 18, 0.2); disc(m, 0, 0.576, 0, 0.17, hex('#dfeef4'), undefined, 18, 0.17); for (const s of [-1, 1]) m.box(-1.06, 0.5, s > 0 ? 0.58 : -0.59, 2.12, 0.035, 0.012, NEON.cyan, 'glow')
    neon(m, 'HOVER PUCK', 0, 0.15, 0.515, 0.03, NEON.yellow)
  },
  parts: () => {
    // From side to side by way of the edge; and each of the two is always just in time.
    const wave = (u: number) => Math.abs(((u % 2) + 2) % 2 - 1), x = (t: number) => (wave(t * 0.9) * 2 - 1) * 0.74, z = (t: number) => (wave(t * 1.37 + 0.3) * 2 - 1) * 0.36
    return [part([0, 0.575, 0], m => { m.tube([0, 0, 0], [0, 0.03, 0], 0.07, 0.07, 12, NEON.pink); m.tube([0, 0.03, 0], [0, 0.034, 0], 0.04, 0.04, 10, WHITE) }, (o, t) => { o.position.x = x(t); o.position.z = z(t) }),
      ...[-1, 1].map(s => part([s * 0.84, 0.575, 0], m => { m.tube([0, 0, 0], [0, 0.04, 0], 0.09, 0.08, 12, s < 0 ? NEON.lime : NEON.orange); m.tube([0, 0.04, 0], [0, 0.12, 0], 0.035, 0.045, 8, s < 0 ? NEON.lime : NEON.orange) }, (o, t) => { const close = Math.max(0, 1 - Math.abs(x(t) - s * 0.74) * 1.3); o.position.z = z(t) * (0.35 + close * 0.65); o.position.x -= s * close * 0.05 }))]
  },
}

export const ARCADE: Record<string, Odd> = {
  ...Object.fromEntries(GAMES.map(g => [`vend ${g.key}`, played(g)])),
  'vend wurm': wurm, 'vend arena': arena, 'vend claw': grabber, 'vend puck': puck,
}

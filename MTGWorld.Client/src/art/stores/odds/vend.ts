import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { part, type Part, puffs } from '../../towns/kit.ts'
import { cat } from '../homely.ts'
import { card, CREAM, disc, FRAMES, GOLD, INK, PACKS, some, upright } from '../kit.ts'
import { ARCADE, DARK, dots, GLASS, NEON, neon, PALE, RUBBER, STEEL } from './arcade.ts'
import { BLUE, mid, type Odd, price, SKIN, TAU, WHITE, YELLOW } from './kit.ts'

// What stands about in the shops of the land without a color, where nobody is needed: machines that cook, think, tell fortunes, mend each
// other and put people to bed. What there is to play at is in arcade.ts. What stands along a wall has it 0.4 behind its middle.

const TIN = hex('#b8c4cc'), CHROME = hex('#dfe8ec'), RUBY = hex('#c8383f'), NIGHT = hex('#1a2233'), WARM = hex('#ffdf9a')
/** Two eyes that shut now and then, each so wide and high, so far apart. */
const eyes = (x: number, y: number, z: number, apart: number, w: number, h: number, c: RGB, off = 0, look = 0): Part => part([x, y, z], m => { for (const s of [-1, 1]) m.box(s * apart - w / 2, -h / 2, 0, w, h, 0.012, c, 'glow') }, (o, t) => { const u = (t + off) % 5.3; o.scale.set(1, u < 0.12 || (u > 0.3 && u < 0.4) ? 0.12 : 1, 1); if (look) o.position.x += Math.max(-1, Math.min(1, Math.sin(t * 0.5 + off) * 2.2)) * look })
/** A lamp that goes on and off, so long each. */
const blink = (x: number, y: number, z: number, w: number, h: number, c: RGB, every: number, off = 0): Part => part([x, y, z], m => m.box(0, 0, 0, w, h, 0.012, c, 'glow'), (o, t) => { o.visible = (t + off) % every < every * 0.55 })
const vents = (m: Model, x: number, y: number, z: number, w: number, n = 4) => { for (let i = 0; i < n; i++) m.box(x, y + i * 0.06, z, w, 0.028, 0.008, RUBBER) }

/** An attendant's head, or what is left of one, that looks south. */
function head(m: Model, x: number, y: number, z: number, k: number, c: RGB, lights = false) {
  m.box(x - 0.17 * k, y, z - 0.14 * k, 0.34 * k, 0.3 * k, 0.28 * k, c); m.box(x - 0.14 * k, y + 0.1 * k, z + 0.14 * k, 0.28 * k, 0.12 * k, 0.012, INK); m.box(x - 0.08 * k, y + 0.03 * k, z + 0.14 * k, 0.16 * k, 0.03 * k, 0.012, STEEL); m.tube([x, y + 0.3 * k, z], [x, y + 0.42 * k, z], 0.018 * k, 0.018 * k, 5, STEEL); m.soft(x, y + 0.45 * k, z, 0.04 * k, 0.04 * k, 0.04 * k, NEON.cyan, mid, 0, undefined, 14, 1)
  for (const s of [-1, 1]) { m.tube([x + s * 0.17 * k, y + 0.15 * k, z], [x + s * 0.21 * k, y + 0.15 * k, z], 0.06 * k, 0.05 * k, 8, STEEL); if (lights) m.box(x + s * 0.07 * k - 0.025 * k, y + 0.13 * k, z + 0.14 * k + 0.012, 0.05 * k, 0.06 * k, 0.006, NEON.cyan, 'glow') }
}

// ---- Food

/** What may lie behind one of the little doors, by the middle of its foot. */
function dish(m: Model, n: number, x: number, y: number, z: number) {
  m.tube([x, y, z], [x, y + 0.02, z], 0.11, 0.13, 10, WHITE)
  if (n === 0) { m.soft(x, y + 0.08, z, 0.1, 0.07, 0.09, hex('#d8954a'), mid, 0, undefined, 14, 1); m.box(x - 0.05, y + 0.12, z - 0.01, 0.1, 0.025, 0.02, CREAM) }
  else if (n === 1) { m.tube([x, y + 0.02, z], [x, y + 0.13, z], 0.1, 0.075, 10, hex('#e85a8a')); m.soft(x, y + 0.15, z, 0.03, 0.03, 0.03, RUBY, mid, 0, undefined, 14, 1) }
  else if (n === 2) for (let i = 0; i < 3; i++) m.box(x - 0.11, y + 0.02 + i * 0.045, z - 0.06, 0.22, 0.045, 0.12, [CREAM, hex('#7ac04a'), hex('#e8d0a0')][i])
  else if (n === 3) { m.tube([x, y + 0.02, z], [x, y + 0.08, z], 0.13, 0.13, 10, hex('#c8843a')); m.tube([x, y + 0.08, z], [x, y + 0.1, z], 0.1, 0.1, 10, hex('#a8364a')) }
  else if (n === 4) { m.soft(x - 0.02, y + 0.07, z, 0.12, 0.045, 0.06, hex('#8ab0c8'), mid, 0, undefined, 14, 1); m.tri([x + 0.08, y + 0.07, z], [x + 0.16, y + 0.02, z], [x + 0.16, y + 0.13, z], hex('#6a90a8')) }
  else if (n === 5) { m.tube([x, y + 0.02, z], [x, y + 0.15, z], 0.06, 0.07, 8, BLUE); m.tube([x, y + 0.15, z], [x, y + 0.155, z], 0.055, 0.055, 8, hex('#7a4a2a')) }
  else upright(m, x, y + 0.02, z, some(mid, FRAMES), 0.6)
}

// ---- The mind of the shop

const reel = (x: number, y: number, z: number, k: number, way: number): Part => part([x, y, z], m => { m.tube([0, 0, 0], [0, 0, 0.05], k, k, 22, hex('#d8c8a0')); m.tube([0, 0, 0.05], [0, 0, 0.07], k * 0.92, k * 0.92, 22, hex('#5a4034')); m.tube([0, 0, 0.07], [0, 0, 0.09], k * 0.55, k * 0.55, 18, CHROME); for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU; disc(m, Math.cos(a) * k * 0.34, Math.sin(a) * k * 0.34, 0.094, k * 0.13, INK, undefined, 10) } disc(m, 0, 0, 0.096, k * 0.08, NEON.orange, undefined, 8) }, (o, t) => { const u = t % 6; o.rotation.z = way * (Math.floor(t / 6) * 5 + (u < 3.6 ? u * 1.4 : 5.04 - (u < 4.2 ? 0 : (u - 4.2) * 0.022))) })

const FURNITURE: Record<string, Odd> = {
  // Seven tiles of it along the wall: reels, lamps, and a face as wide as a door that watches whoever comes up the stairs.
  'vend mind': {
    still(m, of, r) {
      const C = hex('#4a6a78'), z = 0.24
      m.box(-3.42, 0, -0.4, 6.84, 0.14, 0.72, RUBBER); m.box(-3.4, 0.14, -0.4, 6.8, 2.2, 0.62, C); m.box(-3.46, 2.34, -0.42, 6.92, 0.1, 0.7, PALE)
      for (const x of [-2.55, 2.55]) { m.box(x - 0.8, 0.95, 0.2, 1.6, 1.3, 0.05, PALE); m.box(x - 0.74, 1.0, z, 1.48, 1.2, 0.012, NIGHT); m.box(x - 0.8, 0.22, 0.2, 1.6, 0.62, 0.05, lit(C, 1.2)); vents(m, x - 0.66, 0.32, 0.252, 0.5, 6); for (let i = 0; i < 12; i++) m.box(x + 0.02 + (i % 4) * 0.17, 0.34 + Math.floor(i / 4) * 0.15, 0.25, 0.1, 0.08, 0.02, r() < 0.4 ? some(r, [NEON.orange, NEON.lime, NEON.cyan]) : DARK, r() < 0.5 ? 'glow' : undefined); m.tube([x - 0.36, 1.62, z + 0.03], [x + 0.36, 1.2, z + 0.03], 0.012, 0.012, 4, hex('#8a6a50')) }
      m.box(-1.62, 0.84, 0.2, 3.24, 1.46, 0.09, PALE); m.box(-1.52, 0.94, 0.285, 3.04, 1.28, 0.012, GLASS); m.box(-0.52, 1.16, 0.3, 1.04, 0.07, 0.008, NEON.cyan, 'glow'); for (const s of [-1, 1]) m.box(s * 0.56 - 0.05, 1.22, 0.3, 0.1, 0.09, 0.008, NEON.cyan, 'glow')
      for (let y = 0.98; y < 2.2; y += 0.12) m.box(-1.52, y, 0.299, 3.04, 0.012, 0.002, lit(GLASS, 1.5))
      // A desk with keys that nobody has been asked to press, and the paper on which it has been working it out.
      m.box(-1.5, 0.56, 0.2, 3.0, 0.1, 0.3, of.dark); m.quad([-1.5, 0.66, 0.5], [1.5, 0.66, 0.5], [1.5, 0.8, 0.22], [-1.5, 0.8, 0.22], lit(DARK, 1.2)); for (let j = 0; j < 3; j++) for (let i = 0; i < 17; i++) if (Math.abs(i - 12) > 0) m.box(-1.36 + i * 0.16, 0.675 + j * 0.045, 0.42 - j * 0.085, 0.1, 0.03, 0.06, r() < 0.12 ? NEON.yellow : r() < 0.1 ? NEON.red : CREAM)
      m.box(0.9, 0.22, 0.2, 0.5, 0.2, 0.06, DARK); for (let i = 0; i < 7; i++) { const a = i * 0.9; m.quad([0.95, 0.3 - Math.min(0.28, i * 0.1), 0.27 + i * 0.05], [1.35, 0.3 - Math.min(0.28, i * 0.1), 0.27 + i * 0.05], [1.35 + Math.sin(a) * 0.03, 0.3 - Math.min(0.285, (i + 1) * 0.1), 0.32 + i * 0.05], [0.95 + Math.sin(a) * 0.03, 0.3 - Math.min(0.285, (i + 1) * 0.1), 0.32 + i * 0.05], i % 2 ? WHITE : CREAM) }
      m.box(-1.3, 2.44, -0.2, 2.6, 0.38, 0.2, DARK); m.box(-1.24, 2.48, 0.0, 2.48, 0.3, 0.014, INK)
      for (const s of [-1, 1]) { m.tube([s * 3.0, 2.4, -0.1], [s * 3.0, 2.8, -0.1], 0.09, 0.09, 8, STEEL); m.soft(s * 1.75, 2.52, 0, 0.1, 0.1, 0.1, NEON.orange, mid) }
    },
    parts: () => [
      reel(-2.9, 1.75, 0.255, 0.31, 1), reel(-2.2, 1.45, 0.255, 0.31, 1), reel(2.2, 1.75, 0.255, 0.31, -1), reel(2.9, 1.45, 0.255, 0.31, -1), eyes(0, 1.72, 0.302, 0.5, 0.26, 0.46, NEON.cyan, 0, 0.34),
      ...[0, 1, 2, 3].map(i => part([0, 2.52, 0.02], m => neon(m, 'THINKING' + '...'.slice(0, i), i * 0.055, 0, 0, 0.044, NEON.orange), (o, t) => { o.visible = Math.floor(t * 1.6) % 4 === i })),
      ...Array.from({ length: 8 }, (_, i) => blink((i < 4 ? -2.5 : 2.6) + (i % 4) * 0.17 - 0.03, 0.79, 0.25, 0.1, 0.04, [NEON.lime, NEON.orange, NEON.pink, NEON.cyan][(i * 3) % 4], 0.7 + i * 0.23, i)),
    ],
  },
  // Little doors with food behind them, five tiles of them. One opens now and then by itself.
  'vend automat': {
    still(m, _, r) {
      const TEAL = hex('#3f8f8c'), nx = 8, a = 4.5 / nx
      m.box(-2.46, 0, -0.4, 4.92, 0.12, 0.66, RUBBER); m.box(-2.44, 0.12, -0.4, 4.88, 2.26, 0.3, CREAM); m.box(-2.44, 0.12, -0.1, 4.88, 0.5, 0.3, TEAL); m.box(-2.48, 0.62, -0.12, 4.96, 0.07, 0.5, CHROME); for (const x of [-2.44, 2.3]) m.box(x, 0.69, -0.1, 0.14, 1.7, 0.24, CHROME); m.box(-2.3, 2.12, -0.1, 4.6, 0.28, 0.22, mix(TEAL, INK, 0.7)); m.box(-2.48, 2.38, -0.42, 4.96, 0.08, 0.6, CHROME)
      for (const [t, x] of [['HOT', -1.55], ['COLD', 0], ['OTHER', 1.55]] as [string, number][]) neon(m, t, x, 2.18, 0.126, 0.032, t === 'OTHER' ? NEON.pink : t === 'HOT' ? NEON.orange : NEON.cyan)
      for (let j = 0; j < 3; j++) { m.box(-2.3, 0.69 + j * 0.475, -0.1, 4.6, 0.035, 0.24, CHROME); for (let i = 0; i < nx; i++) { const x = -2.25 + (i + 0.5) * a, y = 0.73 + j * 0.475; m.box(x - a / 2 + 0.03, y, -0.09, a - 0.06, 0.42, 0.01, lit(WARM, i < 3 ? 1 : 0.9)); m.box(x + a / 2 - 0.03, y - 0.005, -0.1, 0.06, 0.44, 0.24, TIN); if (i === 4 && j === 1) continue; dish(m, Math.floor(r() * 6.4), x - 0.02, y, 0.0); m.box(x + a / 2 - 0.02, y + 0.17, 0.14, 0.04, 0.09, 0.02, GOLD); m.box(x - a / 2 + 0.03, y + 0.35, 0.125, a - 0.06, 0.05, 0.008, CHROME) } }
      for (let i = 0; i < 3; i++) { m.box(-1.75 + i * 1.6, 0.24, 0.2, 0.3, 0.26, 0.015, CHROME); m.box(-1.63 + i * 1.6, 0.36, 0.215, 0.05, 0.08, 0.006, INK) } for (const x of [-2.2, 0.75, 2.05]) { m.tube([x, 0.69, 0.22], [x, 0.84, 0.22], 0.05, 0.04, 7, x > 1 ? YELLOW : RUBY); m.tube([x, 0.84, 0.22], [x, 0.89, 0.22], 0.02, 0.01, 5, WHITE) }
      m.box(-0.72, 2.46, -0.2, 1.44, 0.46, 0.14, DARK); neon(m, 'EAT', 0, 2.52, -0.05, 0.065, NEON.red)
    },
    // It holds a bun out to whoever looks as if they had a coin.
    parts: () => [part([0.012, 1.24, 0.14], m => { m.box(0, 0, 0, 0.48, 0.4, 0.015, hex('#bfe0e4')); m.box(0.4, 0.15, 0.015, 0.04, 0.09, 0.02, GOLD) }, (o, t) => { const u = t % 8; o.rotation.y = -Math.max(0, Math.min(1, (u < 4 ? u - 1.5 : 6.8 - u) * 1.2)) * 1.9 }), part([0.26, 1.2, 0.0], m => dish(m, 0, 0, 0, 0), (o, t) => { const u = t % 8, k = Math.max(0, Math.min(1, (u < 4.4 ? u - 2.4 : 5.9 - u) * 1.4)); o.position.z += k * 0.26 })],
  },
  // A pot, and an arm out of the wall that stirs it and is not to be thanked.
  'vend cook': {
    still(m) {
      m.box(-0.9, 0, -0.4, 1.8, 0.72, 0.72, TIN); m.box(-0.94, 0.72, -0.42, 1.88, 0.06, 0.78, CHROME); m.box(-0.8, 0.12, 0.32, 0.8, 0.5, 0.015, NIGHT); m.box(-0.74, 0.2, 0.336, 0.68, 0.1, 0.006, NEON.orange, 'glow'); m.box(0.15, 0.12, 0.32, 0.6, 0.5, 0.015, lit(TIN, 0.85)); m.box(0.2, 0.52, 0.335, 0.5, 0.03, 0.03, CHROME)
      m.tube([-0.36, 0.78, 0], [-0.36, 1.14, 0], 0.3, 0.34, 16, STEEL); m.tube([-0.36, 1.13, 0], [-0.36, 1.145, 0], 0.31, 0.31, 16, hex('#d8843a')); for (const [x, z, c] of [[-0.5, 0.1, hex('#7ac04a')], [-0.24, 0.12, CREAM], [-0.38, -0.12, RUBY]] as [number, number, RGB][]) m.box(x, 1.14, z, 0.07, 0.03, 0.06, c)
      m.box(-0.9, 1.75, -0.4, 1.8, 0.62, 0.3, DARK); m.box(-0.84, 1.8, -0.1, 1.68, 0.5, 0.012, INK); neon(m, 'SOUP', -0.32, 2.02, -0.084, 0.042, NEON.orange); neon(m, 'OR ELSE', 0.18, 1.86, -0.084, 0.022, NEON.red); for (const s of [-1, 1]) m.box(s * 0.82 - 0.05, 0.78, -0.38, 0.1, 0.98, 0.1, STEEL)
      for (let i = 0; i < 4; i++) { m.tube([0.35, 0.78 + i * 0.07, 0], [0.35, 0.84 + i * 0.07, 0], 0.08, 0.14, 10, i % 2 ? WHITE : hex('#8ac8d0')) } m.tube([0.7, 0.78, 0.1], [0.7, 0.98, 0.1], 0.07, 0.07, 8, RUBY); for (let i = 0; i < 4; i++) m.tube([0.7, 0.9, 0.1], [0.66 + i * 0.03, 1.12, 0.06 + (i % 2) * 0.08], 0.01, 0.018, 4, CHROME)
    },
    parts: () => [part([-0.36, 1.72, -0.05], m => { m.tube([0, 0.05, 0], [0.16, -0.12, 0.05], 0.05, 0.045, 7, NEON.orange); m.soft(0.16, -0.12, 0.05, 0.065, 0.065, 0.065, STEEL, mid, 0, undefined, 14, 1); m.tube([0.16, -0.12, 0.05], [0.1, -0.4, 0.1], 0.04, 0.035, 7, NEON.orange); m.tube([0.1, -0.36, 0.1], [0.08, -0.62, 0.1], 0.02, 0.02, 5, hex('#b98a54')) }, (o, t) => { o.rotation.y = Math.sin(t * 1.7) * 0.9 + t * 1.7 }), ...puffs(3, [-0.36, 1.2, 0], 0.55, 0.09, WHITE, 3.4, 0.2)],
  },
  // A table with a bench on either side of it.
  'vend diner': {
    still(m, of, r) {
      m.tube([0, 0, 0], [0, 0.05, 0], 0.34, 0.3, 12, CHROME); m.tube([0, 0.05, 0], [0, 0.58, 0], 0.07, 0.07, 8, CHROME); m.box(-0.72, 0.58, -0.44, 1.44, 0.06, 0.88, CHROME); m.box(-0.7, 0.64, -0.42, 1.4, 0.014, 0.84, CREAM); m.box(-0.72, 0.59, 0.441, 1.44, 0.03, 0.012, of.cloth)
      for (const s of [-1, 1]) { const x = s * 1.18; m.box(x - 0.24, 0, -0.44, 0.48, 0.1, 0.88, RUBBER); m.box(x - 0.24, 0.1, -0.46, 0.48, 0.28, 0.92, RUBY); m.box(s > 0 ? x + 0.18 : x - 0.3, 0.1, -0.48, 0.12, 0.9, 0.96, lit(RUBY, 0.85)); m.box(s > 0 ? x + 0.16 : x - 0.32, 1.0, -0.5, 0.16, 0.06, 1.0, CHROME); for (let i = 0; i < 4; i++) m.box(s > 0 ? x + 0.172 : x - 0.182, 0.42, -0.4 + i * 0.22, 0.01, 0.52, 0.13, CREAM) }
      dish(m, 3, -0.4, 0.655, 0.14); dish(m, 5, -0.36, 0.655, -0.22); dish(m, 2, 0.42, 0.655, -0.1); for (let i = 0; i < 3; i++) card(m, 0.3 + i * 0.12, 0.656, 0.24, some(r, FRAMES)); m.tube([0, 0.65, -0.3], [0, 0.8, -0.3], 0.04, 0.03, 7, RUBY); m.box(0.08, 0.65, -0.36, 0.14, 0.14, 0.08, CHROME)
    },
  },
  // A round thing that sweeps, and who rides on it: three tiles by two, marked off with yellow.
  'vend sweeper': {
    still(m) {
      m.box(-1.4, 0.004, -0.9, 2.8, 0.012, 1.8, lit(DARK, 1.15)); m.box(-1.3, 0.01, -0.8, 2.6, 0.012, 1.6, hex('#4c5866')); for (let i = 0; i < 14; i++) for (const z of [-0.88, 0.8]) m.quad([-1.36 + i * 0.196, 0.024, z + 0.08], [-1.27 + i * 0.196, 0.024, z + 0.08], [-1.21 + i * 0.196, 0.024, z], [-1.3 + i * 0.196, 0.024, z], YELLOW); for (let i = 0; i < 9; i++) for (const x of [-1.38, 1.3]) m.quad([x, 0.024, -0.72 + i * 0.17], [x + 0.08, 0.024, -0.67 + i * 0.17], [x + 0.08, 0.024, -0.76 + i * 0.17], [x, 0.024, -0.81 + i * 0.17], YELLOW)
      // Where it goes home to, and its bowl, or hers.
      m.box(-0.3, 0, -0.86, 0.6, 0.3, 0.2, PALE); m.box(-0.22, 0.12, -0.66, 0.44, 0.06, 0.02, NEON.lime, 'glow'); m.tube([0.08, 0.022, 0.06], [0.08, 0.09, 0.06], 0.14, 0.17, 12, RUBY); m.tube([0.08, 0.085, 0.06], [0.08, 0.092, 0.06], 0.13, 0.13, 10, hex('#a8683a')); m.soft(-0.2, 0.06, 0.12, 0.05, 0.05, 0.05, NEON.pink, mid, 0, undefined, 14, 1)
    },
    parts: () => [part([0, 0.03, 0], m => { m.tube([0, 0, 0], [0, 0.1, 0], 0.33, 0.33, 20, DARK); m.tube([0, 0.1, 0], [0, 0.13, 0], 0.33, 0.29, 20, PALE); m.box(-0.05, 0.03, 0.31, 0.1, 0.04, 0.03, NEON.lime, 'glow'); cat(m, 0, 0.12, -0.02, 0.72, 2) }, (o, t) => { const a = t * 0.55, c = Math.cos(a), s = Math.sin(a), k = Math.min(1.12, 1 / Math.max(Math.abs(c), Math.abs(s))); o.position.x += c * k * 0.86; o.position.z += s * k * 0.44 + 0.04; o.rotation.y = Math.sin(a * 2) * 0.5; o.position.y += Math.abs(Math.sin(t * 19)) * 0.004 })],
  },
  // One tile: somebody behind glass who knows what is coming.
  'vend fortune': {
    still(m) {
      const C = hex('#5a3a8a')
      m.box(-0.42, 0, -0.38, 0.84, 0.82, 0.72, C); m.box(-0.46, 0, -0.4, 0.92, 0.1, 0.78, RUBBER); m.box(-0.46, 0.8, -0.4, 0.92, 0.05, 0.78, GOLD); for (const x of [-0.44, 0.38]) for (const z of [-0.38, 0.28]) m.box(x, 0.85, z, 0.06, 0.84, 0.06, GOLD); m.box(-0.4, 0.85, -0.37, 0.8, 0.84, 0.03, hex('#2c2048')); for (let i = 0; i < 9; i++) m.box(-0.34 + (i * 0.27) % 0.7, 1.1 + (i * 0.19) % 0.52, -0.335, 0.025, 0.025, 0.004, NEON.yellow, 'glow')
      m.box(-0.46, 1.69, -0.4, 0.92, 0.36, 0.78, C); m.box(-0.38, 1.73, 0.38, 0.76, 0.26, 0.012, INK); neon(m, 'FATE', 0, 1.77, 0.395, 0.04, NEON.yellow); m.box(-0.48, 2.05, -0.42, 0.96, 0.05, 0.82, GOLD)
      m.box(-0.2, 0.3, 0.34, 0.4, 0.26, 0.015, GOLD); m.box(-0.12, 0.42, 0.355, 0.24, 0.03, 0.006, INK); m.box(-0.07, 0.3, 0.35, 0.14, 0.13, 0.05, CREAM); m.soft(0, 0.98, -0.1, 0.22, 0.2, 0.14, hex('#3f8f8c'), mid); m.tube([0, 0.85, 0.12], [0, 0.88, 0.12], 0.1, 0.08, 10, GOLD); m.soft(0, 0.95, 0.12, 0.08, 0.08, 0.08, hex('#a8f0ff'), mid, 0, undefined, 14, 1)
    },
    parts: () => [part([0, 1.18, -0.1], m => { m.soft(0, 0.14, 0, 0.15, 0.17, 0.14, hex('#f4e8dc'), mid); for (const s of [-1, 1]) { m.box(s * 0.055 - 0.022, 0.14, 0.125, 0.044, 0.05, 0.02, INK); m.box(s * 0.09 - 0.025, 0.07, 0.115, 0.05, 0.03, 0.015, hex('#f0a0a0')) } m.box(-0.035, 0.05, 0.12, 0.07, 0.02, 0.02, RUBY); for (let i = 0; i < 7; i++) { const a = (i / 6) * Math.PI; m.tube([Math.cos(a) * 0.12, 0.17 + Math.sin(a) * 0.12, -0.02], [Math.cos(a) * 0.25, 0.17 + Math.sin(a) * 0.25, -0.02], 0.045, 0.004, 5, NEON.yellow) } }, (o, t) => { o.rotation.y = Math.sin(t * 0.7) * 0.7; o.rotation.z = Math.sin(t * 1.1) * 0.12 }),
      ...[-1, 1].map(s => part([s * 0.2, 0.98, 0.1], m => { m.tube([s * 0.02, 0.06, -0.14], [0, 0, 0], 0.035, 0.03, 6, hex('#3f8f8c')); m.soft(0, 0, 0.02, 0.04, 0.03, 0.045, hex('#f4e8dc'), mid, 0, undefined, 14, 1) }, (o, t) => { o.position.y += Math.sin(t * 1.6 + s) * 0.035; o.position.x -= s * (0.03 + Math.sin(t * 0.8) * 0.03) })), part([0, 0.86, 0.32], m => m.box(-0.38, 0, 0, 0.76, 0.82, 0.01, WHITE), () => {}, 0.12)],
  },
  // Two tiles: a curtain, a pair of feet, and a flash.
  'vend photo': {
    still(m, of) {
      const C = hex('#d8843a'); m.box(-0.92, 0, -0.4, 1.84, 0.08, 0.74, RUBBER); m.box(-0.9, 0.08, -0.4, 0.86, 1.92, 0.7, C); m.box(-0.04, 0.08, -0.4, 0.94, 1.92, 0.05, lit(C, 0.7)); m.box(0.84, 0.08, -0.36, 0.06, 1.92, 0.66, lit(C, 0.9)); m.box(-0.94, 2.0, -0.42, 1.88, 0.36, 0.78, lit(C, 0.85)); m.box(-0.8, 2.04, 0.36, 1.6, 0.26, 0.012, INK); neon(m, 'PHOTOS', 0, 2.08, 0.376, 0.038, NEON.cyan)
      m.tube([-0.04, 1.86, 0.24], [0.84, 1.86, 0.24], 0.016, 0.016, 5, CHROME); for (let i = 0; i < 8; i++) m.box(-0.02 + i * 0.105, 0.62, 0.2 + (i % 2) * 0.035, 0.105, 1.26, 0.03, lit(of.cloth, i % 2 ? 1 : 0.82)); m.tube([0.4, 0.08, 0], [0.4, 0.46, 0], 0.05, 0.05, 6, STEEL); m.tube([0.4, 0.46, 0], [0.4, 0.52, 0], 0.2, 0.2, 12, RUBY); for (const s of [-1, 1]) { m.box(0.4 + s * 0.1 - 0.05, 0.16, 0.12, 0.1, 0.36, 0.08, hex('#5a4a7a')); m.soft(0.4 + s * 0.1, 0.14, 0.2, 0.065, 0.055, 0.1, hex('#5a3a2a'), mid, 0, undefined, 14, 1) }
      // Four of one, as they came out.
      m.box(-0.78, 0.62, 0.3, 0.3, 1.2, 0.012, WHITE); for (let i = 0; i < 4; i++) { const y = 0.67 + i * 0.285, x = -0.63; m.box(x - 0.12, y, 0.313, 0.24, 0.25, 0.004, [hex('#9fd0ea'), hex('#f0c0a0'), hex('#c0e0a0'), hex('#c8b0e0')][i]); if (i === 0) { m.box(x - 0.05, y, 0.32, 0.1, 0.05, 0.004, hex('#8a5432')); continue } disc(m, x, y + 0.11, 0.32, 0.07, i === 2 ? hex('#7ac05a') : SKIN, undefined, 10); m.box(x - 0.08, y + 0.14, 0.323, 0.16, 0.05, 0.004, i === 2 ? hex('#4a8a3a') : hex('#6a4028')); for (const s of [-1, 1]) m.box(x + s * 0.03 - 0.008, y + 0.1, 0.326, 0.016, 0.022, 0.004, INK) }
      m.box(-0.38, 1.1, 0.3, 0.26, 0.3, 0.02, CHROME); m.box(-0.27, 1.16, 0.32, 0.04, 0.16, 0.006, INK); m.box(-0.38, 0.7, 0.3, 0.26, 0.2, 0.03, INK)
    },
    parts: () => [part([0.4, 1.0, 0.275], m => { m.box(-0.42, 0.89, -0.05, 0.84, 0.035, 0.1, WHITE, 'glow'); m.box(-0.42, -0.4, -0.03, 0.84, 0.03, 0.06, WHITE, 'glow'); m.box(-0.44, -0.4, -0.03, 0.03, 1.3, 0.06, WHITE, 'glow') }, (o, t) => { const u = t % 6.5; o.visible = u < 0.12 || (u > 0.45 && u < 0.57) || (u > 0.9 && u < 1.02) || (u > 1.35 && u < 1.47) })],
  },
  // Six little machines with a crank each, on a stand of two tiles.
  'vend capsules': {
    still(m, of, r) {
      m.box(-0.88, 0, -0.36, 1.76, 0.12, 0.6, RUBBER)
      for (let j = 0; j < 2; j++) for (let i = 0; i < 3; i++) {
        const x = -0.58 + i * 0.58, y = 0.12 + j * 0.92, z = -0.06, c = [RUBY, BLUE, YELLOW, hex('#7a4fa0'), hex('#4a9a52'), hex('#e0702a')][i + j * 3]
        m.box(x - 0.25, y, z - 0.24, 0.5, 0.4, 0.5, c); disc(m, x - 0.08, y + 0.24, z + 0.266, 0.08, CHROME, undefined, 10); m.box(x - 0.09, y + 0.22, z + 0.27, 0.02, 0.04, 0.05, INK); m.box(x - 0.14, y + 0.225, z + 0.29, 0.12, 0.03, 0.03, STEEL); m.box(x + 0.06, y + 0.06, z + 0.262, 0.14, 0.12, 0.01, INK); m.box(x - 0.21, y + 0.06, z + 0.262, 0.2, 0.09, 0.006, CREAM)
        m.box(x - 0.23, y + 0.4, z - 0.22, 0.46, 0.4, 0.02, lit(c, 0.55)); for (const s of [-1, 1]) for (const d of [-0.22, 0.22]) m.box(x + s * 0.23 - 0.012, y + 0.4, z + d - 0.012, 0.024, 0.42, 0.024, CHROME); for (let n = 0; n < 11; n++) { const X = x - 0.15 + (n % 4) * 0.1 + (n > 7 ? 0.05 : 0), Y = y + 0.45 + Math.floor(n / 4) * 0.085, Z = z + 0.12 - r() * 0.1, q = some(r, PACKS); m.soft(X, Y, Z, 0.052, 0.052, 0.052, q, mid, 0, undefined, 14, 1) } m.box(x - 0.26, y + 0.82, z - 0.25, 0.52, 0.06, 0.52, lit(c, 0.85))
      }
      m.box(-0.7, 1.98, -0.3, 1.4, 0.3, 0.12, of.dark); neon(m, 'SURPRISE', 0, 2.03, -0.17, 0.032, NEON.pink)
    },
  },
  // A table with the machine itself on the other side of it: three tiles by two. It lays its card, and takes it back.
  'vend rival': {
    still(m, of, r) {
      m.box(-0.72, 0, -0.4, 1.44, 0.08, 0.8, RUBBER); m.box(-0.5, 0.08, -0.3, 1.0, 0.5, 0.6, STEEL); m.box(-0.86, 0.58, -0.54, 1.72, 0.08, 1.08, PALE); m.box(-0.8, 0.66, -0.48, 1.6, 0.012, 0.96, lit(of.cloth, 0.6)); m.box(-0.86, 0.6, 0.541, 1.72, 0.03, 0.012, NEON.cyan, 'glow')
      for (let i = 0; i < 4; i++) card(m, 0.6, 0.676, -0.33 + i * 0.2, FRAMES[1], i % 2 === 1); for (let i = 0; i < 3; i++) card(m, 0.32, 0.676, -0.2 + i * 0.22, some(r, FRAMES)); for (let i = 0; i < 2; i++) card(m, -0.55, 0.676, -0.1 + i * 0.2, FRAMES[4]); m.box(-0.66, 0.676, 0.3, 0.14, 0.02, 0.19, hex('#5a3424'))
      m.tube([-1.24, 0, 0], [-1.24, 0.32, 0], 0.07, 0.07, 6, STEEL); m.tube([-1.24, 0.32, 0], [-1.24, 0.4, 0], 0.24, 0.24, 12, RUBY)
      // It is only there from the waist up.
      m.tube([1.12, 0, -0.05], [1.12, 0.5, -0.05], 0.3, 0.24, 12, DARK); m.tube([1.12, 0.5, -0.05], [1.12, 1.0, -0.05], 0.2, 0.28, 12, CHROME); m.box(0.98, 0.72, 0.18, 0.28, 0.16, 0.03, NEON.lime, 'glow'); m.box(-0.62, 1.66, -0.5, 1.24, 0.4, 0.06, DARK); for (const s of [-1, 1]) m.box(s * 0.56 - 0.02, 0.6, -0.5, 0.04, 1.08, 0.04, STEEL); neon(m, 'YOU 0', -0.26, 1.84, -0.43, 0.022, NEON.orange); neon(m, 'ME 4,112', -0.13, 1.7, -0.43, 0.022, NEON.cyan)
    },
    parts: () => [
      part([1.12, 1.04, -0.05], m => { head(m, 0, 0.04, 0, 1.15, CHROME); m.tube([0, -0.05, 0], [0, 0.06, 0], 0.07, 0.07, 8, STEEL) }, (o, t) => { const u = t % 7; o.rotation.y = -0.5 + (u > 5 && u < 6.4 ? Math.sin((u - 5) * 9) * 0.25 : Math.sin(t * 0.6) * 0.2); o.rotation.z = Math.sin(t * 0.9) * 0.05 }),
      eyes(1.03, 1.27, 0.12, 0.07, 0.055, 0.07, NEON.cyan, 1.3),
      part([1.0, 0.92, 0.12], m => { m.tube([0, 0, 0], [-0.3, 0.14, 0.02], 0.05, 0.045, 7, CHROME); m.soft(-0.3, 0.14, 0.02, 0.06, 0.06, 0.06, STEEL, mid, 0, undefined, 14, 1); m.tube([-0.3, 0.14, 0.02], [-0.62, -0.08, 0.04], 0.04, 0.035, 7, CHROME); m.box(-0.72, -0.12, -0.03, 0.12, 0.03, 0.14, DARK); card(m, -0.74, -0.13, 0.04, FRAMES[1], true, 1.2) }, (o, t) => { const u = t % 7, k = u < 1.6 ? Math.sin((u / 1.6) * Math.PI) : u > 3 && u < 4.6 ? Math.sin(((u - 3) / 1.6) * Math.PI) : 0; o.rotation.z = -0.3 + k * 0.24; o.rotation.y = -k * 0.35 + 0.1 }),
    ],
  },
  // The attendants of before, three tiles of them, behind glass.
  'vend retired': {
    still(m, of) {
      m.box(-1.42, 0, -0.4, 2.84, 0.3, 0.74, DARK); m.box(-1.46, 0.3, -0.42, 2.92, 0.06, 0.8, CHROME)
      for (let i = 0; i < 3; i++) { const x = -0.94 + i * 0.94; m.box(x - 0.43, 0.36, -0.4, 0.86, 1.64, 0.04, mix(of.cloth, INK, 0.55)); m.box(x - 0.4, 1.94, -0.36, 0.8, 0.03, 0.5, hex('#e8fbff'), 'glow'); m.box(x - 0.2, 0.1, 0.341, 0.4, 0.13, 0.012, GOLD); neon(m, ['ONE', 'TWO', 'TWO?'][i], x, 0.125, 0.356, 0.018, INK, false) } for (const x of [-1.44, -0.49, 0.45, 1.39]) for (const z of [-0.38, 0.3]) m.box(x, 0.36, z, 0.05, 1.66, 0.05, CHROME); m.box(-1.46, 1.98, -0.42, 2.92, 0.1, 0.8, PALE)
      // The first was a bucket. The second was tall. The third was to have been a kettle.
      m.tube([-0.94, 0.5, 0], [-0.94, 0.95, 0], 0.18, 0.25, 12, hex('#a88a5a')); for (const s of [-1, 1]) m.tube([-0.94 + s * 0.2, 0.45, 0], [-0.94 + s * 0.26, 0.45, 0], 0.09, 0.09, 10, RUBBER); m.box(-1.0, 0.95, -0.02, 0.12, 0.12, 0.04, STEEL); m.box(-1.04, 1.07, -0.08, 0.2, 0.14, 0.16, hex('#c8a86a')); m.tube([-0.72, 0.8, 0.05], [-0.58, 1.05, 0.12], 0.03, 0.02, 5, STEEL)
      for (const s of [-1, 1]) { m.tube([s * 0.09, 0.36, 0], [s * 0.09, 0.85, 0], 0.045, 0.045, 7, STEEL); m.box(s * 0.09 - 0.07, 0.36, -0.06, 0.14, 0.06, 0.22, DARK); m.tube([s * 0.2, 1.3, 0], [s * 0.26, 0.85, 0.05], 0.035, 0.03, 6, STEEL) } m.box(-0.18, 0.85, -0.1, 0.36, 0.5, 0.22, hex('#8ab0b8')); m.box(-0.1, 1.05, 0.12, 0.2, 0.16, 0.01, INK); head(m, 0, 1.4, 0, 0.85, hex('#9fc4cc'))
      m.soft(0.94, 0.68, 0, 0.26, 0.28, 0.24, hex('#c86a4a'), mid); m.tube([1.12, 0.7, 0.05], [1.3, 0.92, 0.1], 0.05, 0.035, 7, hex('#c86a4a')); m.tube([0.94, 0.94, 0], [0.94, 1.0, 0], 0.14, 0.12, 12, STEEL); m.box(0.8, 1.0, -0.12, 0.28, 0.22, 0.24, hex('#d88a6a')); m.soft(0.94, 1.26, 0, 0.04, 0.04, 0.04, GOLD, mid, 0, undefined, 14, 1); for (const x of [0.78, 0.94, 1.1]) m.tube([x, 0.36, 0.05], [x, 0.48, 0.03], 0.04, 0.03, 5, DARK)
    },
    // They are switched off, all but for one, which isn't mentioned.
    parts: () => [part([0.94, 1.12, 0.125], m => { for (const s of [-1, 1]) m.box(s * 0.06 - 0.022, -0.025, 0, 0.044, 0.05, 0.01, NEON.orange, 'glow') }, (o, t) => { const u = t % 9; o.visible = u > 5; o.position.x += u > 7 ? 0.03 : -0.03; o.scale.set(1, u > 6.4 && u < 6.55 ? 0.1 : 1, 1) }), part([0, 0.36, 0.33], m => m.box(-1.4, 0, 0, 2.8, 1.62, 0.01, WHITE), () => {}, 0.1)],
  },
  // A red button on a post, under a lid that doesn't lock.
  'vend button': {
    still(m) {
      m.box(-0.34, 0, -0.34, 0.68, 0.08, 0.68, YELLOW); for (let i = 0; i < 4; i++) m.box(-0.3 + i * 0.17, 0.081, -0.34, 0.08, 0.004, 0.68, INK); m.box(-0.22, 0.08, -0.22, 0.44, 0.76, 0.44, STEEL); m.box(-0.28, 0.84, -0.28, 0.56, 0.06, 0.56, YELLOW); m.box(-0.18, 0.4, 0.221, 0.36, 0.24, 0.012, INK); neon(m, 'NO', 0, 0.44, 0.238, 0.032, NEON.red)
      m.quad([-0.26, 0.9, -0.24], [0.26, 0.9, -0.24], [0.26, 1.36, -0.36], [-0.26, 1.36, -0.36], hex('#a8c8d0')); m.quad([0.26, 0.9, -0.25], [-0.26, 0.9, -0.25], [-0.26, 1.36, -0.37], [0.26, 1.36, -0.37], hex('#a8c8d0')); m.tube([0, 0.9, 0], [0, 0.93, 0], 0.2, 0.18, 14, DARK)
    },
    parts: () => [part([0, 0.93, 0], m => { m.tube([0, 0, 0], [0, 0.09, 0], 0.15, 0.15, 14, NEON.red); m.tube([0, 0.09, 0], [0, 0.12, 0], 0.15, 0.1, 14, hex('#ff7a6a'), 'glow') }, (o, t) => { const k = 1 + Math.max(0, Math.sin(t * 2.4)) * 0.07; o.scale.set(k, 1, k) })],
  },
  // What the tickets are for: five tiles of shelves. The best has been up there since the shop was built.
  'vend prizes': {
    still(m, _, r) {
      const C = hex('#5a3a7a')
      m.box(-2.44, 0, -0.4, 4.88, 2.2, 0.06, C); m.box(-2.44, 0, -0.36, 4.88, 0.3, 0.44, lit(C, 0.7)); for (const x of [-2.44, -0.03, 2.36]) m.box(x, 0, -0.36, 0.08, 2.2, 0.44, lit(C, 1.25)); for (const y of [0.3, 0.92, 1.54]) { m.box(-2.4, y, -0.36, 4.8, 0.045, 0.44, CHROME); m.box(-2.4, y - 0.02, 0.08, 4.8, 0.02, 0.01, NEON.pink, 'glow') } m.box(-2.5, 2.2, -0.42, 5, 0.1, 0.56, CHROME)
      m.box(-1.1, 2.3, -0.3, 2.2, 0.42, 0.14, DARK); neon(m, 'PRIZES', 0, 2.36, -0.15, 0.054, NEON.yellow)
      const beast = (x: number, y: number, k: number, c: RGB) => { m.soft(x, y + 0.17 * k, -0.12, 0.17 * k, 0.17 * k, 0.14 * k, c, mid, 0, undefined, 14, 1); m.soft(x, y + 0.42 * k, -0.08, 0.14 * k, 0.13 * k, 0.12 * k, lit(c, 1.12), mid); for (const s of [-1, 1]) { m.soft(x + s * 0.11 * k, y + 0.54 * k, -0.1, 0.05 * k, 0.07 * k, 0.03 * k, c, mid, 0, undefined, 14, 1); m.box(x + s * 0.05 * k - 0.014, y + 0.43 * k, 0.035 * k - 0.0, 0.028, 0.035, 0.012, INK); m.soft(x + s * 0.12 * k, y + 0.04 * k, 0.0, 0.06 * k, 0.04 * k, 0.08 * k, c, mid, 0, undefined, 14, 1) } }
      // Above, the big ones; then combs and lamps; and at the bottom what a child can reach.
      beast(-2.0, 1.585, 1.05, hex('#7ac05a')); beast(-1.45, 1.585, 0.9, hex('#e8703a')); beast(1.95, 1.585, 1.05, hex('#c87ad8')); m.box(-1.0, 1.585, -0.2, 0.72, 0.5, 0.05, GOLD); m.box(-0.94, 1.645, -0.145, 0.6, 0.38, 0.012, hex('#3f86c8')); m.box(-0.94, 1.645, -0.13, 0.6, 0.14, 0.006, hex('#4a9a52')); for (let i = 0; i < 9; i++) m.box(0.3 + i * 0.09, 1.6, -0.1, 0.035, 0.3, 0.05, RUBY); m.box(0.28, 1.88, -0.12, 0.8, 0.12, 0.09, RUBY); m.box(1.35, 1.585, -0.24, 0.16, 0.36, 0.16, hex('#b98a54')); m.soft(1.43, 2.02, -0.16, 0.12, 0.1, 0.12, NEON.yellow, mid)
      for (let i = 0; i < 4; i++) { const x = -2.1 + i * 0.5, c = PACKS[i]; m.tube([x, 0.965, -0.1], [x, 1.02, -0.1], 0.1, 0.08, 9, c); m.tube([x, 1.02, -0.1], [x, 1.2, -0.1], 0.02, 0.02, 5, CHROME); m.tube([x, 1.18, -0.1], [x, 1.38, -0.1], 0.14, 0.07, 9, lit(c, 1.2)) } for (let i = 0; i < 5; i++) { const x = 0.3 + i * 0.44; m.box(x - 0.13, 0.965, -0.16, 0.26, 0.34, 0.14, PACKS[(i + 2) % 7]); m.box(x - 0.09, 1.05, -0.018, 0.18, 0.16, 0.004, CREAM) }
      for (let i = 0; i < 6; i++) { const x = -2.12 + i * 0.36; m.box(x - 0.14, 0.345, -0.3, 0.28, 0.2, 0.34, hex('#a8c8d0')); for (let j = 0; j < 5; j++) m.box(x - 0.11 + j * 0.045, 0.545, -0.2 + (j % 3) * 0.08, 0.04, 0.03, 0.05, some(r, PACKS)) } for (let i = 0; i < 9; i++) { const x = 0.25 + i * 0.23; m.soft(x, 0.43, -0.05, 0.075, 0.075, 0.075, some(r, PACKS), mid, 0, undefined, 14, 1) }
      for (const [x, y] of [[-1.85, 0.93], [-0.7, 0.93], [0.7, 0.93], [1.7, 0.93], [-0.64, 1.55], [0.7, 1.55], [-1.6, 0.31], [1.2, 0.31]]) price(m, x, y, 0.085)
    },
  },
  // Three tiles of glass with a mouth at one end of it, that eats tickets; and a bell.
  'vend till': {
    still(m, _, r) {
      const C = hex('#5a3a7a'); m.box(-1.36, 0, -0.32, 2.72, 0.1, 0.64, RUBBER); m.box(-1.34, 0.1, -0.3, 2.68, 0.34, 0.6, C); m.box(-1.34, 0.44, -0.3, 2.68, 0.02, 0.6, CREAM); for (const x of [-1.34, 0.42, 1.3]) for (const z of [-0.3, 0.26]) m.box(x, 0.44, z, 0.04, 0.4, 0.04, CHROME); m.box(-1.38, 0.84, -0.34, 2.76, 0.05, 0.68, CHROME); m.box(-1.3, 0.889, -0.28, 1.68, 0.006, 0.56, hex('#a8c8d0')); m.box(-1.2, 0.2, 0.301, 1.5, 0.05, 0.01, NEON.pink, 'glow')
      for (let i = 0; i < 12; i++) { const x = -1.2 + (i % 6) * 0.27, z = -0.1 + Math.floor(i / 6) * 0.22; if (i % 3 === 0) m.soft(x, 0.51, z, 0.05, 0.05, 0.05, some(r, PACKS), mid, 0, undefined, 14, 1); else if (i % 3 === 1) card(m, x, 0.462, z, some(r, FRAMES)); else m.box(x - 0.05, 0.46, z - 0.04, 0.1, 0.08, 0.08, some(r, PACKS)) }
      // What eats them.
      m.box(0.5, 0.44, -0.26, 0.76, 0.4, 0.54, YELLOW); m.box(0.5, 0.89, -0.26, 0.76, 0.42, 0.5, YELLOW); m.box(0.6, 0.94, 0.24, 0.56, 0.09, 0.012, INK); for (let i = 0; i < 5; i++) m.tri([0.64 + i * 0.1, 1.03, 0.256], [0.74 + i * 0.1, 1.03, 0.256], [0.69 + i * 0.1, 0.98, 0.256], WHITE); for (let i = 0; i < 6; i++) m.box(0.72 + Math.sin(i) * 0.03, 0.86 - i * 0.07, 0.345 + (i % 2) * 0.012, 0.2, 0.066, 0.006, i % 2 ? hex('#ffb0a0') : hex('#f08a8a')); m.box(0.72, 0.93, 0.25, 0.2, 0.012, 0.1, hex('#f08a8a'))
      m.tube([-0.05, 0.89, 0.1], [-0.05, 0.91, 0.1], 0.11, 0.11, 12, DARK); m.soft(-0.05, 0.91, 0.1, 0.09, 0.07, 0.09, GOLD, mid); m.box(-0.065, 0.97, 0.085, 0.03, 0.03, 0.03, CHROME)
    },
    parts: () => [eyes(0.88, 1.17, 0.245, 0.12, 0.1, 0.12, WHITE, 2.2), part([0.88, 1.16, 0.262], m => { for (const s of [-1, 1]) m.box(s * 0.12 - 0.025, -0.03, 0, 0.05, 0.06, 0.006, INK) }, (o, t) => { o.position.x += Math.sin(t * 0.7) * 0.022; o.position.y += Math.cos(t * 0.5) * 0.02 })],
  },
  // Beds in the wall, two and two, for whoever has missed the last cart: four tiles.
  'vend beds': {
    still(m, of) {
      m.box(-1.94, 0, -0.4, 3.88, 2.46, 0.66, PALE); m.box(-1.98, 0, -0.42, 3.96, 0.1, 0.74, RUBBER); m.box(-2.0, 2.46, -0.42, 4.0, 0.08, 0.76, STEEL)
      for (let j = 0; j < 2; j++) for (const s of [-1, 1]) {
        const x = s * 1.08, y = 0.2 + j * 1.14, open = (s < 0) !== (j === 1); m.box(x - 0.78, y, 0.255, 1.56, 0.98, 0.03, lit(of.cloth, 0.9)); for (const [a, b, c, d] of [[-0.68, 0.08, 1.36, 0.82], [-0.6, 0.04, 1.2, 0.9]]) m.box(x + a, y + b, 0.28, c, d, 0.012, j ? hex('#2a2438') : hex('#322a40'))
        if (open) { m.box(x - 0.6, y + 0.1, 0.293, 1.2, 0.74, 0.004, WARM); m.box(x - 0.6, y + 0.1, 0.298, 1.2, 0.2, 0.12, WHITE); m.soft(x + 0.05, y + 0.34, 0.33, 0.5, 0.13, 0.12, j ? hex('#c8703a') : hex('#4a7ac0'), mid); m.soft(x - 0.46, y + 0.36, 0.34, 0.14, 0.09, 0.09, WHITE, mid) } else { for (let i = 0; i < 9; i++) m.box(x - 0.6 + i * 0.135, y + 0.08, 0.292 + (i % 2) * 0.02, 0.135, 0.82, 0.012, lit(hex('#c85a4a'), i % 2 ? 1 : 0.84)); m.box(x + 0.64, y + 0.72, 0.29, 0.08, 0.08, 0.01, NEON.red, 'glow') }
        m.box(x - 0.3, y - 0.085, 0.262, 0.6, 0.07, 0.012, CREAM)
      }
      // Somebody's feet, in socks that aren't a pair; and the ladder.
      for (const [s, c] of [[-1, RUBY], [1, hex('#4a9a52')]] as [number, RGB][]) { m.soft(-0.5 + s * 0.09, 0.66, 0.42, 0.055, 0.1, 0.06, c, mid); m.box(-0.5 + s * 0.09 - 0.04, 0.6, 0.47, 0.08, 0.03, 0.012, CREAM) } m.soft(0.6, 1.76, 0.4, 0.13, 0.11, 0.1, SKIN, mid); m.soft(0.6, 1.82, 0.38, 0.14, 0.09, 0.1, hex('#6a4028'), mid)
      for (const x of [-0.17, 0.13]) m.box(x, 0.1, 0.3, 0.04, 2.2, 0.05, STEEL); for (let i = 0; i < 7; i++) m.box(-0.17, 0.3 + i * 0.29, 0.31, 0.34, 0.035, 0.05, CHROME)
    },
    parts: () => Array.from({ length: 3 }, (_, i) => part([0.62, 1.95, 0.46], m => dots(m, ['zzz', '.z.', 'zzz'], { z: hex('#cfe8ff') }, 0.03), (o, t) => { const u = (t / 3.6 + i / 3) % 1; o.position.x += 0.1 + u * 0.34; o.position.y += u * 0.5; o.scale.setScalar(0.4 + u * 1.0); o.visible = u < 0.94 })),
  },
  // A wall of tools and of parts that there was no more place for: four tiles.
  'vend parts': {
    still(m, of, r) {
      m.box(-1.92, 0, -0.4, 3.84, 0.7, 0.62, of.dark); m.box(-1.96, 0.7, -0.42, 3.92, 0.07, 0.72, hex('#b98a54')); for (let i = 0; i < 12; i++) { const x = -1.82 + (i % 6) * 0.62, y = 0.12 + Math.floor(i / 6) * 0.29; m.box(x, y, 0.22, 0.54, 0.24, 0.02, lit(STEEL, 0.9 + r() * 0.15)); m.box(x + 0.17, y + 0.1, 0.24, 0.2, 0.035, 0.03, i % 5 === 2 ? RUBY : CHROME) }
      m.box(-1.9, 0.98, -0.4, 3.8, 1.3, 0.05, hex('#c8a878')); m.box(-1.94, 2.28, -0.42, 3.88, 0.07, 0.12, STEEL); const z = -0.34; for (let j = 0; j < 8; j++) for (let i = 0; i < 24; i++) if ((i + j) % 2) m.box(-1.83 + i * 0.158, 1.06 + j * 0.15, -0.352, 0.02, 0.02, 0.004, hex('#8a6a48'))
      // Spanners by size, arms by pairs, and heads.
      for (let i = 0; i < 6; i++) { const x = -1.72 + i * 0.17, h = 0.5 - i * 0.055; m.tube([x, 2.0 - h, z + 0.02], [x, 2.0, z + 0.02], 0.022, 0.022, 5, CHROME); m.tube([x, 2.0, z], [x, 2.0, z + 0.05], 0.055, 0.055, 7, CHROME) } for (const [x, c] of [[-0.55, NEON.orange], [-0.32, NEON.orange], [-0.09, hex('#8ab0b8')]] as [number, RGB][]) { m.tube([x, 2.12, z + 0.06], [x, 1.8, z + 0.08], 0.045, 0.04, 7, c); m.soft(x, 1.78, z + 0.08, 0.055, 0.055, 0.055, STEEL, mid, 0, undefined, 14, 1); m.tube([x, 1.76, z + 0.08], [x + 0.04, 1.42, z + 0.1], 0.04, 0.035, 7, c); m.box(x, 1.32, z + 0.04, 0.09, 0.1, 0.08, DARK) }
      m.box(0.2, 1.38, -0.36, 1.6, 0.05, 0.36, hex('#b98a54')); for (let i = 0; i < 4; i++) head(m, 0.4 + i * 0.4, 1.43, -0.18, 0.85, [CHROME, hex('#c8a86a'), hex('#9fc4cc'), hex('#d88a6a')][i], i === 3); m.box(0.2, 1.94, z, 0.72, 0.28, 0.02, YELLOW); neon(m, 'SPARE', 0.56, 1.99, z + 0.024, 0.032, INK, false); for (let i = 0; i < 3; i++) m.tube([1.15 + i * 0.25, 2.06, z], [1.15 + i * 0.25, 2.06, z + 0.05], 0.1 - i * 0.015, 0.1 - i * 0.015, 9, GOLD)
      m.box(-1.6, 0.77, -0.05, 0.4, 0.24, 0.26, RUBY); m.box(-1.5, 1.01, 0.06, 0.2, 0.05, 0.04, DARK); for (let i = 0; i < 10; i++) m.tube([-0.9 + r() * 0.8, 0.77, -0.15 + r() * 0.35], [-0.9 + r() * 0.8, 0.8, -0.15 + r() * 0.35], 0.02, 0.02, 5, some(r, [CHROME, GOLD, STEEL])); m.tube([0.4, 0.77, 0.05], [0.4, 0.95, 0.05], 0.06, 0.07, 8, BLUE); m.box(0.9, 0.77, -0.12, 0.5, 0.03, 0.34, WHITE); for (let i = 0; i < 3; i++) m.box(0.96, 0.802, -0.06 + i * 0.09, 0.32 - i * 0.06, 0.003, 0.02, BLUE)
    },
  },
  // One of them on the table, with his chest open: three tiles by two. He is awake.
  'vend patient': {
    still(m, of) {
      for (const x of [-1.2, 1.1]) for (const z of [-0.5, 0.4]) m.box(x, 0, z, 0.1, 0.5, 0.1, STEEL); m.box(-1.3, 0.5, -0.58, 2.6, 0.08, 1.16, CHROME); m.box(-1.24, 0.58, -0.5, 2.48, 0.05, 1.0, lit(of.cloth, 1.2)); m.box(-1.1, 0.2, -0.42, 2.2, 0.04, 0.84, STEEL); m.box(-0.8, 0.24, -0.2, 0.5, 0.22, 0.4, YELLOW); m.box(0.2, 0.24, -0.2, 0.36, 0.16, 0.36, RUBY)
      // He lies with his head to the west, on a pillow.
      m.box(-1.16, 0.63, -0.26, 0.4, 0.1, 0.52, WHITE); m.box(-0.6, 0.64, -0.26, 0.78, 0.34, 0.52, CHROME); m.box(-0.46, 0.97, -0.16, 0.48, 0.02, 0.32, INK); for (let i = 0; i < 6; i++) m.tube([-0.4 + i * 0.07, 0.98, -0.1 + (i % 3) * 0.08], [-0.36 + i * 0.08, 1.1 + (i % 2) * 0.06, -0.02 + (i % 3) * 0.05], 0.014, 0.014, 4, [NEON.red, BLUE, YELLOW][i % 3]); m.quad([-0.46, 0.98, -0.18], [0.02, 0.98, -0.18], [0.02, 1.32, -0.28], [-0.46, 1.32, -0.28], PALE)
      for (const s of [-1, 1]) { m.tube([0.2, 0.76, s * 0.14], [0.62, 0.8, s * 0.15], 0.07, 0.065, 8, STEEL); m.soft(0.62, 0.8, s * 0.15, 0.08, 0.08, 0.08, NEON.orange, mid, 0, undefined, 14, 1); m.tube([0.62, 0.8, s * 0.15], [1.02, 0.74, s * 0.15], 0.065, 0.055, 8, STEEL); m.box(1.0, 0.64, s * 0.15 - 0.08, 0.12, 0.24, 0.16, DARK) } m.tube([-0.5, 0.86, 0.3], [-0.1, 0.72, 0.4], 0.045, 0.04, 7, STEEL)
      m.tube([-1.24, 0.5, -0.5], [-1.24, 1.6, -0.5], 0.03, 0.03, 6, DARK); m.tube([-1.24, 1.6, -0.5], [-0.4, 1.72, -0.2], 0.025, 0.025, 6, DARK); m.tube([-0.4, 1.74, -0.2], [-0.36, 1.62, -0.16], 0.06, 0.2, 14, YELLOW); m.tube([-0.36, 1.62, -0.16], [-0.357, 1.61, -0.157], 0.17, 0.17, 14, hex('#fff6d8'), 'glow')
    },
    parts: () => [
      part([-0.92, 0.74, 0], m => { head(m, 0, 0, 0, 1.15, CHROME) }, (o, t) => { o.rotation.z = 0.25 + Math.sin(t * 0.8) * 0.12; o.rotation.y = Math.sin(t * 0.5) * 0.35 }),
      // He waves; and something in him gives off sparks each time.
      part([-0.5, 0.92, 0.34], m => { m.tube([0, 0, 0], [0.02, 0.34, 0.04], 0.045, 0.04, 7, STEEL); m.box(-0.06, 0.34, 0.0, 0.16, 0.12, 0.08, DARK); for (let i = 0; i < 3; i++) m.box(-0.055 + i * 0.055, 0.46, 0.02, 0.035, 0.09, 0.04, DARK) }, (o, t) => { o.rotation.z = (t % 6 < 2.4 ? Math.sin(t * 7) * 0.45 : 0) - 0.1 }),
      ...Array.from({ length: 5 }, (_, i) => part([-0.2, 1.12, 0], m => m.box(-0.02, -0.02, -0.02, 0.04, 0.04, 0.04, i % 2 ? NEON.yellow : WHITE, 'glow'), (o, t) => { const u = (t % 6) / 0.7 - i * 0.12, a = i * 1.9; o.visible = u > 0 && u < 1; o.position.x += Math.cos(a) * u * 0.4; o.position.y += u * 0.7 - u * u * 0.8; o.position.z += Math.sin(a) * u * 0.25 })),
    ],
  },
  // Now serving: a number on the wall, a roll of tickets, and a bell that has never rung. Three tiles.
  'vend number': {
    still(m, of) {
      m.box(-1.36, 1.2, -0.4, 2.72, 1.2, 0.14, DARK); m.box(-1.42, 1.14, -0.4, 2.84, 0.06, 0.2, CHROME); m.box(-1.42, 2.4, -0.4, 2.84, 0.06, 0.2, CHROME); m.box(-1.28, 1.26, -0.26, 2.56, 1.08, 0.014, INK); neon(m, 'NOW SERVING', 0, 2.06, -0.24, 0.04, NEON.yellow); neon(m, 'YOU ARE 9,204', 0, 1.32, -0.24, 0.026, NEON.pink)
      m.box(-1.2, 0, -0.38, 0.5, 0.95, 0.42, of.cloth); m.box(-1.24, 0.95, -0.4, 0.58, 0.07, 0.5, CHROME); m.box(-1.08, 0.62, 0.04, 0.26, 0.05, 0.02, INK); m.box(-1.02, 0.36, 0.05, 0.14, 0.28, 0.012, CREAM); for (let i = 0; i < 16; i++) m.quad([-1.02 + (i % 2) * 0.02, 0.3 - Math.min(0.28, i * 0.06), 0.07 + i * 0.012], [-0.88 + (i % 2) * 0.02, 0.3 - Math.min(0.28, i * 0.06), 0.07 + i * 0.012], [-0.88, 0.37 - Math.min(0.28, i * 0.06), 0.06 + i * 0.012], [-1.02, 0.37 - Math.min(0.28, i * 0.06), 0.06 + i * 0.012], i % 2 ? CREAM : lit(CREAM, 0.88))
      // Somebody has grown a plant in the meantime, and it a flower.
      m.tube([0.9, 0, -0.1], [0.9, 0.36, -0.1], 0.18, 0.24, 10, hex('#b8683a')); for (let i = 0; i < 7; i++) { const a = i * 0.9; m.tube([0.9, 0.34, -0.1], [0.9 + Math.cos(a) * 0.28, 0.72 + (i % 3) * 0.12, -0.1 + Math.sin(a) * 0.16], 0.03, 0.07, 5, lit(hex('#5a9a4a'), 0.85 + (i % 3) * 0.12)) } m.soft(0.9, 1.0, -0.06, 0.09, 0.08, 0.07, NEON.pink, mid); m.tube([0.9, 0.4, -0.1], [0.9, 0.95, -0.08], 0.018, 0.018, 4, hex('#5a9a4a'))
    },
    // It has been at three for a while. Four was a mistake.
    parts: () => ['3', '3', '4', '3'].map((n, i) => part([0, 1.56, -0.235], m => neon(m, n, 0, 0, 0, 0.085, i === 2 ? NEON.lime : NEON.red), (o, t) => { const u = t % 14; o.visible = i === (u < 9 ? 0 : u < 11 ? 2 : u < 12 && t % 0.3 < 0.15 ? 3 : u >= 12 ? 1 : 9) })),
  },
  // Three chairs on one beam, bolted to the floor.
  'vend chairs': {
    still(m, of) {
      m.box(-1.36, 0.3, -0.06, 2.72, 0.07, 0.1, STEEL); for (const x of [-1.1, 0, 1.1]) { m.box(x - 0.04, 0, -0.05, 0.08, 0.3, 0.08, STEEL); m.box(x - 0.14, 0, -0.24, 0.28, 0.04, 0.48, DARK) }
      for (let i = 0; i < 3; i++) { const x = -0.92 + i * 0.92, c = [NEON.orange, of.cloth, NEON.orange][i]; m.box(x - 0.36, 0.37, -0.28, 0.72, 0.07, 0.6, lit(c, 0.9)); m.quad([x - 0.34, 0.44, -0.24], [x + 0.34, 0.44, -0.24], [x + 0.3, 1.08, -0.38], [x - 0.3, 1.08, -0.38], c); m.quad([x + 0.34, 0.44, -0.26], [x - 0.34, 0.44, -0.26], [x - 0.3, 1.08, -0.4], [x + 0.3, 1.08, -0.4], lit(c, 0.7)); for (const s of [-1, 1]) m.box(x + s * 0.39 - 0.02, 0.66, -0.24, 0.04, 0.04, 0.44, DARK) }
      // What was left on them.
      m.box(0.72, 0.44, -0.08, 0.34, 0.012, 0.26, WHITE); m.box(0.76, 0.452, -0.04, 0.24, 0.004, 0.1, BLUE); m.tube([-0.8, 0.44, 0.1], [-0.8, 0.58, 0.1], 0.05, 0.06, 8, CREAM)
    },
  },
  // Cards that ride round and round between the four who play for them; and here and there a bun.
  'vend loop': {
    still(m, of, r) {
      const long = 1.72, wide = 0.74
      m.box(-0.5, 0, -1.4, 1.0, 0.1, 2.8, RUBBER); m.box(-0.36, 0.1, -1.3, 0.72, 0.46, 2.6, STEEL); m.box(-wide, 0.56, -long, wide * 2, 0.08, long * 2, PALE); for (const s of [-1, 1]) { m.box(s * wide - (s > 0 ? 0 : 0.02), 0.58, -long, 0.02, 0.035, long * 2, NEON.cyan, 'glow'); m.box(-0.12 + s * 0.27 - 0.03, 0.64, -1.2, 0.3, 0.006, 2.4, INK) } m.box(-wide, 0.58, long, wide * 2, 0.035, 0.02, NEON.cyan, 'glow')
      m.tube([0, 0.64, 1.2], [0, 0.646, 1.2], 0.42, 0.42, 18, INK); m.tube([0, 0.64, -1.2], [0, 0.646, -1.2], 0.42, 0.42, 18, INK); m.box(-0.11, 0.64, -1.22, 0.22, 0.14, 2.44, of.cloth); m.tube([0, 0.64, 1.22], [0, 0.78, 1.22], 0.11, 0.11, 12, of.cloth); m.tube([0, 0.64, -1.22], [0, 0.78, -1.22], 0.11, 0.11, 12, of.cloth); for (let i = 0; i < 6; i++) m.box(-0.03, 0.78, -1.1 + i * 0.42, 0.06, 0.05, 0.06, i % 2 ? NEON.pink : NEON.yellow, 'glow')
      for (const s of [-1, 1]) for (const z of [-0.9, 0.9]) { for (let i = 0; i < 4; i++) card(m, s * 0.6, 0.642, z - 0.3 + i * 0.17, some(r, FRAMES), r() < 0.3); m.tube([s * 1.4, 0, z], [s * 1.4, 0.32, z], 0.06, 0.06, 6, STEEL); m.tube([s * 1.4, 0.32, z], [s * 1.4, 0.4, z], 0.24, 0.24, 12, of.cloth); m.tube([s * 1.4, 0, z], [s * 1.4, 0.03, z], 0.2, 0.2, 12, DARK) }
    },
    parts: () => Array.from({ length: 11 }, (_, i) => part([0, 0.65, 0], m => { if (i % 5 === 3) dish(m, i === 3 ? 0 : 1, 0, 0, 0); else { card(m, 0, 0, 0, i % 4 === 1 ? null : FRAMES[(i * 5) % 6], false, 1.35) } }, (o, t) => { const L = 2.4, C = Math.PI * 0.27, all = 2 * (L + C), u = ((t * 0.24 + (i / 11) * all) % all); if (u < L) { o.position.x += 0.27; o.position.z += -1.2 + u; o.rotation.y = 0 } else if (u < L + C) { const a = (u - L) / 0.27; o.position.x += Math.cos(a) * 0.27; o.position.z += 1.2 + Math.sin(a) * 0.27; o.rotation.y = -a } else if (u < 2 * L + C) { o.position.x -= 0.27; o.position.z += 1.2 - (u - L - C); o.rotation.y = -Math.PI } else { const a = (u - 2 * L - C) / 0.27; o.position.x -= Math.cos(a) * 0.27; o.position.z -= 1.2 + Math.sin(a) * 0.27; o.rotation.y = -Math.PI - a } })),
  },
  // Drinks, two tiles of them, for whoever has the right coin.
  'vend fizz': {
    still(m, _, r) {
      for (const [x, c, n, name] of [[-0.48, RUBY, NEON.yellow, 'FIZZ'], [0.48, hex('#2f73c0'), NEON.cyan, 'FLAT']] as [number, RGB, RGB, string][]) {
        m.box(x - 0.44, 0, -0.38, 0.88, 0.1, 0.68, RUBBER); m.box(x - 0.43, 0.1, -0.38, 0.86, 1.86, 0.62, c); m.box(x - 0.45, 1.96, -0.4, 0.9, 0.06, 0.68, PALE); m.box(x - 0.36, 1.58, 0.24, 0.72, 0.3, 0.012, mix(c, INK, 0.6)); neon(m, name, x, 1.63, 0.256, 0.04, n); m.box(x - 0.36, 0.66, 0.235, 0.5, 0.84, 0.012, hex('#e8f4f0')); for (let j = 0; j < 3; j++) { for (let i = 0; i < 4; i++) { const X = x - 0.3 + i * 0.12; m.tube([X, 0.7 + j * 0.27, 0.26], [X, 0.88 + j * 0.27, 0.26], 0.042, 0.042, 6, some(r, PACKS)); m.tube([X, 0.88 + j * 0.27, 0.26], [X, 0.93 + j * 0.27, 0.26], 0.02, 0.016, 5, WHITE) } m.box(x - 0.36, 0.68 + j * 0.27, 0.24, 0.5, 0.02, 0.07, CHROME) }
        for (let i = 0; i < 4; i++) m.box(x + 0.2, 1.36 - i * 0.12, 0.24, 0.14, 0.08, 0.02, i === 2 ? NEON.red : NEON.lime, i % 2 ? undefined : 'glow'); m.box(x + 0.24, 0.72, 0.24, 0.05, 0.14, 0.01, INK); m.box(x - 0.3, 0.24, 0.24, 0.56, 0.26, 0.012, INK); m.box(x - 0.3, 0.22, 0.24, 0.56, 0.03, 0.1, CHROME)
      }
      m.tube([-0.5, 0.25, 0.3], [-0.38, 0.27, 0.3], 0.045, 0.045, 7, YELLOW); m.box(0.24, 1.06, 0.262, 0.3, 0.24, 0.006, CREAM); for (let i = 0; i < 3; i++) m.box(0.28, 1.1 + i * 0.06, 0.27, 0.2 - (i % 2) * 0.06, 0.016, 0.003, INK)
    },
  },
}

export const VENDING: Record<string, Odd> = { ...ARCADE, ...FURNITURE }
